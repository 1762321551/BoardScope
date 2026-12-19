using static BoardScope.Files;
namespace BoardScope;
public class Contact{
 public string label="",net="",layer="";
 public double x,y,radius=.18;
}
public class Branch{
 public Contact plus,minus;
 public double amps;
 public double? min,max;
}
public record BranchReading(string plus,string minus,double amps,double plusMv,double minusMv,double delivered,double watts,double? min,double? max);
public class Scenario{
 public Branch[] branches=[];
 public Contact a,b,c,d;
 public double voltage=5,amps=2,temp=20,thick=35,plating=20,depth=1.6,pitch=.1,extra=0;
 public bool multi=true,loop=false;
 public Dictionary<string,double> copper=new();
 public double[] spacing=[];
 public string mode="current";
 public Device device;
 public double load=0;
 public double ox=0,oy=0,radius=.18;
 public bool isolate=false;
}
public record Picture(string name,string voltage,string watts,string density);
public record Barrel(double x,double y,double diameter,double ma,double mw,string from,string to);
public class Result{
 public double mapR,maxMv;
 public double resistance,mv,mw,viaMw,peak,peakJ,discrepancy,residual,seconds;
 public int active,iterations,connectedVias,sourceCells,sinkCells;
 public string[] layerNames;
 public List<Barrel> barrels=new();
 public List<Picture> maps=new();
 public List<string> notes=new();
 public double[] box;
 public int w,h;
 public double pitch;
 public List<double> sheet=new();
 public Dictionary<string,double> faceMw=new();
 public string Faces()=>string.Join("，",faceMw.OrderByDescending(t=>t.Value).Select(t=>$"{t.Key} {t.Value:0.####} mW"));
 [JsonIgnore]public float[] volts,loss;
 [JsonIgnore]public float[] density;
}
public class RunResult{
 public Result supply,ground;
 public DeviceResult device;
 public List<BranchReading> readings=new();
 public double totalR,amps,drop,delivered,totalW,loadW,extraW;
 public string status="",sensitivity="";
 public Scenario inputs;
}
static class Power{
 [DllImport("copper.dll",CallingConvention=CallingConvention.Cdecl)]
 static extern int scope_solve(int w,int h,int layers,byte[] mask,double[] sheetG,int rings,int touches,int[] xy,int barrels,int[] ids,double[] conduct,double amps,[Out]float[] voltage,[Out]float[] loss,[Out]double[] stats,[Out]double[] viaI,int[] cancel);
 [DllImport("copper.dll",CallingConvention=CallingConvention.Cdecl)]
 static extern int scope_multi(int w,int h,int layers,byte[] mask,double[] sheetG,int rings,int touches,int[] xy,int barrels,int[] ids,double[] conduct,double amps,[Out]float[] voltage,[Out]float[] loss,[Out]double[] stats,[Out]double[] viaI,int[] cancel,int loads,double[] weights,[Out]double[] drops,int ground);
 static double Sq(double a)=>a*a;
 static double Check(double a,double lo,double hi,string msg)=>double.IsFinite(a)&&a>=lo&&a<=hi?a:throw new Exception(msg+" 应在 "+lo+" 至 "+hi+" 之间。");
 internal class Mesh{
  public int w,h,span;public double x0,y0,ds;
  public byte[] mask;public Film[] films;public Board board;
  public double X(int i)=>x0+(i+.5)*ds;
  public double Y(int j)=>y0-(j+.5)*ds;
  public int Ix(double x)=>Math.Clamp((int)Math.Floor((x-x0)/ds),0,w-1);
  public int Iy(double y)=>Math.Clamp((int)Math.Floor((y0-y)/ds),0,h-1);
  public Mesh(Board b,Film[] stack,double pitch,double shiftX=0,double shiftY=0){
   board=b;films=stack;ds=pitch;
   double[] box=b.box;x0=box[0]-ds+shiftX*ds;y0=box[3]+ds-shiftY*ds;
   w=(int)Math.Ceiling((box[2]-box[0])/ds)+3;h=(int)Math.Ceiling((box[3]-box[1])/ds)+3;
   long count=(long)w*h*films.Length;
   if(count>16000000||count<1||w>40000||h>40000)throw new Exception("网格超过 1600 万格。请增大步长或改用单层。建议步长至少 "+(Math.Ceiling(Math.Sqrt((box[2]-box[0])*(box[3]-box[1])*stack.Length/15000000)*100)/100).ToString("0.00")+" mm。");
   span=w*h;mask=new byte[count];
  }
  public void Plot(int index,Figure f){
   int off=index*span;var d=f.data;
   byte value=f.clear?(byte)0:(byte)1;
   void row(int y,double x1,double x2){
    int left=Math.Max(0,(int)Math.Ceiling((x1-x0)/ds-.5-1e-9)),right=Math.Min(w-1,(int)Math.Ceiling((x2-x0)/ds-.5-1e-9)-1);
    if(left<=right)Array.Fill(mask,value,off+y*w+left,right-left+1);
   }
   if(f.kind=="p"){
    if(d.Length<6||d.Length%2!=0)return;
    var rows=new Dictionary<int,List<double>>();
    for(int a=0;a<d.Length;a+=2){
     int z=(a+2)%d.Length;
     double y1=d[a+1],y2=d[z+1];if(Math.Abs(y1-y2)<1e-10)continue;
     int j1=Iy(Math.Max(y1,y2)),j2=Iy(Math.Min(y1,y2));
     for(int j=j1;j<=j2;j++){
      double y=Y(j);if((y1>y)==(y2>y))continue;
      if(!rows.TryGetValue(j,out var xs))rows[j]=xs=new();
      xs.Add(d[a]+(y-y1)*(d[z]-d[a])/(y2-y1));
     }
    }
    foreach(var (j,xs) in rows){xs.Sort();for(int k=1;k<xs.Count;k+=2)row(j,xs[k-1],xs[k]);}
    return;
   }
   if(f.kind=="r"){
    int j1=Iy(d[1]+d[3]/2),j2=Iy(d[1]-d[3]/2);
    for(int j=j1;j<=j2;j++)if(Y(j)>d[1]-d[3]/2+1e-11&&Y(j)<=d[1]+d[3]/2+1e-11)row(j,d[0]-d[2]/2,d[0]+d[2]/2);
    return;
   }
   double a1=d[0],b1=d[1],a2=a1,b2=b1,r=d[2]/2;
   if(f.kind=="o"){
    r=Math.Min(d[2],d[3])/2;double dx=d[2]/2-r,dy=d[3]/2-r;a1-=dx;a2+=dx;b1-=dy;b2+=dy;
   }else if(f.kind=="l"){a2=d[2];b2=d[3];r=d[4]/2;}
   if(r<=0)return;
   int start=Iy(Math.Max(b1,b2)+r),last=Iy(Math.Min(b1,b2)-r);
   double vx=a2-a1,vy=b2-b1,norm=Math.Sqrt(vx*vx+vy*vy);
   for(int j=start;j<=last;j++){
    double y=Y(j),lo=double.MaxValue,hi=double.MinValue;
    void endpoint(double cx,double cy){
     double z=r*r-Sq(y-cy);if(z<0)return;double a=Math.Sqrt(z);
     lo=Math.Min(lo,cx-a);hi=Math.Max(hi,cx+a);
    }
    endpoint(a1,b1);endpoint(a2,b2);
    if(Math.Abs(vy)>1e-12){
     for(int sign=-1;sign<=1;sign+=2){
      double t=(y-b1-sign*r*vx/norm)/vy;
      if(t>=0&&t<=1){
       double x=a1+vx*t-sign*r*vy/norm;lo=Math.Min(lo,x);hi=Math.Max(hi,x);
      }
     }
    }
    if(hi>lo)row(j,lo,hi);
   }
  }
  public List<int> Disc(int layer,double x,double y,double r,double inner=0){
   List<int> result=new();
   int x1=Ix(x-r),x2=Ix(x+r),y1=Iy(y+r),y2=Iy(y-r);
   for(int j=y1;j<=y2;j++)for(int i=x1;i<=x2;i++){
    int idx=layer*span+j*w+i;
    var z=Sq(x-X(i))+Sq(y-Y(j));
    if(mask[idx]>0&&z<=r*r&&z>=inner*inner)result.Add(idx);
   }
   return result;
  }
  public int Mark(Contact p,byte type){
   int layer=Array.FindIndex(films,f=>f.name==p.layer);
   if(layer<0)throw new Exception("端点未匹配到铜层，请重新选择。");
   Check(p.radius,.015,10,"接触半径 (mm)");
   if(p.x<x0||p.y>y0||p.x>x0+w*ds||p.y<y0-h*ds||!double.IsFinite(p.x+p.y))throw new Exception("端点超出铜箔范围，请核对坐标。");
   var adjacent=board.holes.FirstOrDefault(q=>Sq(q.x-p.x)+Sq(q.y-p.y)<Sq(q.d/2));
   double radius=p.radius;
   if(adjacent!=null){
    if(!adjacent.plated)throw new Exception(p.label+" 位于非金属化孔内。");
    radius=Math.Max(radius,adjacent.d/2+ds*1.05);
   }
   var pts=Disc(layer,p.x,p.y,radius);
   if(pts.Count==0)throw new Exception((type==2?"起点":"终点")+" "+p.label+" 未接触铜箔。请核对层、钻孔与原点，放大后在焊盘上点选。");
   // Only mark the local connected patch closest to the requested location.
   int center=pts.MinBy(i=>Sq(X(i%w)-p.x)+Sq(Y(i%span/w)-p.y));
   if(adjacent==null&&Math.Sqrt(Sq(X(center%w)-p.x)+Sq(Y(center%span/w)-p.y))>ds*1.1)throw new Exception(p.label+" 中心不在铜箔上，请重新选点。");
   var set=new HashSet<int>(pts);var q=new Queue<int>();q.Enqueue(center);set.Remove(center);int size=0;
   while(q.Count>0){
    int i=q.Dequeue();if(mask[i]>1&&mask[i]!=type)throw new Exception("两端接触范围重叠，请缩小半径。");
    mask[i]=type;size++;
    if(set.Remove(i+w))q.Enqueue(i+w);if(set.Remove(i-w))q.Enqueue(i-w);if(set.Remove(i+1))q.Enqueue(i+1);if(set.Remove(i-1))q.Enqueue(i-1);
   }
   return size;
  }
 }
 static Result Compute(Board board,Scenario s,Contact a,Contact b,int[] cancel,Contact[] taps=null,double[] weights=null,double[] drops=null,bool ground=false){
  if(a==null||b==null)throw new Exception("请选择这条路径的起点和终点。");
  if(!Floating(a.net)&&!Floating(b.net)&&a.net!=b.net)throw new Exception("所选端点网络不同。铜箔求解只计算同一网络的两端，跨器件部分请使用附加串阻。");
  var watch=Stopwatch.StartNew();var res=new Result();
  string expected=Floating(a.net)?b.net:a.net;
  if(Floating(a.net)||Floating(b.net))res.notes.Add("至少一个端点没有已知网络名，请人工核对同网关系、网格间距及引脚位置。");
  if(!s.multi&&a.layer!=b.layer)throw new Exception("两个端点不在同一层，请启用跨层计算并导入 PTH 钻孔。");
  var copper=board.layers.Where(l=>l.role=="copper").ToArray();
  var films=copper.Where(l=>s.multi||l.name==a.layer).ToArray();
  if(films.Length==0||films.Length>32)throw new Exception("需要 1 至 32 个正片铜层。");
  if(films.Any(l=>!l.trusted))throw new Exception("存在未支持的光绘指令，请重新导出无特殊宏的正片，或只选已验证的单层。");
  if(s.multi&&films.Length>1&&!board.holes.Any(h=>h.plated))throw new Exception("没有确认金属化的钻孔，无法跨层。请导入 PTH，或改为单层。");
  if(s.multi&&films.Where(f=>f.side is "top" or "bottom").GroupBy(f=>f.side).Any(g=>g.Count()>1))throw new Exception("检测到多份顶层或底层。请检查是否混入多版光绘。");
  if(s.isolate&&(Floating(a.net)||a.net!=b.net))throw new Exception("使用 X2 网络筛选时，请从相同网络选择两端。");
  if(s.isolate&&!films.SelectMany(f=>f.shapes).Any(f=>f.net==a.net))throw new Exception("当前图层没有此网络的 X2 标注，请关闭网络筛选。");
  var mesh=new Mesh(board,films,s.pitch,s.ox,s.oy);double rho=1.724e-8*(1+.00393*(s.temp-20));
  var G=new double[films.Length];var z=new double[films.Length];
  for(int l=0;l<films.Length;l++){
   var f=films[l];double thick=Check(s.copper?.GetValueOrDefault(f.name,s.thick)??s.thick,1,1000,"铜厚 μm");
   G[l]=thick*1e-6/rho;res.sheet.Add(1000/G[l]);
   if(l>0)z[l]=z[l-1]+(s.spacing?.Length==films.Length-1?Check(s.spacing[l-1],.001,20,"层间距 mm"):s.depth/(films.Length-1));
   foreach(var shape in f.shapes){
    if(s.isolate&&!shape.clear&&shape.net!=""&&shape.net!=a.net)continue;
    mesh.Plot(l,shape);
   }
   if(cancel[0]!=0)throw new OperationCanceledException();
  }
  double min=films.Min(l=>l.minWidth);
  if(min<2.8*mesh.ds)res.notes.Add($"最细标注线宽 {min:0.###} mm 仅约 {min/mesh.ds:0.0} 格，建议细化后复算。");
  if(board.holes.Count==0)res.notes.Add("未提供钻孔。按无孔单层铜箔处理，未扣除孔面积。");
  else if(films.Length==1)res.notes.Add("单层计算扣除钻孔，不包含经其他层的并联路径。");
  if(films.Length>1)res.notes.Add(s.spacing?.Length==films.Length-1?"过孔按输入的层间距和孔铜厚度求解。":"过孔按板厚均分层间距，请核对实际叠层。");
  if(s.isolate)res.notes.Add("仅保留目标 X2 网络及未标注图元，请与未筛选结果比对。");
  int junctions=0,under=0,outside=0;
  List<int> touch=new(),ids=new();List<double> conduct=new();List<(Hole hole,int i,int j)> meta=new();
  var uniq=new HashSet<(double,double,double,string,string)>();
  int ordinal(string name,int def){
   if(name=="")return def;
   int ix=Array.FindIndex(copper,l=>l.name==name||(l.side=="top"&&name=="TOP")||(l.side=="bottom"&&name=="BOTTOM"));
   if(ix>=0)return ix;
   if(name.StartsWith("L")&&int.TryParse(name[1..],out var o)&&o>0&&o<=copper.Length)return o-1;
   return -1;
  }
  foreach(var hole in board.holes){
   if(!uniq.Add((hole.x,hole.y,hole.d,hole.first,hole.last)))continue;
   if(hole.d<=0||hole.d>50||hole.x<mesh.x0||hole.y>mesh.y0||hole.x>mesh.x0+mesh.w*mesh.ds||hole.y<mesh.y0-mesh.h*mesh.ds){outside++;continue;}
   if(hole.d<mesh.ds*1.9)under++;
   int start=ordinal(hole.first,0),end=ordinal(hole.last,copper.Length-1);
   if(start<0||end<0){
    if(hole.plated&&s.multi)throw new Exception("钻孔层对与铜层数不符，无法判断盲埋孔起止层。请提供完整叠层。");
    start=0;end=copper.Length-1;
   }
   if(start>end)(start,end)=(end,start);
   int prev=-1,prior=-1;
   for(int l=0;l<films.Length;l++){
    int physical=Array.IndexOf(copper,films[l]);if(physical<start||physical>end)continue;
    double r=hole.d/2;
    foreach(int idx in mesh.Disc(l,hole.x,hole.y,r))mesh.mask[idx]=0;
    if(!hole.plated||films.Length==1)continue;
    var ring=mesh.Disc(l,hole.x,hole.y,r+mesh.ds*.85,r);
    if(ring.Count==0)continue;
    int here=junctions++;
    foreach(int idx in ring){touch.Add(idx);touch.Add(here);}
    if(prev>=0){
     double g=Math.PI*(hole.d+s.plating*.001)*1e-3*s.plating*1e-6/(rho*(z[l]-z[prior])*1e-3);
     ids.Add(prev);ids.Add(here);conduct.Add(g);meta.Add((hole,prior,l));
    }
    prev=here;prior=l;
   }
  }
  if(outside>0)res.notes.Add($"{outside} 个孔在范围外或孔径异常，未计入。请核对光绘原点。");
  if(under>0)res.notes.Add($"{under} 个钻孔直径不足 2 格，孔边压降精度有限。");
  mesh.Mark(a,2);
  if(taps==null)mesh.Mark(b,3);
  else{
   if(Floating(a.net))throw new Exception("多负载模式要求所有端点有明确网络名。");
   for(int j=0;j<taps.Length;j++){
    if(taps[j]==null||taps[j].net!=a.net)throw new Exception("多负载端点必须与对应电源或地同网。");
    mesh.Mark(taps[j],(byte)(3+j));
   }
   res.notes.Add(ground?"多负载回流图为相对公共地端 D 的地电位抬升。":"多负载供电图为相对公共电源端 A 的局部压降。");
  }
  double[] st=new double[12],curr=new double[conduct.Count];int n=mesh.mask.Length;
  res.volts=new float[n];res.loss=new float[n];
  if(cancel[0]!=0)throw new OperationCanceledException();
  int rc=taps==null?scope_solve(mesh.w,mesh.h,films.Length,mesh.mask,G,junctions,touch.Count/2,touch.ToArray(),conduct.Count,ids.ToArray(),conduct.ToArray(),1,res.volts,res.loss,st,curr,cancel)
    :scope_multi(mesh.w,mesh.h,films.Length,mesh.mask,G,junctions,touch.Count/2,touch.ToArray(),conduct.Count,ids.ToArray(),conduct.ToArray(),1,res.volts,res.loss,st,curr,cancel,taps.Length,weights,drops,ground?1:0);
  if(rc!=0)throw new Exception(rc switch{1=>"端点未命中有效铜箔。",2=>"端点通过理想等电位区相连，请拉开间距。",3=>"没有找出连续铜路。检查是否隔着元件、缺少钻孔、选错层或网格过粗。",4=>"有效铜网过密，请增大网格步长。",5 or 6=>"未达到收敛或电流守恒要求，未输出数值。请调整网格复算。",7=>"内存不足，请放粗网格。",9=>"已取消计算。",_=>"网格或过孔数据无效。"});
  res.w=mesh.w;res.h=mesh.h;res.pitch=mesh.ds;res.box=[mesh.x0,mesh.y0-mesh.h*mesh.ds,mesh.x0+mesh.w*mesh.ds,mesh.y0];
  res.mapR=taps==null?st[0]:st[11];res.resistance=st[0];res.mv=st[1]*1000;res.mw=st[2]*1000;res.viaMw=st[3]*1000;res.active=(int)st[4];res.iterations=(int)st[5];
  res.residual=st[6];res.discrepancy=st[7];res.peak=st[8]*1000/(mesh.ds*mesh.ds);res.sourceCells=(int)st[9];res.sinkCells=(int)st[10];
  res.layerNames=films.Select(f=>f.name).ToArray();
  if(Math.Min(res.sourceCells,res.sinkCells)<4)res.notes.Add("接触区过小，建议细化网格以减少端点误差。");
  var contacted=new HashSet<(double,double)>();
  for(int j=0;j<curr.Length;j++){
   var (hole,u,v)=meta[j];if(Math.Abs(curr[j])<1e-8)continue;
   contacted.Add((hole.x,hole.y));
   res.barrels.Add(new(hole.x,hole.y,hole.d,curr[j]*1000,1000*Sq(curr[j])/conduct[j],films[u].name,films[v].name));
  }
  res.connectedVias=contacted.Count;
  int wrong=0;
  if(!Floating(expected)){
   foreach(var pin in board.items.SelectMany(p=>p.pins).Where(p=>p.x!=null&&p.net!=expected&&!Floating(p.net))){
    int layer=Array.FindIndex(films,f=>f.name==pin.layer);if(layer<0)continue;
    if(mesh.Disc(layer,pin.x.Value,pin.y.Value,mesh.ds*.77).Any(i=>res.volts[i]>=0))wrong++;
   }
   if(wrong>0)throw new Exception($"当前网格把 {wrong} 个异网引脚连入了路径。已停止出数，请核对坐标或减小步长。");
  }
  res.seconds=watch.Elapsed.TotalSeconds;
  return res;
 }
 // Central estimate from the two signed face currents. Missing faces are insulating.
 // J [A/mm²] = -grad(V) [V/mm] / rho [Ohm mm].
 static void Current(Result r,double amps,double temp){
  double factor=amps/(2*r.pitch*1.724e-5*(1+.00393*(temp-20)));
  int w=r.w,h=r.h;var v=r.volts;
  r.density=new float[v.Length];
  for(int z=0;z<v.Length;z+=w*h){
   for(int y=0;y<h;y++)for(int x=0;x<w;x++){
    int k=z+y*w+x;double a=v[k];if(a<0)continue;
    double left=x>0&&v[k-1]>=0?v[k-1]:a,right=x<w-1&&v[k+1]>=0?v[k+1]:a;
    double top=y>0&&v[k-w]>=0?v[k-w]:a,bottom=y<h-1&&v[k+w]>=0?v[k+w]:a;
    double j=Math.Sqrt(Sq(left-right)+Sq(top-bottom))*factor;
    r.density[k]=(float)j;r.peakJ=Math.Max(r.peakJ,j);
   }
  }
 }
 static void Scale(Result r,double i,bool images,double temp){
  r.maxMv=r.mapR*i*1000;r.mv*=i;r.mw*=i*i;r.viaMw*=i*i;r.peak*=i*i;
  for(int l=0;l<r.layerNames.Length;l++){
   double sum=0;
   for(int n=l*r.w*r.h;n<(l+1)*r.w*r.h;n++)if(r.volts[n]>=0)sum+=r.loss[n];
   r.faceMw.Add(r.layerNames[l],sum*1000*i*i);
  }
  if(Math.Abs(r.faceMw.Values.Sum()+r.viaMw-r.mw)>Math.Max(1e-6,r.mw*2e-5))throw new Exception("分层铜损与总损耗不一致，请核查网格和接触点。");
  r.barrels=r.barrels.Select(t=>t with{ma=t.ma*i,mw=t.mw*i*i}).OrderByDescending(t=>Math.Abs(t.ma)).Take(50).ToList();
  if(images){
   Current(r,i,temp);
   for(int l=0;l<r.layerNames.Length;l++){
    int start=l*r.w*r.h;
    if(!r.volts.AsSpan(start,r.w*r.h).ContainsAnyExcept(-1f))continue;
    r.maps.Add(new(r.layerNames[l],Image(r,start,false,i),Image(r,start,true,i),Image(r,start,false,i,true)));
   }
  }
 }
 static unsafe string Image(Result r,int start,bool power,double amps,bool density=false){
  var pal=power?new[]{0x142943,0x116276,0x00aa96,0xe5c855,0xfa7840,0xd63841}:new[]{0x214f96,0x168ea9,0x12bb9a,0xe7cf59,0xfd9c46,0xe34f37};
  using var bmp=new Bitmap(r.w,r.h,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  var d=bmp.LockBits(new Rectangle(0,0,r.w,r.h),System.Drawing.Imaging.ImageLockMode.WriteOnly,bmp.PixelFormat);
  var colors=new uint[256];
  for(int i=0;i<256;i++){
   double f=i/255.0*5;int k=Math.Min(4,(int)f);double a=f-k;
   uint c=0xff000000;for(int j=0;j<24;j+=8)c|=(uint)(((pal[k]>>j)&255)*(1-a)+((pal[k+1]>>j)&255)*a)<<j;
   colors[i]=c;
  }
  for(int j=0;j<r.h;j++){
   uint* row=(uint*)((byte*)d.Scan0+j*d.Stride);
   for(int k=0;k<r.w;k++){
    int n=start+j*r.w+k;
    if(r.volts[n]<0){row[k]=0;continue;}
    double t=density?Math.Sqrt(r.density[n]/Math.Max(r.peakJ,1e-30)):power?Math.Sqrt(r.loss[n]*1000*amps*amps/(r.pitch*r.pitch*Math.Max(r.peak,1e-30))):1-r.volts[n]*1000*amps/r.maxMv;
    row[k]=colors[Math.Clamp((int)(255*t),0,255)];
   }
  }
  bmp.UnlockBits(d);using var ms=new MemoryStream();bmp.Save(ms,System.Drawing.Imaging.ImageFormat.Png);return Convert.ToBase64String(ms.ToArray());
 }
 static RunResult Multiple(Board b,Scenario s,int[] cancel,bool maps){
  if(s.mode!="current"||s.a==null||s.b==null||s.loop&&(s.c==null||s.d==null))throw new Exception("多负载仅支持恒流，先设置主负载和公共输入端。");
  if(s.branches.Length>23)throw new Exception("最多 24 个负载。");
  var branches=new[]{new Branch{plus=s.b,minus=s.c,amps=s.amps}}.Concat(s.branches).ToArray();
  int n=branches.Length;
  double total=branches.Sum(t=>Check(t.amps,.000001,100000,"负载电流 A"));
  double[] weights=branches.Select(t=>t.amps/total).ToArray(),supply=new double[n],ground=new double[n];
  var a=Compute(b,s,s.a,s.b,cancel,branches.Select(t=>t.plus).ToArray(),weights,supply);
  var g=s.loop?Compute(b,s,s.d,s.c,cancel,branches.Select(t=>t.minus).ToArray(),weights,ground,true):null;
  if(g!=null&&g.layerNames.SequenceEqual(a.layerNames))for(int k=0;k<a.volts.Length;k++)if(a.volts[k]>=0&&g.volts[k]>=0)throw new Exception("供电与回流在网格上连通，请检查网格和选点。");
  double r=a.resistance+(g?.resistance??0)+s.extra*.001;
  var result=new RunResult{inputs=s,supply=a,ground=g,totalR=r,amps=total,totalW=total*total*r,extraW=total*total*s.extra*.001,status=s.loop?"多负载 · 供电与回流":"多负载 · 理想回流"};
  for(int k=0;k<n;k++){
   var t=branches[k];double drop=(supply[k]+ground[k]+.001*s.extra)*total,u=s.voltage-drop;
   if(u<=0)throw new Exception(t.plus.label+" 处所需压降超过电源电压。");
   if(t.min.HasValue!=t.max.HasValue||t.min>=t.max)throw new Exception("检查每个负载的工作电压上下限。");
   result.readings.Add(new(t.plus.label,s.loop?t.minus.label:"理想回流",t.amps,supply[k]*total*1000,ground[k]*total*1000,u,u*t.amps,t.min,t.max));
   if(k==0){result.delivered=u;result.drop=drop;}
   result.loadW+=t.amps*u;
  }
  if(Math.Abs(result.totalW+result.loadW-s.voltage*total)>Math.Max(1e-9,result.totalW*2e-5))throw new Exception("多负载能量校验不通过。");
  Scale(a,total,maps,s.temp);if(g!=null)Scale(g,total,maps,s.temp);return result;
 }
 public static RunResult Solve(Board board,Scenario s,int[] cancel,bool maps=true){
  Check(s.voltage,.0001,2000,"电源电压 V");Check(s.temp,-60,200,"铜温 ℃");Check(s.thick,1,1000,"铜厚 μm");Check(s.plating,1,250,"孔铜厚度 μm");Check(s.depth,.02,30,"板厚 mm");Check(s.pitch,.005,2,"网格 mm");Check(s.extra,0,1000000,"附加串阻 mΩ");Check(s.ox,-.5,.5,"偏移");Check(s.oy,-.5,.5,"偏移");
  if(s.loop&&s.a!=null&&s.c!=null&&!Floating(s.a.net)&&s.a.net==s.c.net)throw new Exception("供电与回流应属于不同的网络，请核对端点。");
  if(s.loop&&new[]{s.a?.net,s.b?.net}.Any(n=>!Floating(n)&&(n==s.c?.net||n==s.d?.net)))throw new Exception("供电与回流使用相同网络，请核对所选引脚。");
  if(s.mode=="current")Check(s.amps,.000001,1e5,"负载电流 A");
  else if(s.mode=="resistor")Check(s.load,.000001,1e10,"负载电阻 Ω");
  else if(s.mode=="power")Check(s.load,.000001,1e7,"负载功率 W");
  else if(s.mode=="device")Devices.Validate(s);
  else throw new Exception("未知负载类型。");
  if(s.branches?.Length>0)return Multiple(board,s,cancel,maps);
  var a=Compute(board,s,s.a,s.b,cancel);
  var c=s.loop?Compute(board,s,s.c,s.d,cancel):null;
  if(c!=null){
   if(a.layerNames.SequenceEqual(c.layerNames)){
    for(int k=0;k<a.volts.Length;k++)if(a.volts[k]>=0&&c.volts[k]>=0)throw new Exception("供电和回流在网格上连通，请确认端点和铜箔间距后复算。");
   }
  }
  double r=a.resistance+(c?.resistance??0)+s.extra*.001;
  var evaluation=s.mode=="device"?Devices.Evaluate(s,r):null;
  double i=s.mode switch{
   "device"=>evaluation.work.amps.Value,
   "resistor"=>s.voltage/(r+Check(s.load,.000001,1e10,"负载电阻 Ω")),
   "power"=>2*Check(s.load,.000001,1e7,"负载功率 W")/(s.voltage+Math.Sqrt(Sq(s.voltage)-4*r*s.load)),
   _=>Check(s.amps,.000001,1e5,"负载电流 A")
  };
  if(!double.IsFinite(i))throw new Exception("该供电路径无法满足恒功率负载，已超出最大可传输功率。");
  if(i*r>=s.voltage)throw new Exception("所需压降不小于电源电压，恒流假设不成立。请减小电流或核查回路。");
  Scale(a,i,maps,s.temp);if(c!=null)Scale(c,i,maps,s.temp);
  return new RunResult{device=evaluation,supply=a,ground=c,totalR=r,amps=i,drop=i*r,delivered=s.voltage-i*r,totalW=i*i*r,loadW=i*(s.voltage-i*r),extraW=i*i*s.extra*.001,status=s.loop?"供电与回流":"单条铜路，假设理想回流",inputs=s};
 }
}

