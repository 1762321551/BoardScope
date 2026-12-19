using static BoardScope.Files;
namespace BoardScope;

// Positive signal layers only. Build the geometry in temporary lists and commit
// only after all records, net indices and stored polygon fills are accounted for.
static partial class Altium {
 const double Unit=.00000254;
 static void Verify(bool ok,string issue){if(!ok)throw new InvalidDataException(issue);}
 static int Word(byte[] a,int pos)=>BitConverter.ToUInt16(a,pos);
 static int I32(byte[] a,int pos)=>BitConverter.ToInt32(a,pos);
 static double Distance(byte[] a,int pos)=>Unit*I32(a,pos);
 static byte[] Block(byte[] data,ref int offset){
  Verify(offset>=0&&offset<=data.Length-4,"记录头不完整");
  int n=I32(data,offset)&0xffffff;offset+=4;
  Verify(n<=data.Length-offset,"记录长度有误");
  var result=data[offset..(offset+n)];offset+=n;return result;
 }
 static IEnumerable<byte[]> Primitives(string path,string stream,int tag){
  byte[] data=Read(path,stream+"/Data");int k=0,total=0;
  int expected=I32(Read(path,stream+"/Header"),0);
  while(k<data.Length){
   Verify(data[k++]==tag,"不支持的 "+stream+" 图元");
   var row=Block(data,ref k);
   if(tag==5)Block(data,ref k);
   Verify(row.Length>=13,"图元数据不完整");
   yield return row;total++;
  }
  Verify(total==expected,stream+" 记录数与表头不一致");
 }
 static void ExtractCopper(Board b,string path){
  var rules=Records(Read(path,"Board6/Data")).First();
  var nets=Records(Read(path,"Nets6/Data")).Select(d=>d.Val("Name")).ToArray();
  var stack=new Dictionary<int,Film>();
  int prev=0,n=1;
  var desc=new List<string>();
  while(n>0){
   Verify(n<=32&&!stack.ContainsKey(n),"发现负片内电层或特殊叠层");
   string key="LAYER"+n;
   Verify(int.Parse(rules.Val(key+"PREV"))==prev,"叠层顺序不一致");
   string title=n switch{1=>"F.Cu",32=>"B.Cu",_=>"In"+stack.Count+".Cu"};
   var layer=new Film{name=title,order=stack.Count+1,side=n==1?"top":n==32?"bottom":"inner",file=Path.GetFileName(path)};
   stack.Add(n,layer);
   var copper=MM(rules.Val(key+"COPTHICK"))*1000;
   desc.Add(title+" = "+rules.Val(key+"NAME")+(copper>0?$" ({copper:0.###} μm)":""));
   prev=n;n=int.Parse(rules.Val(key+"NEXT"));
  }
  Verify(prev==32&&stack.Count>=2,"缺少顶层或底层");
  Verify(Read(path,"EmbeddedBoards6/Data").Length==0,"有嵌入式拼板");
  Verify(I32(Read(path,"BoardRegions/Header"),0)<=1,"不支持多叠层区域");
  var border=new List<(double x,double y)>();
  for(int i=0;rules.ContainsKey("VX"+i);i++){
   Verify(rules.Val("KIND"+i)=="0","板框含圆弧或未知图元");
   border.Add((MM(rules.Val("VX"+i)),MM(rules.Val("VY"+i))));
  }
  Verify(border.Count>=3&&border.Count<=100000,"板框记录不完整");
  double x0=border.Min(a=>a.x),x1=border.Max(a=>a.x),y0=border.Min(a=>a.y),y1=border.Max(a=>a.y);
  Verify(x1-x0>.01&&y1-y0>.01,"板框尺寸异常");
  var edge=new Film{name="Board Outline",side="",role="outline",file=Path.GetFileName(path)};
  for(int i=0;i<border.Count;i++){
   var a=border[i];var z=border[(i+1)%border.Count];
   if(a!=z)edge.Add("l",[a.x,a.y,z.x,z.y,.05]);
  }
  var holes=new List<Hole>();
  string Net(byte[] d){
   var ni=Word(d,3);
   Verify(ni==65535||ni<nets.Length,"网络索引无效");
   return ni==65535?"":nets[ni];
  }
  bool Copper(byte[] d){
   if(d[0]>=39&&d[0]<=54)throw new InvalidDataException("发现负片内电层图元");
   if(d[0]==74)return true;
   if(d[0]>32)return false;
   Verify(stack.ContainsKey(d[0]),"图元位于未启用信号层");return true;
  }
  foreach(var r in Primitives(path,"Arcs6",1).Concat(Primitives(path,"Fills6",6)).Concat(Primitives(path,"Texts6",5)))
   Verify(!Copper(r)||(r[2]&2)!=0,"铜上有圆弧、文字或特殊填充");
  int tracks=0,vias=0,pads=0,fills=0,outside=0;
  foreach(var r in Primitives(path,"Tracks6",4)){
   if(!Copper(r)||(r[2]&2)!=0)continue;
   Verify(r[0]!=74&&r.Length>=33&&Word(r,5)==65535,"走线含特殊图元或网格覆铜");
   Verify(Distance(r,29)>0,"走线宽度无效");
   stack[r[0]].Add("l",[Distance(r,13),Distance(r,17),Distance(r,21),Distance(r,25),Distance(r,29)],false,Net(r));
   tracks++;
  }
  foreach(var r in Primitives(path,"Vias6",3)){
   Verify(r.Length>=31&&r[0]==74&&r[29]==1&&r[30]==32,"不支持盲埋孔或非标准过孔");
   double x=Distance(r,13),y=Distance(r,17),diam=Distance(r,21),drill=Distance(r,25);
   Verify(drill>0&&drill<diam,"孔或焊环尺寸异常");
   foreach(var layer in stack.Values)layer.Add("c",[x,y,diam],false,Net(r));
   holes.Add(new Hole(x,y,drill,true,"L1","L"+stack.Count));vias++;
  }
  var pd=Read(path,"Pads6/Data");int k=0;
  while(k<pd.Length){
   Verify(pd[k++]==2,"焊盘对象类型异常");
   for(int j=0;j<4;j++)Block(pd,ref k);
   var r=Block(pd,ref k);var more=Block(pd,ref k);
   Verify(r.Length>=61&&more.Length==0&&Copper(r),"不支持自定义焊盘或焊盘叠层");
   double x=Distance(r,13),y=Distance(r,17),drill=Distance(r,45),rot=BitConverter.ToDouble(r,52);
   Verify(double.IsFinite(rot)&&Math.Abs(rot-90*Math.Round(rot/90))<.001,"焊盘角度不是直角倍数");
   if(r[0]==74){
    Verify(drill>0&&r[60]==1,"不支持非金属化或无钻孔的多层焊盘");
    holes.Add(new Hole(x,y,drill,true,"L1","L"+stack.Count));
   }else Verify(drill==0,"单层焊盘带孔");
   foreach(var (id,layer) in stack){
    if(id!=r[0]&&r[0]!=74)continue;
    int which=id==1?0:id==32?2:1;
    double w=Distance(r,21+8*which),h=Distance(r,25+8*which);
    if((int)Math.Round(rot/90)%2!=0)(w,h)=(h,w);
    Verify(w>drill&&h>drill,"孔径或焊盘尺寸无效");
    if(r[49+which]==2)layer.Add("r",[x,y,w,h],false,Net(r));
    else if(r[49+which]==1&&Math.Abs(w-h)<1e-6)layer.Add("c",[x,y,w],false,Net(r));
    else throw new InvalidDataException("含长圆、异形或其他未支持的焊盘");
   }
   pads++;
  }
  Verify(pads==I32(Read(path,"Pads6/Header"),0),"焊盘总数不一致");
  var polys=Records(Read(path,"Polygons6/Data")).ToList();
  var seen=new HashSet<int>();
  foreach(var r in Primitives(path,"Regions6",11)){
   if(!Copper(r)||(r[2]&2)!=0)continue;
   Verify(r[0]!=74&&r.Length>26&&Word(r,16)==0,"多层或挖空区域需用制造文件");
   int header=I32(r,18);
   Verify(header>=0&&header<=r.Length-26,"覆铜头信息不完整");
   string meta=Encoding.Latin1.GetString(r,22,header);
   Verify(meta.Contains("|KIND=0|")&&meta.Contains("|ISBOARDCUTOUT=FALSE|"),"异形覆铜或开槽需用制造文件");
   int offset=22+header;int vertices=I32(r,offset);offset+=4;
   Verify(vertices>=3&&vertices<=2000000&&offset+16L*vertices==r.Length,"含嵌套挖空或顶点数量错误");
   var coords=new double[vertices*2];
   double left=double.MaxValue,right=double.MinValue,top=double.MinValue,bottom=double.MaxValue;
   for(int j=0;j<vertices;j++){
    var x=coords[j*2]=Unit*BitConverter.ToDouble(r,offset+16*j);
    var y=coords[j*2+1]=Unit*BitConverter.ToDouble(r,offset+16*j+8);
    left=Math.Min(left,x);right=Math.Max(right,x);bottom=Math.Min(bottom,y);top=Math.Max(top,y);
   }
   int parent=Word(r,5);
   if(parent!=65535){
    Verify(parent<polys.Count&&polys[parent].Val("HATCHSTYLE").Equals("Solid",StringComparison.OrdinalIgnoreCase),"网格覆铜或无效的父区域");
    Verify(int.TryParse(polys[parent].Val("NET"),out int net)&&net==Word(r,3),"覆铜网络与填充区域不对应");
    seen.Add(parent);fills++;
   }else if(Word(r,3)==65535&&(left>x1||right<x0||bottom>y1||top<y0)){
    outside++;continue;
   }
   stack[r[0]].Add("p",coords,false,Net(r));
  }
  Verify(seen.Count==polys.Count,"有覆铜缺少已保存的填充");
  Verify(stack.Values.All(s=>s.shapes.Count>0),"有空铜层");
  b.layers.AddRange(stack.Values);b.layers.Add(edge);b.holes.AddRange(holes);
  b.info=$"AD 直接读取 · {stack.Count} 个正片铜层";
  b.Note($"直接读取 AD 正片铜层。走线 {tracks} 段，过孔 {vias} 个，焊盘 {pads} 个，覆铜 {polys.Count} 个、已存填充 {fills} 块。已略过 {outside} 个完全位于板框外的无网络区域。");
  b.Note("层序和设计铜厚供核对，求解前请按实物设置。"+string.Join("，",desc));
  b.Note("使用已保存的实心覆铜，按等径通孔和直角焊盘解析，不计算禁布区或重铺。请与同版制造文件复核。追加光绘将优先使用光绘和配套钻孔。");
 }
 public static void Copper(Board b,string path){
  try{ExtractCopper(b,path);}
  catch(Exception ex){b.Note("已保留器件数据，未直接采用 AD 铜层。"+ex.Message+"。请追加同版 Gerber 和钻孔，确认坐标原点。");}
 }
}
