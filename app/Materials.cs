using static BoardScope.Files;
using System.Xml;
using System.Xml.Linq;
namespace BoardScope;
static class Materials{
 static string[] refs=["Designator","Designators","References","Reference","Ref","Reference Designator","RefDes","Ref Des","Pos","Part Reference","位号","元件位号","器件位号","标号","元件编号","编号","RefDes List","Reference Designators"];
 static bool Header(string[] names)=>names.Any(s=>refs.Contains(s.Trim(),StringComparer.OrdinalIgnoreCase));
 static IEnumerable<string[]> Csv(string file){
  string data=Text(file);
  var lines=data.Split('\n').Take(28).ToArray();
  var header=lines.FirstOrDefault(s=>s.Split([',',';','\t']).Any(t=>refs.Contains(t.Trim().Trim('"'),StringComparer.OrdinalIgnoreCase)))??lines.MaxBy(s=>s.Length);
  char sep=new[]{',','\t',';'}.MaxBy(q=>header.Count(a=>a==q));
  using var csv=new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(data));
  csv.SetDelimiters(sep.ToString());csv.HasFieldsEnclosedInQuotes=true;csv.TrimWhiteSpace=true;
  while(!csv.EndOfData){var row=csv.ReadFields();if(row!=null)yield return row;}
 }
 static IEnumerable<string[]> Excel(Board b,string file){
  if(new FileInfo(file).Length>60_000_000)throw new Exception("Excel 物料表过大。");
  using var book=ZipFile.OpenRead(file);
  long total=0;
  XDocument Xml(ZipArchiveEntry z){
   if(z.Length>28_000_000||(total+=z.Length)>80_000_000)throw new Exception("工作表数据过大，请导出为 CSV。");
   using var s=z.Open();using var xml=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=28_000_000});
   return XDocument.Load(xml);
  }
  string Str(XElement e)=>string.Concat(e.Descendants().Where(v=>v.Name.LocalName=="t").Select(v=>v.Value));
  var shared=book.GetEntry("xl/sharedStrings.xml");
  var strings=shared==null?Array.Empty<string>():Xml(shared).Root.Elements().Where(v=>v.Name.LocalName=="si").Select(Str).ToArray();
  var paths=new List<string>();
  var wb=book.GetEntry("xl/workbook.xml");var rel=book.GetEntry("xl/_rels/workbook.xml.rels");
  if(wb!=null&&rel!=null){
   var names=Xml(rel).Root.Elements().Where(v=>v.Attribute("TargetMode")?.Value!="External").ToDictionary(v=>v.Attribute("Id")?.Value??"",v=>v.Attribute("Target")?.Value??"");
   foreach(var s in Xml(wb).Descendants().Where(e=>e.Name.LocalName=="sheet"&&(e.Attribute("state")?.Value??"visible")=="visible")){
    string id=s.Attributes().FirstOrDefault(a=>a.Name.LocalName=="id")?.Value??"";
    string path=names.GetValueOrDefault(id,"").TrimStart('/');
    if(!path.StartsWith("xl/"))path="xl/"+path;
    if(path.StartsWith("xl/worksheets/")&&!path.Contains(".."))paths.Add(path);
   }
  }
  if(wb==null||rel==null)paths.AddRange(book.Entries.Where(z=>Regex.IsMatch(z.FullName,@"^xl/worksheets/sheet\d+\.xml$")).Select(z=>z.FullName).OrderBy(Board.Natural));
  foreach(var path in paths.Take(16)){
   var z=book.GetEntry(path);if(z==null)continue;
   var data=Xml(z);var ns=data.Root.Name.Namespace;bool found=false;int count=0;
   foreach(var row in data.Descendants(ns+"row")){
    if(++count>100000)throw new Exception("物料表行数过多。");
    if(!found&&count>40)break;
    var fields=new List<string>();
    foreach(var cell in row.Elements(ns+"c")){
     string a=cell.Attribute("r")?.Value??"";int col=0;
     foreach(char c in a){if(c is <'A' or >'Z'||col>512)break;col=col*26+c-'A'+1;}
     if(col<1)col=fields.Count+1;
     if(col>512)continue;
     while(fields.Count<col)fields.Add("");
     if(cell.Element(ns+"f")!=null){b.Note("Excel 公式单元格已跳过。请粘贴为值后再导入。");continue;}
     string kind=cell.Attribute("t")?.Value??"",v=cell.Element(ns+"v")?.Value??"";
     fields[col-1]=kind switch{
      "inlineStr"=>Str(cell),
      "s"=>int.TryParse(v,out int i)&&i>=0&&i<strings.Length?strings[i]:"",
      "e"=>"",_=>v
     };
    }
    var values=fields.ToArray();
    if(!found){
     if(!Header(values))continue;
     found=true;b.Note("Excel 只读首个含位号列的可见工作表 "+path+"，请核对版本及装配。");
    }
    yield return values;
   }
   if(found)yield break;
  }
 }
 public static void Read(Board b,string file){
  b.Source(file);bool excel=Ext(file)==".xlsx";string[] keys=null;int n=0,got=0;
  foreach(var row in excel?Excel(b,file):Csv(file)){
   if(keys==null){if(Header(row))keys=row;else if(++n>40)break;continue;}
   var d=Map();for(int i=0;i<Math.Min(keys.Length,row.Length);i++)d[keys[i].Trim()]=row[i];
   foreach(string k in Regex.Split(d.Val(refs),@"[,;，；、\s]+")){
    if(!Valid(k)||!Regex.IsMatch(k,@"^[a-zA-Z][\w.#+-]*\d[\w.#+-]*$"))continue;
    if(Regex.IsMatch(k,@"\d-[a-zA-Z]*\d")){b.Note("BOM 中存在范围位号（如 R1-R10），请展开为逐个位号后重导。");continue;}
    if(++got>100000)throw new Exception("物料表超过十万位号，请按工程拆分。");
    var p=b.Get(k,excel?"Excel BOM":"CSV");var external=new Part();Merge(external,d);
    if(p.mpn.Length>0&&external.mpn.Length>0&&!string.Equals(p.mpn,external.mpn,StringComparison.OrdinalIgnoreCase))b.Note(k+" 料号冲突，保留 "+p.mpn+"，BOM 为 "+external.mpn+"。");
    if(p.value.Length>0&&external.value.Length>0&&p.value!=external.value)b.Note(k+" 标称值不一致，保留 "+p.value+"，BOM 为 "+external.value+"。");
    Merge(p,d);
    if(!p.x.HasValue){
     string xs=d.Val("Mid X","Mid X(mm)","Center X","PosX","X(mm)","X","X (mm)","Mid X (mm)","中心X","X坐标"),ys=d.Val("Mid Y","Mid Y(mm)","Center Y","PosY","Y(mm)","Y","Y (mm)","Mid Y (mm)","中心Y","Y坐标");
     if(xs!=""&&ys!=""){
      double u=xs.Contains("mil",StringComparison.OrdinalIgnoreCase)?.0254:1;
      if(double.TryParse(Regex.Replace(xs,"(?i)mm|mil",""),out double x)&&double.TryParse(Regex.Replace(ys,"(?i)mm|mil",""),out double y)&&Math.Abs(x*u)<20000&&Math.Abs(y*u)<20000){
       p.x=x*u;p.y=y*u;p.layer=Regex.IsMatch(d.Val("Layer","Side","层","板面"),@"(?i)^B|Bottom|底")?"B.Cu":"F.Cu";p.angle=Num(d.Val("Rotation","Rot","角度"));
       b.Note("坐标表按毫米、Y 向上处理，带 mil 后缀则换算。请核对贴片坐标和 Gerber 原点。");
      }
     }
    }
   }
  }
  if(got==0)b.Note(Path.GetFileName(file)+" 没有识别到位号列，请使用 Designator、RefDes 或「位号」。");
 }
}
