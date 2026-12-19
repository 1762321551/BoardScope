using static BoardScope.Files;
using IStream=System.Runtime.InteropServices.ComTypes.IStream;
namespace BoardScope;
static partial class Altium {
 [ComImport,Guid("0000000b-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Storage{
  void CreateStream([MarshalAs(UnmanagedType.LPWStr)]string n,uint m,uint a,uint b,out IStream r);
  void OpenStream([MarshalAs(UnmanagedType.LPWStr)]string n,IntPtr a,uint m,uint b,out IStream r);
  void CreateStorage([MarshalAs(UnmanagedType.LPWStr)]string n,uint m,uint a,uint b,out Storage r);
  void OpenStorage([MarshalAs(UnmanagedType.LPWStr)]string n,IntPtr x,uint m,IntPtr a,uint b,out Storage r);
 }
 [DllImport("ole32.dll",CharSet=CharSet.Unicode)]
 static extern int StgOpenStorage(string n,IntPtr priority,uint mode,IntPtr exclude,uint reserved,out Storage s);
 internal static byte[] Read(string f,string key){
  if(StgOpenStorage(f,IntPtr.Zero,0x20,IntPtr.Zero,0,out var root)<0)throw new Exception("无法打开复合文档，可能被占用或格式不符。");
  var dirs=new List<Storage>{root};IStream stream=null;
  try{
   var split=key.Split('/');
   for(int i=0;i<split.Length-1;i++){
    dirs[^1].OpenStorage(split[i],IntPtr.Zero,0x10,IntPtr.Zero,0,out var dir);
    dirs.Add(dir);
   }
   dirs[^1].OpenStream(split[^1],IntPtr.Zero,0x10,0,out stream);
   stream.Stat(out var stat,1);
   if(stat.cbSize>100*1024*1024||stat.cbSize<0)throw new Exception("文档数据流长度异常。");
   byte[] bytes=new byte[(int)stat.cbSize];stream.Read(bytes,bytes.Length,IntPtr.Zero);return bytes;
  }finally{if(stream!=null)Marshal.ReleaseComObject(stream);for(int j=dirs.Count-1;j>=0;j--)Marshal.ReleaseComObject(dirs[j]);}
 }
 static IEnumerable<Dictionary<string,string>> Records(byte[] data){
  for(int i=0;i+4<=data.Length;){
   int z=BitConverter.ToInt32(data,i)&0xffffff;i+=4;
   if(i+z>data.Length)throw new Exception("AD 记录长度不符。");
   var d=Map();
   foreach(string piece in Encoding.Latin1.GetString(data,i,z).Trim('\0').Split('|')){
    int split=piece.IndexOf('=');if(split<1)continue;
    string name=piece[..split],value=piece[(split+1)..];
    if(name.StartsWith("%UTF8%"))d[name[6..]]=Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(value));
    else if(!d.ContainsKey(name))d[name]=value.Any(c=>c>127)?Encoding.GetEncoding(936).GetString(Encoding.Latin1.GetBytes(value)):value;
   }
   i+=z;yield return d;
  }
 }
 static int Owner(Dictionary<string,string>d)=>int.TryParse(d.Val("OwnerIndex"),out var n)?n+1:0;
 public static void Sheet(Board b,string path){
  b.Source(path);
  var rr=Records(Read(path,"FileHeader")).ToArray();
  var groups=rr.Select((d,i)=>(d,i)).ToLookup(p=>Owner(p.d));
  int added=0;
  for(int i=0;i<rr.Length;i++){
   var data=rr[i];if(data.Val("Record")!="1")continue;
   var p=Map();var pins=new List<(string no,string net,string label)>();
   foreach(var (d,j) in groups[i]){
    switch(d.Val("Record")){
     case "34":p["Ref"]=d.Val("Text");break;
     case "41":p[d.Val("Name")]=d.Val("Text");break;
     case "2":
      string pin=d.Val("Designator"),name=d.Val("Name");
      var net=groups[j].FirstOrDefault(e=>e.d.Val("Name")=="HiddenNetName").d?.Val("Text")??"";
      if(pin!="")pins.Add((pin,net,name));break;
     case "44":
      foreach(var e in groups[j])if(e.d.Val("Record")=="45"&&e.d.Val("ModelType")=="PCBLIB"&&e.d.Val("IsCurrent")!="F")p.TryAdd("Footprint",e.d.Val("ModelName"));break;
    }
   }
   var id=p.Val("Ref");
   if(!Valid(id))continue;
   var part=b.Get(id,"SchDoc");
   string v=p.Val("Comment","Value");if(v.StartsWith('='))v=p.Val(v[1..]);
   part.value=First(part.value,v);Merge(part,p);Merge(part,data);
   foreach(var (pin,net,label) in pins){
    var term=part.Pin(pin,"",label);
    if(net!=""&&term.net!=""&&net!=term.net)b.Note(id+"."+pin+" 的原理图属性和 PCB 网络不同，保留 PCB 网络。");
    if(term.net=="")term.net=net;
   }
   added++;
  }
  if(added==0)b.Note(Path.GetFileName(path)+" 未找到带位号的器件。");
  b.Note("SchDoc 读取器件属性、引脚名和显式 HiddenNetName，不推断导线连通或跨页网络。请用同版 PCB 或网表确认。");
 }
 static double MM(string x)=>x.EndsWith("mil",StringComparison.OrdinalIgnoreCase)?Num(x[..^3])*.0254:Num(x.Replace("mm",""));
 public static void Pcb(Board b,string path){
  b.Source(path);
  var list=Records(Read(path,"Components6/Data")).ToArray();
  var refs=new Part[list.Length];
  for(int j=0;j<list.Length;j++){
   var d=list[j];string id=d.Val("SOURCEDESIGNATOR","DESIGNATOR","NAME");
   if(!Valid(id))continue;
   var part=b.Get(id,"PcbDoc");refs[j]=part;
   part.x=MM(d.Val("X"));part.y=MM(d.Val("Y"));part.angle=Num(d.Val("ROTATION"));part.layer=d.Val("LAYER")=="BOTTOM"?"B.Cu":"F.Cu";
   part.package=d.Val("PATTERN");part.value=d.Val("SOURCEVALUE","COMMENT");part.device=d.Val("SOURCELIBREFERENCE","SOURCEDESCRIPTION");
  }
  try{
   string[] nets=Records(Read(path,"Nets6/Data")).Select(d=>d.Val("Name")).ToArray();
   byte[] a=Read(path,"Pads6/Data");int k=0;
   byte[] block(){
    if(k+4>a.Length)throw new Exception();
    int size=BitConverter.ToInt32(a,k)&0xffffff;k+=4;if(size>a.Length-k)throw new Exception();
    int u=k;k+=size;return a[u..k];
   }
   while(k<a.Length){
    if(a[k++]!=2)throw new Exception();
    var nm=block();block();block();block();var d=block();block();
    if(nm.Length<1||nm.Length<=nm[0]||d.Length<32)continue;
    string pin=Encoding.Latin1.GetString(nm,1,nm[0]);
    int idx=BitConverter.ToUInt16(d,7),ni=BitConverter.ToUInt16(d,3);
    if(idx>=refs.Length||refs[idx]==null||pin.Length==0)continue;
    double pos(int off)=>BitConverter.ToInt32(d,off)*.00000254;
    var unit=refs[idx];unit.Pin(pin,ni<nets.Length?nets[ni]:"","",pos(13),pos(17),d[0]==32?"B.Cu":d[0]==1?"F.Cu":unit.layer,Math.Min(pos(21),pos(25)));
   }
  }catch{b.Note("该版 PcbDoc 的焊盘记录未完整解析，请用 PCB 导出的网表复核。");}

 }
}
