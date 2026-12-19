// BoardScope | Steady state thin-sheet network, distances in mm, G in siemens.
// Copper cells are cell-centered. Full-cell faces have G=t/rho. Terminal masks
// and all cells touching the barrel on one layer are ideal equipotential nodes.
// Dirichlet 1 -> 0, calibrated to the desired current by dissipated energy.
#include <cmath>
#include <cstdint>
#include <algorithm>
#include <vector>
#include <numeric>
#include <memory>
#include <limits>
#include <stdexcept>
#include <utility>
using namespace std;
using V=vector<double>;
struct E { int a,b;double g; };
struct DSU {
 vector<int> f;
 DSU(int n):f(n,-1){}
 int root(int a){int b=a;while(f[b]>=0)b=f[b];while(a!=b){int c=f[a];f[a]=b;a=c;}return b;}
 void join(int a,int b){
  a=root(a);b=root(b);if(a==b)return;
  if(f[a]>f[b])swap(a,b);f[a]+=f[b];f[b]=a;
 }
};
static double dot(const V& a,const V& b){
 double t=0;for(int i=0;i<(int)a.size();i++)t+=a[i]*b[i];return t;
}
struct Level{
 int n; V diag;
 vector<int> off,col,coarse; V val;
 unique_ptr<Level> child;
 V scratch,rhs,sol;
 Level(V boundary, vector<E> edges, int depth=0):n((int)boundary.size()),diag(boundary),off(n+1),scratch(n){
  for(auto e:edges){off[e.a+1]++;off[e.b+1]++;diag[e.a]+=e.g;diag[e.b]+=e.g;}
  partial_sum(off.begin(),off.end(),off.begin());
  auto ptr=off; col.resize(off.back());val.resize(off.back());
  auto set=[&](int i,int j,double g){int k=ptr[i]++;col[k]=j;val[k]=g;};
  for(auto e:edges){set(e.a,e.b,e.g);set(e.b,e.a,e.g);}
  if(n<=28||depth>18)return;
  // Greedy aggregation over strong connections with P constant per aggregate.
  coarse.assign(n,-1);int count=0;
  for(int i=0;i<n;i++)if(coarse[i]<0){
    double mx=0;for(int k=off[i];k<off[i+1];k++)if(coarse[col[k]]<0)mx=max(mx,val[k]);
    int group=count++;coarse[i]=group;int m=0;
    for(int k=off[i];k<off[i+1]&&m<4;k++)if(coarse[col[k]]<0&&val[k]>=mx*.5){coarse[col[k]]=group;m++;}
  }
  if(count>.88*n)return;
  rhs.resize(count);sol.resize(count);V d(count);
  for(int i=0;i<n;i++)d[coarse[i]]+=boundary[i];
  vector<E> ed;ed.reserve(edges.size()*3/4);
  for(auto e:edges){
    int a=coarse[e.a],b=coarse[e.b];if(a==b)continue;
    if(a>b)swap(a,b);ed.push_back({a,b,e.g});
  }
  sort(ed.begin(),ed.end(),[](const E&a,const E&b){return a.a==b.a?a.b<b.b:a.a<b.a;});
  int j=0;for(auto e:ed){
    if(j&&ed[j-1].a==e.a&&ed[j-1].b==e.b)ed[j-1].g+=e.g;
    else ed[j++]=e;
  }
  ed.resize(j);vector<E>().swap(edges);vector<int>().swap(ptr);V().swap(boundary);if(ed.capacity()>ed.size()*1.45)ed.shrink_to_fit();
  child=make_unique<Level>(move(d),move(ed),depth+1);
 }
 void mul(const V& x,V& y)const{
  for(int i=0;i<n;i++){double a=diag[i]*x[i];for(int j=off[i];j<off[i+1];j++)a-=val[j]*x[col[j]];y[i]=a;}
 }
 void smooth(const V& b,V& x,bool up)const{
  for(int k=0;k<n;k++){int i=up?n-1-k:k;double a=b[i];for(int j=off[i];j<off[i+1];j++)a+=val[j]*x[col[j]];x[i]=a/diag[i];}
 }
 void cycle(const V& b,V& x){
  fill(x.begin(),x.end(),0.);
  int sweeps=child?1:14;
  for(int j=0;j<sweeps;j++)smooth(b,x,false);
  if(child){
    mul(x,scratch);fill(rhs.begin(),rhs.end(),0.);
    for(int i=0;i<n;i++)rhs[coarse[i]]+=b[i]-scratch[i];
    child->cycle(rhs,sol);
    for(int i=0;i<n;i++)x[i]+=sol[coarse[i]];
  }
  for(int j=0;j<sweeps;j++)smooth(b,x,true);
 }
};
static pair<int,double> pcg(Level& A,const V& b,V& x,const int* cancel){
 const int n=(int)x.size();V r=b,z(n),p(n),q(n);double bnorm=sqrt(dot(b,b)),last=0;
 if(!n||bnorm==0)return {0,0};
 double rel=1;
 for(int i=0;i<1000;i++){
  if(cancel&&*(const volatile int*)cancel)return {-1,rel};
  A.cycle(r,z);double d=dot(r,z);if(!(d>0))return {-2,rel};
  double beta=i?d/last:0;last=d;
  for(int k=0;k<n;k++)p[k]=z[k]+beta*p[k];
  A.mul(p,q);double denom=dot(p,q);if(!(denom>0))return {-2,rel};
  double alpha=d/denom;
  for(int k=0;k<n;k++){x[k]+=alpha*p[k];r[k]-=alpha*q[k];}
  rel=sqrt(dot(r,r))/bnorm;
  if(rel<2.e-11)return {i+1,rel};
 }
 return {1000,rel};
}
// mask 0 insulator, 1 copper, 2 source, 3 sink. xy maps each barrel-ring cell
// to a junction ID. Barrel edges {start, end, conductance} are separate.
static int solve(
 int w,int h,int layers,const unsigned char* mask,const double* sheetG,
 int rings,int touches,const int* xy,int barrels,const int* ids,const double* conduct,
 double amps,float* voltage,float* loss,double* stats,double* viaI,const int* cancel,int loads,const double* weights,double* drops,bool isReturn){
 try{
 if(w<1||h<1||layers<1||layers>32||1LL*w*h*layers>16000000||rings<0||rings>500000||!(amps>0))return 8;
 const int span=w*h,N=span*layers,source=N+rings,sink=source+1;
 if(loads<0||loads>24)return 8;
 DSU nodes(sink+1+loads);
 int sc=0,tc=0;
 for(int i=0;i<N;i++){if(mask[i]==2){nodes.join(i,source);sc++;}if(mask[i]>=3){int k=mask[i]-3;if(k>=max(1,loads))return 8;nodes.join(i,sink+k);tc++;}}
 if(!sc||!tc)return 1;
 for(int i=0;i<touches;i++){
  int a=xy[2*i],b=xy[2*i+1];if(a<0||a>=N||b<0||b>=rings||!mask[a])return 8;
  nodes.join(a,N+b);
 }
 int S=nodes.root(source),T=nodes.root(sink);
 if(S==T)return 2;
 DSU connected(sink+1+loads);
 auto each=[&](auto f){
  for(int l=0;l<layers;l++){
   for(int y=0;y<h;y++){
    const int first=l*span+y*w; int last=first+w;
    for(int i=first;i<last;i++)if(mask[i]){
     if(i+1<last&&mask[i+1])f(i,i+1,sheetG[l],-1);
     if(y+1<h&&mask[i+w])f(i,i+w,sheetG[l],-1);
    }
   }
  }
  for(int j=0;j<barrels;j++)f(N+ids[2*j],N+ids[2*j+1],conduct[j],j);
 };
 for(int j=0;j<barrels;j++)if(ids[2*j]<0||ids[2*j+1]<0||ids[2*j]>=rings||ids[2*j+1]>=rings||!(conduct[j]>0))return 8;
 each([&](int i,int j,double,int){connected.join(nodes.root(i),nodes.root(j));});
 int main=connected.root(S);if(main!=connected.root(T))return 3;
 for(int j=0;j<loads;j++){
  int u=nodes.root(sink+j);if(connected.root(u)!=main)return 3;if(u==S)return 2;
 }
 vector<int> index(sink+1+loads,-3);index[S]=-1;if(!loads)index[T]=-2;
 int unknown=0,active=0;
 for(int i=0;i<N+rings;i++)if(i>=N||mask[i]){
  int r=nodes.root(i);if(connected.root(r)!=main)continue;
  if(i<N)active++;
  if(index[r]==-3)index[r]=unknown++;
 }
 if(unknown>4200000)return 4;
 for(int i=0;i<N+rings;i++)index[i]=index[nodes.root(i)];
 vector<int> loadIdx;
 for(int i=0;i<loads;i++)loadIdx.push_back(index[nodes.root(sink+i)]);
 vector<int>().swap(connected.f);vector<int>().swap(nodes.f);
 V boundary(unknown),b(unknown),x(unknown);
 vector<E> edges;edges.reserve(unknown*2);
 each([&](int i,int j,double g,int){
  int a=index[i],u=index[j];if(a==u||a==-3||u==-3)return;
  if(a>=0&&u>=0)edges.push_back({a,u,g});
  else if(a>=0||u>=0){if(a<0)swap(a,u);boundary[a]+=g;if(u==-1&&!loads)b[a]+=g;}
 });
 if(loads){
  double sum=0;
  for(int j=0;j<loads;j++){int k=loadIdx[j];if(k<0||!(weights[j]>0))return 8;b[k]+=weights[j];sum+=weights[j];}
  if(abs(sum-1)>1e-8)return 8;
 }
 auto [iters,rel]=[&](){Level A(move(boundary),move(edges));return pcg(A,b,x,cancel);}();
 if(iters==-1)return 9;
 if(iters<0||rel>1e-8)return 5;
 auto volt=[&](int i){int k=index[i];return k==-1&&!loads?1.:(k<0?0.:x[k]);};
 double G=0,Is=0,It=0,viaPower=0,peak=0;
 each([&](int i,int j,double g,int vi){
  if(index[i]==index[j]||index[i]==-3||index[j]==-3)return;
  double dv=volt(i)-volt(j),current=g*dv;
  G+=dv*current;
  if(index[i]==-1)Is+=current;if(index[j]==-1)Is-=current;
  if(index[i]==-2)It-=current;if(index[j]==-2)It+=current;
  if(vi>=0){viaPower+=dv*current;viaI[vi]=current;}
 });
 double full=0,check=0;
 if(loads){
  for(int j=0;j<loads;j++){
   double dv=x[loadIdx[j]];if(!(dv>0)||!isfinite(dv))return 6;
   drops[j]=dv;full=max(full,dv);check+=dv*weights[j];
  }
  if(!isfinite(G)||G<=0||abs(Is+1)>2e-5||abs(check-G)>G*2e-5)return 6;
 }else if(!isfinite(G)||G<=0||abs(Is-G)>G*2e-5||abs(It-G)>G*2e-5)return 6;
 const double scale=loads?amps:amps/G;
 for(int i=0;i<N;i++){voltage[i]=!mask[i]||index[i]==-3?-1.f:(float)(scale*(loads?max(0.,full-volt(i)):volt(i)));loss[i]=0.f;}
 for(int j=0;j<barrels;j++)viaI[j]*=scale*(loads&&!isReturn?-1:1);
 each([&](int i,int j,double g,int vi){
  if(vi>=0||index[i]==index[j]||index[i]==-3||index[j]==-3)return;
  double dv=(volt(i)-volt(j))*scale;float p=(float)(dv*dv*g*.5);
  loss[i]+=p;loss[j]+=p;
 });
 for(int i=0;i<N;i++)peak=max(peak,(double)loss[i]);
 stats[0]=1/G;stats[1]=scale;stats[2]=amps*scale;stats[3]=viaPower*scale*scale;
 stats[4]=active;stats[5]=iters;stats[6]=rel;stats[7]=max(abs(G-Is),abs(G-It))/G;stats[8]=peak;stats[9]=sc;stats[10]=tc;
 if(loads){stats[0]=G;stats[1]=amps*G;stats[2]=amps*amps*G;stats[7]=max(abs(Is+1),abs(check-G)/G);stats[11]=full;}
 return 0;
 }catch(...){return 7;}
}

extern "C" __declspec(dllexport) int scope_solve(
 int w,int h,int layers,const unsigned char* mask,const double* sheetG,
 int rings,int touches,const int* xy,int barrels,const int* ids,const double* conduct,
 double amps,float* voltage,float* loss,double* stats,double* viaI,const int* cancel){return solve(w,h,layers,mask,sheetG,rings,touches,xy,barrels,ids,conduct,amps,voltage,loss,stats,viaI,cancel,0,nullptr,nullptr,false);}
// Solve a single common source against independent current sinks.
extern "C" __declspec(dllexport) int scope_multi(
 int w,int h,int layers,const unsigned char* mask,const double* sheetG,
 int rings,int touches,const int* xy,int barrels,const int* ids,const double* conduct,
 double amps,float* voltage,float* loss,double* stats,double* viaI,const int* cancel,int loads,const double* weights,double* drops,int ground){return solve(w,h,layers,mask,sheetG,rings,touches,xy,barrels,ids,conduct,amps,voltage,loss,stats,viaI,cancel,loads,weights,drops,ground!=0);}

