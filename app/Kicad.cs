using static BoardScope.Files;
using System.Xml;
using System.Xml.Linq;
namespace BoardScope;
class SExpr{
 public string key="";
 public List<string> v=new();public List<SExpr> sub=new();
 public string At(int i)=>v.Count>i?v[i]:"";
 public double D(int i)=>Num(At(i));
 public SExpr One(string k)=>sub.FirstOrDefault(a=>a.key==k);
 public IEnumerable<SExpr> All(string k)=>sub.Where(a=>a.key==k);
 public string Get(string k,int i=0)=>One(k)?.At(i)??"";
 public Dictionary<string,string> Properties(){
  var d=Map();foreach(var p in All("property"))d[p.At(0)]=p.At(1);
  foreach(var p in All("fp_text"))if(p.At(0)=="reference"||p.At(0)=="value")d.TryAdd(p.At(0),p.At(1));return d;
 }
 public static IEnumerable<SExpr> Parse(string s){
  int i=0,count=0;
  void space(){while(i<s.Length){if(char.IsWhiteSpace(s[i]))i++;else if(s[i]==';'){while(i<s.Length&&s[i]!='\n')i++;}else break;}}
  string token(){
   space();if(i>=s.Length)throw new Exception("KiCad 文件不完整。");
   int start=i;
   if(s[i]=='"'){
    i++;var b=new StringBuilder();
    while(i<s.Length&&s[i]!='"'){
     if(s[i]=='\\'&&i+1<s.Length){i++;b.Append(s[i] switch {'n'=>'\n','r'=>'\r','t'=>'\t',_=>s[i]});}
     else b.Append(s[i]);i++;
    }i++;return b.ToString();
   }
   while(i<s.Length&&s[i]!='('&&s[i]!=')'&&!char.IsWhiteSpace(s[i]))i++;
   if(i==start)throw new Exception("KiCad S 表达式结构异常。");return s[start..i];
  }
  SExpr read(int dep){
   if(dep>120||++count>5000000)throw new Exception("KiCad 文件层级或对象数量过大。");
   i++;var n=new SExpr{key=token()};
   for(;;){space();if(i>=s.Length)throw new Exception("KiCad 缺少右括号。");if(s[i]==')'){i++;return n;}if(s[i]=='(')n.sub.Add(read(dep+1));else n.v.Add(token());}
  }
  space();if(i>=s.Length||s[i]!='(')throw new Exception("不是有效的 KiCad 文件。");i++;string root=token();
  while(i<s.Length){space();if(i>=s.Length||s[i]==')')yield break;if(s[i]=='(')yield return read(0);else token();}
 }
}
static class Kicad{
 public static void Pcb(Board b,string path){
  b.Source(path);var nets=Map();var layers=new List<string>();var dnp=new HashSet<string>();
  foreach(var t in SExpr.Parse(Text(path))){
   if(t.key=="layers"){layers.AddRange(t.sub.Select(v=>v.At(0)).Where(z=>z.EndsWith(".Cu")));continue;}
   if(t.key=="net"){nets[t.At(0)]=t.At(1);continue;}
   if(t.key!="footprint"&&t.key!="module")continue;
   var fields=t.Properties();var id=fields.Val("Reference");if(!Valid(id))continue;
   var p=b.Get(id,"KiCad PCB");var pos=t.One("at");
   p.x=pos?.D(0);p.y=-pos?.D(1);p.angle=pos?.D(2)??0;p.layer=t.Get("layer");
   p.package=t.At(0);Merge(p,fields);
   p.dnp|=t.One("attr")?.v.Contains("dnp")==true||t.Get("dnp")=="yes";
   if(p.x==null)continue;
   double c=Math.Cos(p.angle*Math.PI/180),s=Math.Sin(p.angle*Math.PI/180);
   foreach(var pad in t.All("pad")){
    string n=pad.At(0);if(n==""||pad.At(1)=="np_thru_hole")continue;
    var a=pad.One("at");var size=pad.One("size");if(a==null)continue;
    var net=pad.One("net");string network=net==null?"":net.v.Count>1?net.At(1):nets.GetValueOrDefault(net.At(0),net.At(0));
    var layer=pad.Get("layers");if(!layer.EndsWith(".Cu")||layer=="*.Cu")layer=p.layer;
    p.Pin(n,network,pad.Get("pinfunction"),p.x+a.D(0)*c+a.D(1)*s,p.y+a.D(0)*s-a.D(1)*c,layer,size==null?0:Math.Min(size.D(0),size.D(1)));
   }
  }
  b.info=$"{layers.Count} 层 PCB";
 }
 public static void Plot(Board b,string path){
  var exe=Exe("kicad-cli.exe");
  if(exe==""){b.Note("未安装 KiCad CLI，已保留直接解析的器件及网络。可补充铜层和钻孔文件。");return;}
  var tmp=NewDir();string name=Path.Combine(tmp,"board.kicad_pcb");File.Copy(path,name);
  var list=SExpr.Parse(Text(name)).FirstOrDefault(n=>n.key=="layers")?.sub.Select(a=>a.At(0)).Where(k=>Regex.IsMatch(k,@"^(F|B|In\d+)\.Cu$")).ToList()??new();
  if(list.Count==0){b.Note("无法确定铜层顺序，请导入原始 Gerber。");return;}
  try{
   var log=Run(exe,tmp,"pcb","export","gerbers","--no-protel-ext","-l",string.Join(',',list.Append("Edge.Cuts")),"-o",tmp,name);
   if(Regex.IsMatch(log,"out of date|refill|未填充|重新填充|过期|unfilled",RegexOptions.IgnoreCase))b.Note("KiCad 提示覆铜可能需要重铺，请在源工程中确认后重新导入。");
   var gb=Directory.GetFiles(tmp,"*.gbr");
   foreach(string g in gb)Gerber.Read(b,g,false,true);
   if(b.layers.Count(l=>l.role=="copper")!=list.Count)b.Note("铜层数与工程不一致，请用原版光绘核对。");
   Run(exe,tmp,"pcb","export","drill","--excellon-separate-th","--excellon-units","mm","-o",tmp,name);
   foreach(string g in Directory.GetFiles(tmp,"*.drl"))Gerber.Drill(b,g);
   b.Note("光绘由 KiCad CLI 从 PCB 副本生成，使用已保存的填充状态。请确认源板已重铺并保存。");
  }catch(Exception e){b.Note("自动光绘未完成。"+e.Message);}
 }
 public static void Sheet(Board b,string path){
  b.Source(path);
  var xml=Path.Combine(Path.GetDirectoryName(path),Stem(path)+".net.xml");
  string exe=Exe("kicad-cli.exe"),temp=NewDir();
  if(exe!="")try{
   string CopySheet(string src,int depth){
    if(depth>12)throw new Exception("请改用 KiCad XML 网表。");
    var rel=Path.GetRelativePath(Path.GetDirectoryName(path),src);
    if(rel.StartsWith("..")||Path.IsPathRooted(rel)||Ext(rel)!=".kicad_sch")throw new Exception("存在跨目录原理图，请直接导出网表。");
    var dst=Path.Combine(temp,rel);if(File.Exists(dst))return dst;
    Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(src,dst);
    foreach(var a in SExpr.Parse(Text(src)).Where(t=>t.key=="sheet")){
     var key=a.Properties().Val("Sheetfile","Sheet file");if(key!=""&&!key.Contains('$'))CopySheet(Path.GetFullPath(key,Path.GetDirectoryName(src)),depth+1);
    }
    return dst;
   }
   string sch=CopySheet(path,0);
   var output=Path.Combine(temp,"schematic.xml");
   Run(exe,temp,"sch","export","netlist","--format","kicadxml","-o",output,sch);XmlNet(b,output);return;
  }catch(Exception e){b.Note("KiCad 原理图网表导出失败，回退到元件字段。"+e.Message);}
  if(File.Exists(xml)){XmlNet(b,xml);b.Note("已使用同名字的 .net.xml，请核对导出日期。");return;}
  foreach(var t in SExpr.Parse(Text(path)).Where(t=>t.key=="symbol"&&t.Get("in_bom")!="no")){
   var fields=t.Properties();var id=fields.Val("Reference");if(!Valid(id))continue;
   var p=b.Get(id,"KiCad SCH");Merge(p,fields);p.dnp|=t.Get("dnp")=="yes";
  }
  b.Note("仅从当前原理图页读取字段。连接关系请导入 .kicad_pcb 或 XML 网表。");
 }
 public static void XmlNet(Board b,string file){
  b.Source(file);
  using var reader=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=90_000_000});
  var x=XDocument.Load(reader);if(x.Root?.Name.LocalName!="export")throw new Exception("需要 KiCad XML 网表。");
  foreach(var c in x.Descendants("comp")){
   string id=(string)c.Attribute("ref")??"";if(!Valid(id))continue;
   var p=b.Get(id,"XML");var props=Map();
   foreach(var f in c.Descendants("field"))props[(string)f.Attribute("name")??""]=f.Value;
   props["Value"]=(string)c.Element("value")??"";props["Footprint"]=(string)c.Element("footprint")??"";
   p.dnp|=c.Elements("property").Any(f=>(string)f.Attribute("name")=="dnp");
   Merge(p,props);
  }
  int mismatch=0;
  foreach(var n in x.Descendants("net")){
   var net=(string)n.Attribute("name")??"";
   foreach(var a in n.Elements("node")){
    string id=(string)a.Attribute("ref")??"";if(!Valid(id))continue;
    var p=b.Get(id,"XML");var term=p.Pin((string)a.Attribute("pin")??"",net,(string)a.Attribute("pinfunction")??"");
    if(!Floating(net)&&!Floating(term.net)&&term.net!=net)mismatch++;
   }
  }
  if(mismatch>0)b.Note($"XML 网表与已加载数据有 {mismatch} 个引脚网络不同，未覆盖原网络。");
 }
}
