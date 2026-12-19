using static BoardScope.Files;
namespace BoardScope;
// Limited support for Capture OLE pages with .Normal part instances.
// Treat library string-table indices as valid only after full length checks.
// No pin connectivity is inferred from page drawings.
static class Capture {
 static int Word(byte[] data,int offset)=>BitConverter.ToUInt16(data,offset);
 static string Next(byte[] data,ref int at){
  int n=Word(data,at);at+=2;
  if(n>8192||at+n>=data.Length||data[at+n]!=0)throw new InvalidDataException("DSN 字符串表不完整。");
  var text=Encoding.GetEncoding(936).GetString(data,at,n);at+=n+1;
  return text;
 }
 static List<string> Table(byte[] data){
  int start=50+60*Word(data,48);
  foreach(int delta in new[]{178,289}){
   int at=start+delta;if(at+7>data.Length)continue;
   int size=BitConverter.ToInt32(data,at);at+=4;
   if(size<2||size>65535||Word(data,at)!=0)continue;
   try{
    var words=new List<string>(size);
    for(int k=0;k<size;k++)words.Add(Next(data,ref at));
    if(words[0]=="")return words;
   }catch(InvalidDataException){}catch(ArgumentException){}
  }
  return [];
 }
 static string Name(byte[] data,ref int at){
  string name=Next(data,ref at);
  if(name.Length==0||name.Contains('/')||name.Contains('\\')||name.Any(char.IsControl))throw new Exception("DSN 视图名不受支持。");
  return name;
 }
 public static void Load(Board board,string file,bool paired){
  var lib=Altium.Read(file,"Library");
  if(!Encoding.ASCII.GetString(lib,0,Math.Min(31,lib.Length)).StartsWith("OrCAD Windows Design"))throw new Exception("该 DSN 版本暂不支持。");
  board.Source(file);var table=Table(lib);
  var views=Altium.Read(file,"Views Directory");int v=6,count=Word(views,4),pages=0,bad=0,unmatched=0,different=0,unknown=0,duplicates=0;
  var mapped=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  if(count is <1 or >128)throw new Exception("无法确定 DSN 视图。");
  for(int j=0;j<count;j++){
   string name=Name(views,ref v);v+=22;
   string dir="Views/"+name+"/";
   var index=Altium.Read(file,dir+"Schematic");int i=20;
   if(Name(index,ref i)!=name)throw new Exception("DSN 视图索引异常。");
   i+=4;int pageCount=Word(index,i);i+=2;
   if(pageCount+pages>500)throw new Exception("DSN 页数超限。");
   for(int n=0;n<pageCount;n++){
    var title=Name(index,ref i);
    byte[] data;
    try{data=Altium.Read(file,dir+"Pages/"+title);}catch{bad++;continue;}
    pages++;
    string text=Encoding.Latin1.GetString(data);
    foreach(Match m in Regex.Matches(text,@"[\x20-\x7e]{1,200}\.Normal\x00",RegexOptions.IgnoreCase)){
     if(m.Index<2||Word(data,m.Index-2)!=m.Length-1)continue;
     int u=m.Index+m.Length;
     var sub=text.Substring(u,Math.Min(text.Length-u,2400));
     var idMatch=Regex.Match(sub,@"\x18(.)\x00([A-Za-z][a-zA-Z0-9_.-]{0,30}\d[a-zA-Z]?)\x00",RegexOptions.Singleline);
     if(!idMatch.Success||idMatch.Groups[1].Value[0]!=idMatch.Groups[2].Length||u+idMatch.Index+idMatch.Length+2>data.Length)continue;
     string id=idMatch.Groups[2].Value;
     int idVal=Word(data,u+idMatch.Index+idMatch.Length);string value=idVal<table.Count?table[idVal]:"";
     if(value.Length>320||value.Any(char.IsControl)||value.Contains(@":\"))value="";
     if(!mapped.Add(id))duplicates++;
     if(paired&&!board.byId.ContainsKey(id)){unmatched++;continue;}
     var p=board.Get(id,"DSN");
     if(value=="")unknown++;
     if(p.value!=""&&value!=""&&value!=p.value)different++;
     p.schematicValue=First(p.schematicValue,value);
     p.value=First(p.value,value);
     p.device=First(p.device,m.Value[..^8]);
     p.sheet=First(p.sheet,title);
    }
   }
  }
  board.Note($"DSN 从 {pages} 张原理图提取到 {mapped.Count} 个候选位号，仅识别常见 Normal 符号实例。分部件和层次复用需核实。");
  if(!paired)board.Note("独立 DSN 仅用于位号和属性浏览。导入配套 PST 或 BRD 获取引脚网络。");
  if(duplicates>0||bad>0||unknown>0||unmatched>0||different>0)board.Note($"DSN 中有 {duplicates} 个重复位号实例、{bad} 个未读页、{unknown} 个缺值、{unmatched} 个未匹配位号、{different} 个标称值差异。已有 PCB 或网表优先。");
 }
}
