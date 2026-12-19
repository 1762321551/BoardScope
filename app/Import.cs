using static BoardScope.Files;
namespace BoardScope;
static class Import{
 public static bool Art(string p)=>Regex.IsMatch(Ext(p),@"^\.(gbr|gbrx|ger|art|pho|gbx|grb|g[bt][lsop]|gml|gko|gm\d+|g\d+|gp\d+|ly\d+|top|bot|cmp|sol|pl[st]|gb[sl]|copper)$");
 static bool DrillFile(string p)=>Ext(p) is ".drl" or ".xln" or ".exc" or ".tap"||Ext(p)==".txt"&&Regex.IsMatch(Path.GetFileName(p),"(?i)drill|pth|^nc|\\.txt$")&&new FileInfo(p).Length<24*1024*1024&&File.ReadLines(p).Take(6).Any(l=>l.Trim().StartsWith("M48")||l.StartsWith("A!DRILL_HOLE_TYPE!"));
 static bool Related(string p)=>Art(p)||Ext(p) is ".kicad_pcb" or ".kicad_sch" or ".kicad_pro" or ".schdoc" or ".pcbdoc" or ".prjpcb" or ".opj" or ".dsn" or ".brd" or ".net" or ".drl" or ".xln" or ".exc" or ".tap" or ".csv" or ".xlsx" or ".tsv" or ".pos" or ".txt"||p.EndsWith(".net.xml",StringComparison.OrdinalIgnoreCase)||Regex.IsMatch(Path.GetFileName(p),@"(?i)^pst(chip|xnet|xprt)\.dat$");
 static bool Project(string p)=>Ext(p) is ".prjpcb" or ".kicad_pro" or ".opj";
 public static string[] Unpack(string file){
  var path=NewDir();var result=new List<string>();long total=0;
  using var z=ZipFile.OpenRead(file);
  foreach(var item in z.Entries){
   if(item.Name==""||!Related(item.Name))continue;
   var rel=item.FullName.Replace('/','\\');
   if(rel.Contains(':')||rel.Split('\\').Any(v=>v==".."||v.EndsWith(' ')||v.EndsWith('.'))||Path.IsPathRooted(rel))throw new Exception("压缩包中包含无效路径。");
   string dst=Path.GetFullPath(Path.Combine(path,rel));
   if(!dst.StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase))throw new Exception("压缩包中包含不安全的相对路径。");
   total+=item.Length;if(total>350*1024*1024||item.Length>100*1024*1024||result.Count>=500)throw new Exception("压缩包过大或包含过多文件，请仅选择一块板的制造包。");
   Directory.CreateDirectory(Path.GetDirectoryName(dst));item.ExtractToFile(dst,false);result.Add(dst);
  }
  if(result.Count==0)throw new Exception("ZIP 中没有支持的 PCB 数据，请选择光绘、PCB 或网表文件。");
  return result.ToArray();
 }
 public static Board Load(string[] names){
  var b=new Board();
  if(names.Length==0)throw new Exception("未选择文件。");
  var files=new List<string>();string primary=names[0];
  bool bundle=names.Length==1&&(Ext(primary)==".zip"||Directory.Exists(primary));
  foreach(string file in names){
   if(Directory.Exists(file)){
    var opts=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=3,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System};
    files.AddRange(Directory.EnumerateFiles(file,"*",opts).Where(Related).Take(501));
   }else if(Ext(file)==".zip")files.AddRange(Unpack(file));else files.Add(file);
  }
  if(files.Count>500||files.Count==0)throw new Exception("未找到可用文件或文件太多，请直接选中单个项目或压缩包。");
  var projects=files.Where(Project).ToArray();
  if(projects.Length>1)throw new Exception("存在多个工程，请只选择一个主工程文件，避免不同版本混用。");
  string proj=projects.FirstOrDefault();var extra=new List<string>();
  if(proj!=null){
   b.Source(proj);
   string dir=Path.GetDirectoryName(proj);
   if(bundle)files=files.Where(v=>v==proj||Art(v)||DrillFile(v)||Ext(v) is ".csv" or ".pos" or ".xlsx" or ".tsv").ToList();
   if(Ext(proj)==".kicad_pro"){
    foreach(string ext in new[]{".kicad_pcb",".kicad_sch"}){
     string p=Path.ChangeExtension(proj,ext);if(File.Exists(p))extra.Add(p);
    }
   }else if(Ext(proj)==".prjpcb"){
    foreach(Match m in Regex.Matches(Text(proj),@"(?im)^DocumentPath\s*=\s*([^\r\n]+)")){
     string rel=m.Groups[1].Value.Trim().Trim('"');
     if(Ext(rel) is not (".schdoc" or ".pcbdoc"))continue;
     string child=Path.GetFullPath(rel,dir);
     if(!child.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase)||!File.Exists(child)){b.Note("缺页或引用位于工程目录之外，请单独选择 "+Path.GetFileName(child));continue;}
     extra.Add(child);
    }
   }else{
    string dsn=Path.ChangeExtension(proj,".dsn");if(File.Exists(dsn))extra.Add(dsn);
    var m=Regex.Match(Text(proj),"(?i)\"Allegro Netlist Directory\"\\s+\"([^\"]+)\"");
    if(m.Success){
     var child=Path.GetFullPath(Path.Combine(m.Groups[1].Value,"pstxnet.dat"),dir);
     if(child.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase)&&File.Exists(child))extra.Add(child);
    }
   }
  }
  files.AddRange(extra);files=files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  var orcad=files.FirstOrDefault(f=>Ext(f) is ".opj" or ".dsn" or ".brd");
  if(orcad!=null&&!files.Any(f=>Ext(f)==".dat")&&Ext(orcad)!=".brd"){
   var dir=Path.GetDirectoryName(orcad);
   foreach(var sub in new[]{"PCB/netlist","netlist","allegro","PCB",""}){
    var file=Path.Combine(dir,sub,"pstxnet.dat");if(File.Exists(file)){files.Add(file);break;}
   }
  }
  var pcb=files.Where(v=>Ext(v) is ".pcbdoc" or ".kicad_pcb" or ".brd").ToArray();
  string supplement=null;
  if(!bundle&&pcb.Length==2&&pcb.Any(v=>Ext(v)==".brd")&&pcb.Any(v=>Ext(v)==".pcbdoc")){
   supplement=pcb.First(v=>Ext(v)==".brd");pcb=pcb.Where(v=>v!=supplement).ToArray();
  }
  if(pcb.Length>1)throw new Exception("发现多块 PCB，请只导入一块板，避免重复连接。");
  if(files.Count(f=>Path.GetFileName(f).Equals("pstxnet.dat",StringComparison.OrdinalIgnoreCase))>1)throw new Exception("发现多份 PST 网表，请只选择一组。");
  b.title=Stem(proj??primary);b.type="制造文件";
  bool ger=files.Any(Art);
  if(pcb.Length==1){
   string path=pcb[0];
   switch(Ext(path)){
    case ".kicad_pcb":b.type="KiCad";Kicad.Pcb(b,path);break;
    case ".pcbdoc":
     b.type="Altium Designer";Altium.Pcb(b,path);
     if(!ger&&!files.Any(DrillFile))Altium.Copper(b,path);
     else b.Note("使用 AD 原始焊盘坐标和附加的制造文件。请核对同版铜层、钻孔、原点和镜像。");
     break;
    case ".brd":b.type="Cadence Allegro";Cadence.BoardFile(b,path,ger,files.Any(DrillFile));break;
   }
  }
  var sheets=files.Where(f=>Ext(f)==".schdoc").ToArray();
  if(sheets.Length>0){
   b.type="Altium Designer";
   foreach(string sheet in sheets)try{Altium.Sheet(b,sheet);}catch(Exception e){b.Note(Path.GetFileName(sheet)+" "+e.Message);}
  }
  if(supplement!=null){Cadence.AddBoardValues(b,supplement);b.type="Altium + BRD 标称值";}
  var ks=files.Where(f=>Ext(f)==".kicad_sch").ToArray();
  if(ks.Length>0&&pcb.Length==0){
   if(ks.Length>1)throw new Exception("请选择主 .kicad_pro 或单个根原理图。");
   b.type="KiCad";Kicad.Sheet(b,ks[0]);
  }
  var pst=files.FirstOrDefault(f=>Regex.IsMatch(Path.GetFileName(f),@"(?i)^pst(chip|xnet|xprt)\.dat$"));
  if(pst!=null){
   b.type=pcb.Length==0?"OrCAD Capture":"OrCAD + Allegro";
   var dir=Path.GetDirectoryName(pst);Cadence.Pst(b,dir);
   if(orcad!=null){
    var dsn=files.FirstOrDefault(f=>Ext(f)==".dsn");var net=Path.Combine(dir,"pstxnet.dat");
    if(dsn!=null&&File.Exists(net)&&File.GetLastWriteTimeUtc(net)<File.GetLastWriteTimeUtc(dsn))b.Note("网表早于 DSN，建议在 Capture 中重新导出。");
   }
  }
  var capture=files.Where(f=>Ext(f)==".dsn").ToArray();
  if(capture.Length==1){
   if(pcb.Length==0)b.type="OrCAD Capture";
   try{Capture.Load(b,capture[0],b.items.Count>0);}catch(Exception ex){b.Note("DSN 读取未完成。"+ex.Message);}
  }
  if(orcad!=null&&pcb.Length==0&&pst==null&&b.items.Count==0)b.Note("请选择本工程 Capture 导出的 pstxnet.dat、pstxprt.dat 和 pstchip.dat，或直接打开 .brd。");
  foreach(var file in files.Where(f=>Ext(f)==".xml"||Ext(f)==".net")){
   try{
    if(Ext(file)==".xml")Kicad.XmlNet(b,file);else Cadence.ProtelNet(b,file);
    if(b.type=="制造文件")b.type="网表";
   }catch(Exception e){b.Note(Path.GetFileName(file)+" 读取失败。"+e.Message);}
  }
  foreach(string file in files.Where(Art)){
   try{Gerber.Read(b,file);}catch(Exception e){b.Note(Path.GetFileName(file)+" 图层未读全。"+e.Message);}
  }
  if(!ger&&pcb.Length==1&&Ext(pcb[0])==".kicad_pcb")Kicad.Plot(b,pcb[0]);
  foreach(string file in files.Where(DrillFile))try{Gerber.Drill(b,file);}catch(Exception e){b.Note("钻孔文件读取失败。"+e.Message);}
  foreach(var file in files.Where(f=>Ext(f) is ".csv" or ".xlsx" or ".tsv" or ".pos")){
   if(bundle&&!Regex.IsMatch(Stem(file),"(?i)bom|pick|place|pos|坐标|物料|位号|元件"))continue;
   try{Materials.Read(b,file);}catch(Exception e){b.Note("表格未读全。"+e.Message);}
  }
  if(b.type=="制造文件")b.type=ger?"Gerber":"BOM";
  if(b.layers.Where(f=>f.role=="copper"&&f.side is "top" or "bottom").GroupBy(l=>l.side).Any(g=>g.Count()>1))b.Note("有重名或多个顶/底层，可能混入多版光绘。跨层计算前请只选同一制造包。");
  Cadence.CompareDrill(b);
  b.Finish();return b;
 }
}
