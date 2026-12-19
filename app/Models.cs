namespace BoardScope;
public class Terminal{
 public string no="",net="",name="",layer="";
 public double? x,y;
 public double diameter;
}
public class Part{
 public string id="",value="",mpn="",package="",device="",layer="",source="",sheet="",schematicValue="";
 public bool dnp;
 public double? x,y;
 public double angle;
 public List<Terminal> pins=new();
 public string kind=>Regex.Match(id.ToUpperInvariant(),@"^[A-Z]+").Value switch{
 "U" or "IC" or "DA" or "MCU"=>"芯片","Q" or "M"=>"晶体管","R" or "RN" or "RS"=>"电阻","C" or "CNW"=>"电容","L" or "FB" or "T"=>"电感 / 磁性","D" or "LED" or "ZD" or "TVS"=>"二极管","F" or "PF"=>"保险丝","P" or "J" or "XH" or "CN"=>"连接器","TP"=>"测试点","X" or "Y"=>"晶振","SW" or "K" or "S"=>"开关","H" or "MH"=>"机械","VR" or "REG"=>"稳压器",_=>"其他"};
 public Terminal Pin(string number,string network="",string title="",double? px=null,double? py=null,string side="",double diam=0){
  number=number.Trim();network=network.Trim();title=title.Trim();
  var p=pins.FirstOrDefault(q=>q.no==number&&(px==null||q.x==null||(Math.Abs(q.x.Value-px.Value)<.003&&Math.Abs(q.y.Value-py.Value)<.003)));
  if(p==null){p=new Terminal{no=number};pins.Add(p);}
  if(network!=""&&p.net=="")p.net=network;
  if(title!=""&&p.name=="")p.name=title;
  if(px.HasValue){p.x=px;p.y=py;if(side.Length>0)p.layer=side;if(diam>0)p.diameter=diam;}
  return p;
 }
}
public record Hole(double x,double y,double d,bool plated,string first="",string last="");
public record Figure(string kind,double[] data,bool clear=false,string net="",string pin="",string displayNet=null){
 [JsonIgnore] public string Name=>!Files.Floating(net)?net:displayNet??"";
}
public class Film{
 public string name="",role="copper",side="",file="";
 public int order=100;
 public List<Figure> shapes=new();
 public List<string> issues=new();
 public bool trusted=true;
 public double minWidth=999;
 public void Problem(string msg){trusted=false;if(issues.Count<8&&!issues.Contains(msg))issues.Add(msg);}
 public void Add(string kind,double[] data,bool clear=false,string net="",string pin=""){
  if(shapes.Count>400000)throw new Exception("单层图元过多，请拆分文件。");
  if(data.Any(t=>!double.IsFinite(t)||Math.Abs(t)>20000))throw new Exception("图形坐标超出 20 m，请检查单位及小数位。");
  shapes.Add(new(kind,data,clear,net,pin));
  if(kind=="l"&&data[4]>.001&&!clear)minWidth=Math.Min(minWidth,data[4]);
 }
}
public class Board{
 public string title="",type="",info="";
 public List<string> notes=new(),sources=new();
 public List<Film> layers=new();
 public List<Hole> holes=new();
 [JsonIgnore]public List<Hole> referenceHoles;
 public Dictionary<string,double> designCopper=new();
 public bool mismatchedDrill;
 public bool preview=>layers.Any(f=>f.role=="preview")&&!layers.Any(f=>f.role=="copper");
 public void EnsurePlacement(){
  if(layers.Any(f=>f.shapes.Count>0&&f.role is "copper" or "unknown"))return;
  foreach(var (name,side,ord) in new[]{("F.Cu","top",1),("B.Cu","bottom",98)}){
   var matches=items.Where(p=>p.x.HasValue&&p.y.HasValue&&p.layer==name).ToList();
   if(matches.Count==0||layers.Any(z=>z.name==name||z.side==side&&z.role=="preview"))continue;
   var layer=new Film{role="preview",name=name,side=side,order=ord};
   foreach(var p in matches){
    foreach(var pin in p.pins.Where(t=>t.x.HasValue&&t.y.HasValue)){
     double w=pin.diameter is >=.06 and <=8?pin.diameter:.42;
     layer.Add("c",[pin.x.Value,pin.y.Value,w],false,pin.net,p.id+"."+pin.no);
    }
    if(!p.pins.Any(t=>t.x.HasValue))layer.Add("c",[p.x.Value,p.y.Value,.55],false,"",p.id);
   }
   layers.Add(layer);
  }
 }
 public List<Part> items=new();
 public bool tentative=false,demo=false,positions=true;
 public double[] box=[0,0,80,48];
 // The preview uses the centre line of the BRD outline. Do not move or crop the solver grid.
 public double[] frame;
 public double[] viewBox=>frame is {Length:4}&&frame.All(v=>double.IsFinite(v)&&Math.Abs(v)<=20000)&&frame[2]-frame[0]>.1&&frame[3]-frame[1]>.1?frame:box;
 internal void SetFrame(){
  var lines=layers.Where(l=>l.role=="outline").SelectMany(l=>l.shapes).Where(f=>f.kind=="l").ToList();
  if(lines.Count<3)return;
  var points=lines.SelectMany(f=>new[]{(x:f.data[0],y:f.data[1]),(x:f.data[2],y:f.data[3])}).ToArray();
  double l=points.Min(p=>p.x),r=points.Max(p=>p.x),bot=points.Min(p=>p.y),top=points.Max(p=>p.y);
  var parts=items.Where(p=>p.x.HasValue&&p.y.HasValue).ToArray();
  if(r-l<.2||top-bot<.2||parts.Count(p=>p.x>=l-1&&p.x<=r+1&&p.y>=bot-1&&p.y<=top+1)<parts.Length*.92)return;
  frame=[l,bot,r,top];
 }
 [JsonIgnore]public Dictionary<string,Part> byId=new(StringComparer.OrdinalIgnoreCase);
 public void Note(string msg){if(!notes.Contains(msg)&&notes.Count<40)notes.Add(msg);}
 public void Source(string path){var n=Path.GetFileName(path);if(!sources.Contains(n)&&sources.Count<150)sources.Add(n);}
 public Part Get(string id,string source=""){
  id=id.Trim();
  if(!byId.TryGetValue(id,out var v)){byId[id]=v=new Part{id=id,source=source};items.Add(v);}
  if(source!=""&&!v.source.Split(" + ").Contains(source))v.source=v.source==""?source:v.source+" + "+source;
  return v;
 }
 public static string Natural(string x)=>Regex.Replace(x,@"\d+",m=>m.Value.PadLeft(9,'0'));
 public void Finish(){
  EnsurePlacement();
  layers.RemoveAll(l=>l.shapes.Count==0&&l.issues.Count==0);
  layers=layers.OrderBy(l=>l.role is "copper" or "preview"?0:l.role=="outline"?1:2).ThenBy(l=>l.order).ThenBy(l=>Natural(l.name)).ToList();
  var aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  int idx=0;int nCu=layers.Count(l=>l.role=="copper");
  foreach(var l in layers){
   string key=l.name;int a=1;
   while(aliases.ContainsKey(l.name))l.name=key+" · "+(++a);
   aliases[l.name]=l.name;
   if(l.role=="copper"){
    idx++;aliases["L"+idx]=l.name;
    if(l.side=="top"||l.name=="F.Cu"){aliases["F.Cu"]=l.name;aliases["TOP"]=l.name;}
    if(l.side=="bottom"||l.name=="B.Cu"){aliases["B.Cu"]=l.name;aliases["BOTTOM"]=l.name;}
   }
   if(l.role=="preview"){
    if(l.side=="top"){aliases["F.Cu"]=l.name;aliases["TOP"]=l.name;}
    if(l.side=="bottom"){aliases["B.Cu"]=l.name;aliases["BOTTOM"]=l.name;}
   }
   if(!l.trusted&&l.role!="preview")Note(l.name+" 有未解析图形，禁用该层求解。"+string.Join("、",l.issues.Take(3)));
  }
  foreach(var part in items){
   part.layer=aliases.GetValueOrDefault(part.layer,part.layer);
   foreach(var p in part.pins)p.layer=aliases.GetValueOrDefault(p.layer,p.layer);
   part.pins=part.pins.OrderBy(p=>Natural(p.no)).ToList();
   var pts=part.pins.Where(p=>p.x.HasValue).ToArray();
   if(!part.x.HasValue&&pts.Length>0){part.x=pts.Average(p=>p.x.Value);part.y=pts.Average(p=>p.y.Value);part.layer=pts[0].layer;}
  }
  items=items.OrderBy(p=>Natural(p.id),StringComparer.OrdinalIgnoreCase).ToList();
  double x0=double.MaxValue,y0=x0,x1=-x0,y1=x1;
  void Pt(double x,double y,double r=0,double ry=-1){if(ry<0)ry=r;x0=Math.Min(x0,x-r);x1=Math.Max(x1,x+r);y0=Math.Min(y0,y-ry);y1=Math.Max(y1,y+ry);}
  foreach(var l in layers.Where(l=>l.role=="outline"||l.role=="copper"||nCu==0))foreach(var f in l.shapes){
   var d=f.data;
   switch(f.kind){case "l":Pt(d[0],d[1],d[4]/2);Pt(d[2],d[3],d[4]/2);break;
    case "c":Pt(d[0],d[1],d[2]/2);break;
    case "r":case "o":Pt(d[0],d[1],d[2]/2,d[3]/2);break;
    default:for(int k=0;k+1<d.Length;k+=2)Pt(d[k],d[k+1]);break;}
  }
  if(x1<x0)foreach(var p in items.Where(p=>p.x.HasValue))Pt(p.x.Value,p.y.Value,2);
  if(x1>=x0)box=[x0,y0,Math.Max(x1,x0+.2),Math.Max(y1,y0+.2)];
  if(items.Count==0&&layers.Count==0)throw new Exception("未找到可读取的器件或图形。"+string.Join(" ",notes.Take(3)));
  if(items.Count==0)Note("光绘里没有器件位号。可补充 BOM 表和网表，或在铜箔上直接点选电流端点。");
  if(nCu==0)Note(preview?"当前为布局预览，焊盘尺寸可能为示意。追加同版铜层和钻孔后才能计算。":"当前只有器件或辅助图层。添加同一版铜层 Gerber 后可计算压降。");
  else if(nCu>1&&!holes.Any(h=>h.plated))Note("未读到金属化钻孔，默认只计算单层。层间连接需提供 PTH 钻孔。");
  if(positions&&items.Any(p=>p.x.HasValue&& (p.x<box[0]-1||p.x>box[2]+1||p.y<box[1]-1||p.y>box[3]+1))&&nCu>0)Note("部分器件超出光绘范围。请核对坐标原点与版本，避免错误选点。");
  if(items.GroupBy(p=>p.id).Any(g=>g.Count()>1))Note("发现重复位号。");
 }
}
public static class Files {
 public static JsonSerializerOptions Json=new(){IncludeFields=true,PropertyNameCaseInsensitive=true,DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull,MaxDepth=80};
 public static string Pack(object o)=>JsonSerializer.Serialize(o,Json);
 public static string Text(string path){
  if(new FileInfo(path).Length>100*1024*1024)throw new Exception("单个文件超过 100 MB，请拆分。");
  byte[] data=File.ReadAllBytes(path);
  if(data.Length>=2&&data[0]==0xff&&data[1]==0xfe)return Encoding.Unicode.GetString(data,2,data.Length-2);
  try{return new UTF8Encoding(false,true).GetString(data).TrimStart('\ufeff');}catch{return Encoding.GetEncoding(936).GetString(data);}
 }
 public static double Num(string s,double fallback=0)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)?v:fallback;
 public static double Must(string s)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)?v:throw new Exception("无法识别数值："+s[..Math.Min(s.Length,36)]);
 public static string Ext(string path)=>Path.GetExtension(path).ToLowerInvariant();
 public static string Stem(string path)=>Path.GetFileNameWithoutExtension(path);
 public static string Val(this Dictionary<string,string> d,params string[] keys){foreach(var k in keys)if(d.TryGetValue(k,out var v)&&!string.IsNullOrWhiteSpace(v)&&v!="*")return v.Trim();return "";}
 public static Dictionary<string,string> Map()=>new(StringComparer.OrdinalIgnoreCase);
 public static string First(params string[] options)=>options.FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x)&&x!="*")??"";
 public static bool Valid(string s)=>s.Length>0&&s.Length<100&&!s.StartsWith('#')&&!s.Contains('?')&&!s.StartsWith("Sheet",StringComparison.OrdinalIgnoreCase);
 public static bool Floating(string s)=>string.IsNullOrWhiteSpace(s)||s is "NC" or "N/C" or "No Net" or "<no net>"||s.StartsWith("unconnected-",StringComparison.OrdinalIgnoreCase);
 public static string Nice(string s)=>s.Replace('\0',' ').Trim();
 public static string NewDir()=>Directory.CreateDirectory(Path.Combine(Program.work,Guid.NewGuid().ToString("N"))).FullName;
 public static string Exe(string id){
  string[] options=id=="kicad-cli.exe"?[Environment.GetEnvironmentVariable("BOARDSCOPE_KICAD"),@"C:\Program Files\KiCad\10.0\bin\kicad-cli.exe",@"C:\Program Files\KiCad\9.0\bin\kicad-cli.exe"]:[Environment.GetEnvironmentVariable("BOARDSCOPE_EXTRACTA"),@"C:\Cadence\SPB_25.1\tools\bin\extracta.exe",@"C:\Cadence\SPB_24.1\tools\bin\extracta.exe",@"C:\Cadence\SPB_23.1\tools\bin\extracta.exe"];
  return options.Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(';').Where(Path.IsPathFullyQualified).Select(d=>Path.Combine(d.Trim('"'),id))).FirstOrDefault(File.Exists)??"";
 }
 public static string Run(string exe,string dir,params string[] args){
  if(!File.Exists(exe))throw new Exception("未检测到所需的本地 EDA 转换工具。");
  var cfg=new ProcessStartInfo(exe){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  foreach(var a in args)cfg.ArgumentList.Add(a);
  using var p=Process.Start(cfg);var a1=p.StandardOutput.ReadToEndAsync();var a2=p.StandardError.ReadToEndAsync();
  if(!p.WaitForExit(150000)){try{p.Kill(true);}catch{}throw new Exception("EDA 转换超过 150 秒。请导出网表和光绘后导入。");}
  string s=a1.Result+" "+a2.Result;
  if(p.ExitCode!=0)throw new Exception(Path.GetFileName(exe)+" 导出失败。"+s[Math.Max(0,s.Length-320)..].Trim());
  return s;
 }
 public static void Merge(Part p,Dictionary<string,string> d){
  p.mpn=First(p.mpn,d.Val("MPN","Manufacturer Part","Manufacturer Part Number","Manufacturer_Part_Number","Manufacturer Part #","Mfr Part #","Mfr. Part #","Manufacturer_Part","Mfr.Part","Part Number","料号","制造商料号","物料编码","器件型号","型号","PartNumber","ManufacturerPartNumber","Part Number 1","Mfr.Part #"));
  p.value=First(p.value,d.Val("Value","Comment","标称值","元件值","参数","值","名称","阻值","规格","器件值","型号"));
  p.package=First(p.package,d.Val("Footprint","PCB Footprint","Package","封装","封装名","封装名称","PCB Package"));
  p.device=First(p.device,d.Val("Device","LibReference","DesignItemId","Part_Name","LibRef","Library Reference","物料描述","Description"));
  p.dnp|=Regex.IsMatch(d.Val("DNP","Do Not Populate","不贴"),"^(1|True|Y|yes|DNP|不贴)$",RegexOptions.IgnoreCase);
 }
}
