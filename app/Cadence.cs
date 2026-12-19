using static BoardScope.Files;
namespace BoardScope;
static partial class Cadence{
 public static void Pst(Board b,string dir){
  string Find(string n)=>Path.Combine(dir,n+".dat");
  var packages=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
  if(File.Exists(Find("pstchip"))){
   b.Source(Find("pstchip"));
   foreach(Match m in Regex.Matches(Text(Find("pstchip")),@"(?is)\bprimitive\s+'([^']+)';(.*?)end_primitive\s*;")){
    var d=Map();
    foreach(Match v in Regex.Matches(m.Groups[2].Value,@"(?im)^\s*([A-Za-z0-9_]+)\s*=\s*'([^']*)'"))d[v.Groups[1].Value]=v.Groups[2].Value;
    packages[m.Groups[1].Value]=d;
   }
  }
  if(File.Exists(Find("pstxprt"))){
   b.Source(Find("pstxprt"));
   foreach(Match m in Regex.Matches(Text(Find("pstxprt")),@"(?im)^\s*PART_NAME\s+(\S+)\s+'([^']+)'")){
    var id=m.Groups[1].Value.Trim('\'');var key=m.Groups[2].Value;
    var p=b.Get(id,"PST");if(packages.TryGetValue(key,out var d)){Merge(p,d);p.package=First(p.package,d.Val("JEDEC_TYPE"));}p.device=First(p.device,key);
   }
  }
  string path=Find("pstxnet");
  if(!File.Exists(path)){b.Note("未找到 pstxnet.dat，缺少连接关系。");return;}
  b.Source(path);
  var lines=Text(path).Split('\n');string net="";int mismatch=0;
  for(int i=0;i<lines.Length;i++){
   var t=lines[i].Trim();
   if(Regex.IsMatch(t,@"^NET_NAME\b",RegexOptions.IgnoreCase)){
    string s=t.Length>8?t[8..]:i+1<lines.Length?lines[++i]:"";net=Regex.Match(s,@"'([^']*)'").Groups[1].Value;
   }
   if(!t.StartsWith("NODE_NAME",StringComparison.OrdinalIgnoreCase))continue;
   var w=Regex.Split(t,@"\s+");if(w.Length<3)continue;
   string id=w[1].Trim('\''),pin=w[2].Trim('\'',':',';'),fn="";
   if(i+2<lines.Length)fn=Regex.Match(lines[i+2],@"^\s*'([^']*)'\s*:").Groups[1].Value;
   var p=b.Get(id,"PST");var refpin=p.pins.FirstOrDefault(a=>a.no==pin);
   if(refpin!=null&&refpin.net!=net&&!Floating(net)&&!Floating(refpin.net))mismatch++;
   if(refpin!=null&&p.source.Contains("BRD")){refpin.name=First(refpin.name,fn);continue;}
   p.Pin(pin,net,fn);
  }
  if(mismatch>0)b.Note($"BRD 与 PST 有 {mismatch} 个引脚网络名不一致，已优先保留 BRD。请核对版本。");
  b.Note("OrCAD 引脚网络来自 PST 或同版 BRD，请核对网表导出日期及版本。");
 }
 public static void BoardFile(Board b,string file,bool explicitCopper=false,bool explicitDrill=false,bool valuesOnly=false){
  var extract=Exe("extracta.exe");
  if(extract=="")throw new Exception("未找到 Cadence Extracta。直接读取 Allegro BRD 需要本机安装 Cadence PCB Editor 工具。也可以打开同版 Gerber、钻孔和坐标表，或用 Capture 的 PST 网表查看器件。");
  string tmp=NewDir();File.Copy(file,Path.Combine(tmp,"in.brd"));
  b.Source(file);double scale=1;int count=0;
  string selected="in.brd";
  string[][] View(string name,string view){
   File.WriteAllText(Path.Combine(tmp,name+".view"),view.Replace(" ","\r\n")+"\r\nEND\r\n",Encoding.ASCII);
   try{Run(extract,tmp,selected,name+".view",name+".txt");}
   catch(Exception first)when(name=="c"){
    string dir=Path.GetDirectoryName(extract),stat=Path.Combine(dir,"dbstat.exe"),upgrade=Path.Combine(dir,"allegro_uprev.exe");
    if(!File.Exists(stat)||!File.Exists(upgrade))throw;
    string version=Run(stat,tmp,"in.brd");
    var old=Regex.Match(version,@"(?i)\.brd:\s*(1[4567]\.\d+)\b");
    if(!old.Success)throw;
    selected="converted.brd";
    try{
     try{Run(upgrade,tmp,"in.brd",selected);}
     catch(Exception e)when(e.Message.Contains("converted.brd success.",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(tmp,selected))){
      // Cadence may report a warning as a non-zero exit even after a successful copy.
      b.Note("旧板转换工具有警告。已检查新文件存在，将再次使用 Extracta 逐项读取副本。");
     }
     if(!File.Exists(Path.Combine(tmp,selected)))throw new Exception("没有生成转换副本。");
     Run(extract,tmp,selected,name+".view",name+".txt");
     b.Note("旧版 Allegro "+old.Groups[1].Value+" 已通过本机 allegro_uprev 转换临时副本，未保存到原工程。请核对转换后的名称、网络和坐标，不使用转换结果判断 DRC。");
    }catch(Exception err){throw new Exception(first.Message+" 旧版 BRD 转换失败。"+err.Message);}
   }
   var data=Text(Path.Combine(tmp,name+".txt")).Split('\n');
   var row=data.FirstOrDefault(q=>q.StartsWith("J!"))?.Split('!');string unit=row?.Length>8?row[8].ToLowerInvariant():"";
   if(name=="c"&&row?.Length>=12)int.TryParse(row[11],out count);
   scale=unit switch{"mils" or "mil"=>.0254,"inches" or "inch"=>25.4,"microns"=>.001,"millimeters" or "mm"=>1,_=>throw new Exception("未能确认 Allegro 板的坐标单位。")};
   return data.Where(q=>q.StartsWith("S!")).Select(t=>t.Split('!')).ToArray();
  }
  foreach(string[] r in View("c","COMPONENT REFDES COMP_DEVICE_TYPE COMP_VALUE COMP_PACKAGE SYM_NAME SYM_X SYM_Y SYM_ROTATE SYM_MIRROR")){
   if(r.Length<10||!Valid(r[1]))continue;
   var p=b.Get(r[1],"BRD");p.device=r[2];p.value=r[3];p.package=First(r[5],r[4]);
   if(double.TryParse(r[6],out var x)&&double.TryParse(r[7],out var y)){p.x=x*scale;p.y=y*scale;}
   p.angle=Num(r[8]);p.layer=r[9]=="YES"?"B.Cu":"F.Cu";
  }
  foreach(string[] r in View("p","COMPONENT_PIN REFDES PIN_NUMBER PIN_X PIN_Y NET_NAME PAD_STACK_NAME")){
   if(r.Length<7||!Valid(r[1])||r[2]=="")continue;
   var p=b.Get(r[1],"BRD");
   if(double.TryParse(r[3],out var x)&&double.TryParse(r[4],out var y))p.Pin(r[2],r[5],"",x*scale,y*scale,p.layer);
   else p.Pin(r[2],r[5]);
  }
  b.Note("BRD 由本机 Cadence 从临时副本中读取。请确认源工程已重新铺铜并保存。");
  if(!valuesOnly){
   LoadDrawing(b,tmp,selected,Path.GetDirectoryName(extract),View,()=>scale,explicitCopper,explicitDrill,count);
   if(!explicitCopper)b.SetFrame();
  }
 }
 public static void AddBoardValues(Board board,string path){
  var other=new Board();BoardFile(other,path,valuesOnly:true);
  if(board.items.Count==0||other.items.Count!=board.items.Count||board.items.Any(p=>!other.byId.ContainsKey(p.id)))throw new Exception("PcbDoc 和 BRD 的位号集合不同，无法补齐型号。请仅选择一块板。");
  int confirmed=0,blank=0,added=0;
  foreach(var item in board.items){
   var peer=other.byId[item.id];
   if(!peer.pins.Select(t=>t.no).Order().SequenceEqual(item.pins.Select(t=>t.no).Order()))throw new Exception(item.id+" 的引脚编号不一致，请检查是否为同版设计。");
   foreach(var t in item.pins){
    if(Floating(t.net)||peer.pins.All(p=>p.no!=t.no||Floating(p.net))){blank++;continue;}
    if(!peer.pins.Any(p=>p.no==t.no&&p.net==t.net))throw new Exception(item.id+"."+t.no+" 的非空网络不一致，拒绝合并不同板。");
    confirmed++;
   }
  }
  if(confirmed==0||confirmed<blank)throw new Exception("两份文件间缺少足够的可比对网络，请用同版 BOM 补充型号。");
  foreach(var item in board.items){
   var peer=other.byId[item.id];
   if(item.value==""&&peer.value!=""){item.value=peer.value;board.Get(item.id,"BRD 标称值");added++;}
   else if(item.value!=""&&peer.value!=""&&item.value!=peer.value)board.Note(item.id+" 标称值冲突，保留原值 "+item.value+"，BRD 为 "+peer.value+"。");
  }
  board.Source(path);board.Note($"辅助 BRD 与 AD 的 {other.items.Count} 个位号、引脚编号一致，{confirmed} 个非空网络脚匹配，{blank} 个脚缺一侧或双方网络。仅从 BRD 补齐 {added} 个空白标称值，坐标和网络仍用 AD。请核实设计版本。");
  foreach(var n in other.notes.Where(t=>t.StartsWith("旧版")||t.StartsWith("旧板")))board.Note(n);
 }
 public static void ProtelNet(Board b,string file){
  b.Source(file);var lines=Text(file).Replace("\r","").Split('\n').Select(x=>x.Trim()).ToArray();
  if(lines.FirstOrDefault(x=>x!="")?.StartsWith("(export")==true){
   foreach(var a in SExpr.Parse(Text(file))){
    if(a.key=="components")foreach(var c in a.All("comp")){
     var id=c.Get("ref");if(!Valid(id))continue;var p=b.Get(id,"KiCad NET");
     p.value=First(p.value,c.Get("value"));p.package=First(p.package,c.Get("footprint"));var f=Map();
     foreach(var field in c.One("fields")?.All("field")??[])f[field.Get("name")]=field.At(0);
     Merge(p,f);
    }
    if(a.key=="nets")foreach(var n in a.All("net"))foreach(var j in n.All("node")){
     string id=j.Get("ref");if(Valid(id))b.Get(id,"KiCad NET").Pin(j.Get("pin"),n.Get("name"),j.Get("pinfunction"));
    }
   }
   return;
  }
  for(int i=0;i<lines.Length;i++){
   if(lines[i]=="["&&i+3<lines.Length&&Valid(lines[i+1])){
    var p=b.Get(lines[i+1],"Protel NET");p.package=First(p.package,lines[i+2]);p.value=First(p.value,lines[i+3]);i+=3;
   }else if(lines[i]=="("&&i+1<lines.Length){
    string net=lines[++i];
    while(++i<lines.Length&&lines[i]!=")"){
     int idx=lines[i].LastIndexOf('-');if(idx<1)continue;
     b.Get(lines[i][..idx],"Protel NET").Pin(lines[i][(idx+1)..],net);
    }
   }
  }
 }
}
