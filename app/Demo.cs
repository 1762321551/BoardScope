using static BoardScope.Files;
namespace BoardScope;
static class Demo{
 public static Board Board(){
  var b=new Board{title="双层电源板",type="演示工程",demo=true,info="教学示例 · 64 × 40 mm"};
  Film top=new Film{name="F.Cu",side="top",order=1},bottom=new Film{name="B.Cu",side="bottom",order=2};
  var profile=new Film{name="Edge.Cuts",role="outline"};b.layers.AddRange([top,bottom,profile]);
  void Line(Film layer,string net,double width,params double[] xy){
   for(int i=2;i+1<xy.Length;i+=2)layer.Add("l",[xy[i-2],xy[i-1],xy[i],xy[i+1],width],false,net);
  }
  Line(profile,"",.08,0,2,2,0,62,0,64,2,64,38,62,40,2,40,0,38,0,2);
  foreach(int x in new[]{4,60})foreach(int y in new[]{4,36}){
   b.holes.Add(new(x,y,2.8,false));
   bottom.Add("c",[x,y,5],true);
  }
  var plane=new Figure("p",[1,2.5,2.5,1,61.5,1,63,2.5,63,37.5,61.5,39,2.5,39,1,37.5],false,"GND");
  bottom.shapes.Insert(0,plane);
  void Via(double x,double y){
   b.holes.Add(new(x,y,.40,true));
   foreach(var f in new[]{top,bottom})f.Add("c",[x,y,.95],false,"GND");
  }
  Part New(string id,string value,string footprint,double x,double y){
   var p=b.Get(id,"示例");p.value=value;p.package=footprint;p.x=x;p.y=y;p.layer="F.Cu";return p;
  }
  void Pad(Part p,string no,string title,string net,double x,double y,double w,double h,bool through=false){
   p.Pin(no,net,title,x,y,top.name,Math.Min(w,h));string key=p.id+"."+no;
   top.Add("r",[x,y,w,h],false,net,key);
   if(through){
    b.holes.Add(new(x,y,1.1,true));if(net!="GND")bottom.Add("c",[x,y,w+1.4],true);
    bottom.Add("c",[x,y,w],false,net,key);
   }
  }
  var j=New("J1","5 V 输入","P5.08",6,20);
  Pad(j,"1","VIN","VBUS",6,22.54,3.5,3.5,true);Pad(j,"2","GND","GND",6,17.46,3.5,3.5,true);
  var u=New("U1","示例负载","QFN-16",46,22);
  u.mpn="BSW5000";
  string[] nets=["VBUS","GND","EN","FB","OUT_A","OUT_B","SENSE","FAULT","AUX1","AUX2","AUX3","AUX4","CTRL","BIAS","SYNC","REF"];
  for(int i=0;i<16;i++){
   int side=i/4,t=i%4;
   double x=side switch{0=>42,1=>43.75+t*1.5,2=>50,_=>48.25-t*1.5};
   double y=side switch{0=>24.25-t*1.5,1=>18,2=>19.75+t*1.5,_=>26};
   Pad(u,(i+1).ToString(),i==0?"VIN":nets[i],nets[i],x,y,side%2==0?1.65:.85,side%2==0?.85:1.65);
  }
  Pad(u,"17","EP","GND",46,22,4.7,4.7);
  foreach(double x in new[]{44.5,46,47.5})foreach(double y in new[]{20.5,22,23.5})Via(x,y);
  Line(top,"GND",.65,42,22.75,44.5,22.75);
  Line(top,"VBUS",2.6,6,22.54,13,22.54,18.71,28.25,28.1,28.25);
  Line(top,"VBUS",.60,28.1,28.25,31,28.25,35,24.25,42,24.25);
  Line(top,"GND",1.4,6,17.46,13,17.46,16,14.46,20,14.46);
  Via(18,14.46);Via(20,14.46);Via(40,22.75);Line(top,"GND",.65,40,22.75,42,22.75);
  void Pair(string id,string value,string n1,string n2,double x,double y,bool horizontal=false){
   var p=New(id,value,"0805",x,y);double dx=horizontal?1.15:0,dy=horizontal?0:1.15;
   Pad(p,"1","1",n1,x-dx,y+dy,horizontal?1.2:1.55,horizontal?1.55:1.2);
   Pad(p,"2","2",n2,x+dx,y-dy,horizontal?1.2:1.55,horizontal?1.55:1.2);
  }
  foreach(var (i,x) in new[]{(1,12.0),(2,15.5),(3,19.0)}){
   Pair("C"+i,i==1?"22 µF":"100 nF","VBUS","GND",x,20);
   Line(top,"VBUS",.62,x,21.15,x,i==1?22.54:i==2?25.04:28.25);
   Line(top,"GND",.62,x,18.85,x,17.46-(i==1?0:i==2?2.5:3));
  }
  Pair("C4","1 µF","VBUS","GND",37,23.1);
  Line(top,"GND",.5,37,21.95,38.3,21.95,39.1,22.75,40,22.75);
  Pair("R1","10 kΩ","EN","GND",34,17.5);
  Line(top,"EN",.38,34,18.65,37.4,18.65,40,21.25,42,21.25);Via(32,16.35);Line(top,"GND",.44,32,16.35,34,16.35);
  Pair("R2","47 kΩ","FB","GND",38,14.5);
  Line(top,"FB",.36,38,15.65,38,16.75,41,19.75,42,19.75);Via(36,13.35);Line(top,"GND",.45,36,13.35,38,13.35);
  var outp=New("J2","扩展接口","P2.54",58,22);
  for(int k=0;k<4;k++){
   double y=18.19+2.54*k;
   Pad(outp,(k+1).ToString(),nets[8+k],nets[8+k],58,y,1.7,1.7,true);
   Line(top,nets[8+k],.35,50,19.75+k*1.5,52.8+k*.55,19.75+k*1.5,52.8+k*.55+Math.Abs(y-19.75-k*1.5),y,58,y);
  }
  for(int k=0;k<4;k++){
   double x=42.19+2.54*k;
   var p=New("TP"+(k+1),nets[4+k],"Ø 1.5",x,8);
   p.Pin("1",nets[4+k],nets[4+k],x,8,"F.Cu",1.5);top.Add("c",[x,8,1.5],false,nets[4+k],p.id+".1");
   Line(top,nets[4+k],.36,43.75+1.5*k,18,43.75+1.5*k,15-k*.58,x,15-k*.58-Math.Abs(x-43.75-1.5*k),x,8);
   double upper=48.25-k*1.5,ux=49.81-k*2.54;
   Pair("R"+(k+3),"1 kΩ",nets[12+k],"GND",ux,33.2);
   Line(top,nets[12+k],.32,upper,26,upper,28+k*.3,ux,28+k*.3+Math.Abs(upper-ux),ux,34.35);
   top.shapes.RemoveAll(t=>t.pin=="R"+(k+3)+".2");
   var rpart=b.byId["R"+(k+3)];rpart.pins[1].y=36.65;
   top.Add("r",[ux,36.65,1.55,1.2],false,"GND",rpart.id+".2");
   rpart.y=35.5;
   Via(ux,38);Line(top,"GND",.36,ux,36.65,ux,38);
  }
  var test=New("TP5","VBUS","Ø 1.6",24,33);
  test.Pin("1","VBUS","5V",24,33,"F.Cu",1.6);top.Add("c",[24,33,1.6],false,"VBUS","TP5.1");Line(top,"VBUS",.6,24,28.25,24,33);
  b.Source("示例电源板 · 内置几何");b.Note("示例用于学习电流路径，U1 为假想负载，电流及供电窗口均为演示值。");
  b.Finish();return b;
 }
}
