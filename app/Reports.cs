using static BoardScope.Files;
using static System.Net.WebUtility;
namespace BoardScope;
public class WindowSpec {
 public double? min,max;
 public string source="",condition="",quote="",target="";
 public bool confirmed;
}
public class UiState {
 public Scenario config=new();
 public string[] layers=[];
 public WindowSpec range=new();
 public string comparison="";
}
static class Reports {
 record Snapshot(int version,Board board,UiState state);
 public static (Board board,JsonElement state) Open(string path){
  using var zip=new GZipStream(File.OpenRead(path),CompressionMode.Decompress);
  using var bytes=new MemoryStream();byte[] buf=new byte[65536];int count;
  while((count=zip.Read(buf))>0){if(bytes.Length+count>120_000_000)throw new Exception("快照超过 120 MB。");bytes.Write(buf,0,count);}
  var obj=JsonSerializer.Deserialize<Snapshot>(bytes.GetBuffer().AsSpan(0,(int)bytes.Length),Json);
  void Check(bool value){if(!value)throw new Exception("快照格式或几何数据无效，请重新导入工程。");}
  var b=obj.board;var s=obj.state;
  Check(obj.version==1&&s.config!=null&&s.range!=null&&s.layers.Length<=128&&b.items.Count<=100000&&b.layers.Count<=128&&b.holes.Count<=500000);
  Check(s.layers.All(n=>b.layers.Any(l=>l.name==n&&l.role is "copper" or "unknown"))&&s.layers.Distinct().Count()==s.layers.Length);
  Check(s.config.mode is "current" or "power" or "resistor" or "device");
  if(s.config.mode=="device")Devices.Validate(s.config);
  foreach(var point in new[]{s.config.a,s.config.b,s.config.c,s.config.d})if(point!=null)Check(point.label!=null&&point.layer!=null&&point.net!=null&&point.radius>0&&point.radius<=10&&Math.Abs(point.x)+Math.Abs(point.y)<50000);
  Check(!s.range.confirmed||s.range.min<s.range.max);
  Check(s.config.branches!=null&&s.config.branches.Length<=23);
  foreach(var branch in s.config.branches){
   Check(branch.plus!=null&&(!s.config.loop||branch.minus!=null)&&branch.amps>0&&branch.min.HasValue==branch.max.HasValue);
   foreach(var p in new[]{branch.plus,branch.minus})if(p!=null)Check(p.radius>0&&p.radius<=10&&Math.Abs(p.x)+Math.Abs(p.y)<50000);
  }
  Check(b.box.Length==4&&b.box.All(v=>Math.Abs(v)<21000)&&b.box[0]<b.box[2]&&b.box[1]<b.box[3]);
  foreach(var h in b.holes)Check(h.d>0&&h.d<=200&&Math.Abs(h.x)+Math.Abs(h.y)<50000);
  foreach(var l in b.layers){
   Check(l.name.Length>0&&l.shapes.Count<=400001);
   foreach(var f in l.shapes){
    var d=f.data;Check(d.All(x=>Math.Abs(x)<=20000)&&(f.kind switch{"l"=>d.Length==5&&d[4]>=0,"c"=>d.Length==3&&d[2]>=0,"r" or "o"=>d.Length==4&&d[2]>=0&&d[3]>=0,"p"=>d.Length>=6&&d.Length%2==0,_=>false}));
   }
  }
  foreach(var p in b.items){Check(p.id.Length>0&&p.pins.Count<100000);foreach(var t in p.pins)Check(t.x.HasValue==t.y.HasValue&&t.no!=null&&t.net!=null);}
  if(b.layers.Count==0){
   b.EnsurePlacement();
   if(b.preview)b.notes.Insert(0,"旧快照仅含器件坐标。已显示位号和引脚位置，重新打开原始 BRD 可读取铜层。");
  }
  if(b.frame==null&&b.info?.StartsWith("BRD · ")==true)b.SetFrame();
  b.Note("本地快照。请在原始文件更新后重新导入，手册需单独加载。");
  return (b,JsonSerializer.SerializeToElement(s,Json));
 }
 static string Csv(params object[] values)=>string.Join(",",values.Select(v=>{
  string s=v?.ToString()??"";
  if(v is string&&Regex.IsMatch(s,@"^\s*[=@+\-]"))s="'"+s;
  return "\""+s.Replace("\"","\"\"")+"\"";
 }));
 public static void Save(string path,string kind,Board b,RunResult r,JsonElement state){
  var s=state.Deserialize<UiState>(Json);
  if(r==null&&(kind=="grid"||kind=="report"))throw new Exception("当前工况还没有结果。");
  var temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),Guid.NewGuid()+".tmp");
  try{
   using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){
    if(kind=="session"){
     using var zip=new GZipStream(f,CompressionLevel.Fastest);
     var bytes=JsonSerializer.SerializeToUtf8Bytes(new Snapshot(1,b,s),Json);
     if(bytes.Length>120_000_000)throw new Exception("快照数据超过 120 MB，请拆分图层。");zip.Write(bytes);
    }else if(kind=="grid"){
     using var zip=new ZipArchive(f,ZipArchiveMode.Create);
     void Grid(Result part,string name){
      if(part==null)return;
      using var w=new StreamWriter(zip.CreateEntry(name+".csv",CompressionLevel.Fastest).Open(),new UTF8Encoding(true));
      w.WriteLine("铜层,X_mm,Y_mm,局部压降或公共地抬升_mV,面损耗密度_mW每平方毫米,面内电流密度_A每平方毫米");
      int size=part.w*part.h;
      for(int layer=0;layer<part.layerNames.Length;layer++){
       string n=Csv(part.layerNames[layer]);
       for(int j=0;j<size;j++){
        int k=layer*size+j;if(part.volts[k]<0)continue;
        double x=part.box[0]+(j%part.w+.5)*part.pitch,y=part.box[3]-(j/part.w+.5)*part.pitch;
        w.WriteLine($"{n},{x:F6},{y:F6},{Math.Max(0,(part.mapR-part.volts[k])*r.amps*1000):G9},{part.loss[k]*r.amps*r.amps*1000/(part.pitch*part.pitch):G9},{part.density[k]:G9}");
       }
      }
     }
     Grid(r.supply,"supply");Grid(r.ground,"return");
    }else{
     using var w=new StreamWriter(f,new UTF8Encoding(true));
     if(kind=="report")w.Write(Report(b,r,s));
     else if(kind=="bom"){
      w.WriteLine("位号,类别,型号,标称值,库器件,封装,不贴,引脚数,层,X_mm,Y_mm,来源,DSN原理页,DSN标称值");
      foreach(var p in b.items)w.WriteLine(Csv(p.id,p.kind,p.mpn,p.value,p.device,p.package,p.dnp?"是":"",p.pins.Count,p.layer,p.x,p.y,p.source,p.sheet,p.schematicValue));
     }else{
      w.WriteLine("网络,位号,引脚,名称,层,X_mm,Y_mm");
      foreach(var p in b.items)foreach(var t in p.pins)w.WriteLine(Csv(t.net,p.id,t.no,t.name,t.layer,t.x,t.y));
     }
    }
   }
   File.Move(temp,path,true);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static string Report(Board b,RunResult r,UiState s){
  string H(string v)=>HtmlEncode(v??"");
  var html=new StringBuilder();void A(string text)=>html.AppendLine(text);
  var i=r.inputs;var g=s.range;
  A("""<!doctype html><html lang=zh-CN><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>BoardScope · 直流分析</title><style>body{margin:3em auto;padding:0 4%;max-width:1024px;font:15px/1.75 "Microsoft YaHei",sans-serif;color:#183349;overflow-wrap:anywhere}h1,h2,b{color:#05766b}h2{margin-top:1.7em;border-top:1px solid #dbe4e8;padding-top:12px}table{border-collapse:collapse;width:100%;font-variant-numeric:tabular-nums}td,th{padding:7px;text-align:left;border-bottom:1px solid #dbe4e8}section,aside{background:#e8f7f2;padding:15px 20px;border-radius:12px}section{font-size:19px}figure{display:inline-block;width:47%;margin:1%;break-inside:avoid}img{width:100%;background:#122633}small{color:#536679}@media print{*{print-color-adjust:exact}h2,h3{break-after:avoid}}</style>""");
  A($"<b>BoardScope　/　PCB 电源分析</b>　　 {DateTime.Now:yyyy-MM-dd HH:mm:ss}<h1>{H(b.title)} · 直流压降</h1><p>{H(b.type)}　{b.items.Count} 个器件　{H(r.status)}　{(b.demo?"教学演示，参数为假设值":"用户指定工况")}</p>");
  A($"<section>负载端 <b>{r.delivered:0.00000} V</b>　 总压降 <b>{1000*r.drop:0.###} mV</b>　 回路电流 <b>{r.amps:G6} A</b>　 路径损耗 <b>{1000*r.totalW:0.###} mW</b></section>");
  A($"<p>输入 {i.voltage} V　负载功率 {r.loadW:G6} W　总串阻 {1000*r.totalR:0.####} mΩ　附加电阻 {i.extra} mΩ，损耗 {r.extraW*1000:G5} mW</p>");
  string mode=i.mode=="device"?"芯片负载 · "+i.device.name:i.mode=="power"?$"恒功率 {i.load} W":i.mode=="resistor"?$"恒阻 {i.load} Ω":$"恒流 {i.amps} A";
  A($"<p>{mode}　铜温 {i.temp} ℃　默认铜厚 {i.thick} μm　孔铜 {i.plating} μm　板厚 {i.depth} mm　步长 {i.pitch} mm　网格偏移 {i.ox} / {i.oy} 格　X2 筛选 {(i.isolate?"开":"关")}</p>");
  if(i.spacing?.Length>0)A("<p>层间距 (mm)　"+H(string.Join(" / ",i.spacing))+"</p>");
  A("<aside>");
  if(g.confirmed&&g.min<g.max)A($"<b>{H(g.target)}　{g.min} 至 {g.max} V</b>　{(r.delivered>=g.min&&r.delivered<=g.max?"在设定窗口内":"超出设定窗口")}，距下限 {1000*(r.delivered-g.min):0.##} mV，距上限 {1000*(g.max-r.delivered):0.##} mV。仅检查该工况的供电电压。<br>{H(g.source)}　{H(g.condition)}<br>{H(g.quote)}");
  else A("未确认供电工作范围，不判断芯片工作状态。");
  A("</aside><p>"+H(s.comparison)+"</p>");
  var budget=Sensitivity.Budget(r,s.range);
  if(budget!="")A("<p>"+H(budget)+"</p>");
  if(!string.IsNullOrEmpty(r.sensitivity))A("<aside>"+H(r.sensitivity).Replace("\n","<br>")+"</aside>");
  if(r.device!=null){
   var device=r.device;
   A("<h2>芯片负载与供电余量</h2><p>"+H(device.parameters)+"</p><p>来源　"+H(i.device.source)+"</p>");
   A("<p>上方负载端为芯片输入，负载功率为芯片及下游整体取电。下表中的路径损耗已包含公共串阻。空白项表示未启用或目标工况无法保证。</p>");
   A("<table><tr><th>输入 V<th>铜温 ℃<th>取电 A<th>芯片输入 V<th>输出 V<th>路径损耗 mW<th>器件或整级损耗 mW<th>估计结温 ℃<th>核对结果");
   foreach(var p in new[]{device.work}.Concat(device.corners)){
    A($"<tr><td>{p.sourceV:G6}<td>{p.temp}<td>{p.amps:G6}<td>{p.vin:F5}<td>{p.vout:F5}<td>{p.pathW*1000:F3}<td>{p.loss*1000:F3}<td>{p.junction:F2}<td>{H(Devices.Description(p,g))}");
   }
   A("</table>");
   if(device.work.margin!=null)A($"<p>标称工况扣除最小压差后的剩余裕量 {device.work.margin*1000:F3} mV。</p>");
   if(device.work.efficiency!=null)A($"<p>标称工况输出功率 {i.load*device.work.vout:F5} W，器件或整级效率 {device.work.efficiency:F3}%。</p>");
   A("<p>"+H(device.note)+" 下面的强制扫流只对比输入路径，未重算芯片工作点。</p>");
  }
  if(r.readings.Count>0){
   A("<h2>多负载共用铜路</h2><p>首页电压和压降为主负载 B，电流和功耗为全部负载合计。分段等效电阻按总损耗除以总电流平方计算。附加串阻置于公共路径。</p><table><tr><th>端点<th>电流 A<th>供电 mV<th>地抬升 mV<th>负载电压 V<th>工作窗口");
   foreach(var t in r.readings){
    var lo=t==r.readings[0]&&g.confirmed?g.min:t.min;var hi=t==r.readings[0]&&g.confirmed?g.max:t.max;
    string state=lo==null?"未设置":$"{lo} – {hi} V "+(t.delivered>=lo&&t.delivered<=hi?"范围内":"范围外");
    A($"<tr><td>{H(t.plus)} / {H(t.minus)}<td>{t.amps:G6}<td>{t.plusMv:F4}<td>{t.minusMv:F4}<td>{t.delivered:F6}<td>{H(state)}");
   }
   A("</table>");
  }
  A("<h2>负载电流扫描</h2><p>固定输入电压、温度和路径电阻，按工作点电流的比例强制扫流。多负载按相同比例调整，电压显示主负载。恒阻和恒功率模型仅用于确定基准电流。未考虑限流、温升或其他负载。</p><table><tr><th>比例<th>电流 A<th>负载端 V<th>压降 mV<th>损耗 mW<th>供电窗口");
  foreach(double k in new[]{0,.25,.5,.75,1,1.25,1.5,2}){
   double amps=k*r.amps,drop=k*r.drop,u=i.voltage-drop;
   string check=!g.confirmed?"未设置":u>=g.min&&u<=g.max?"范围内":"范围外";
   A(u>0?$"<tr><td>{100*k}%<td>{amps:G6}<td>{u:0.00000}<td>{drop*1e3:0.###}<td>{k*k*r.totalW*1e3:0.###}<td>{check}":$"<tr><td>{100*k}%<td>{amps:G6}<td colspan=4>无法维持正电压");
  }
  A("</table>");
  void Stage(string name,Result p,Contact from,Contact to){
   if(p==null)return;
   string Point(Contact t)=>$"{H(t.label)}　{H(t.net)}　{H(t.layer)} ({t.x:0.####}, {t.y:0.####}) mm　接触半径 {t.radius} mm";
   A($"<h2>{name}　{(r.readings.Count>0?"加权平均 ":"")}{p.mv:0.###} mV　·　{p.mw:0.###} mW</h2>{Point(from)}<br>→ {Point(to)}");
   A($"<p>等效电阻 {p.resistance*1000:0.####} mΩ　孔壁损耗 {p.viaMw:0.####} mW　有效节点 {p.active}　迭代 {p.iterations} 次　残差 {p.residual:E2}　守恒误差 {p.discrepancy:E2}</p>");
   A("<p>"+string.Join("　",p.layerNames.Select((n,k)=>H(n)+" · "+(i.copper?.GetValueOrDefault(n,i.thick)??i.thick)+" μm · "+p.sheet[k].ToString("F4")+" mΩ/□"))+"</p>");
   foreach(var t in p.notes)A("<p>· "+H(t)+"</p>");
   A("<p><b>各层面铜损耗</b>　"+H(p.Faces())+"。孔壁损耗单独统计。</p>");
   A($"<p>左图为相对起点的压降，多负载回流按相对公共地的抬升，蓝至红 0 – {p.maxMv:G5} mV。右图为面损耗密度，深蓝至红 0 – {p.peak:G5} mW/mm²，平方根色阶。</p>");
   foreach(var m in p.maps)A($"<figure><figcaption>{H(m.name)} · 压降</figcaption><img src='data:image/png;base64,{m.voltage}'></figure><figure><figcaption>{H(m.name)} · 损耗密度</figcaption><img src='data:image/png;base64,{m.watts}'></figure>");
   A($"<p>面内电流密度 · 蓝至红 0 – {p.peakJ:G5} A/mm²，平方根色阶。以相邻网格电位差估计，端点、孔边和尖角对网格尤其敏感，不作为安全载流额定值。</p>");
   foreach(var m in p.maps)A($"<figure><figcaption>{H(m.name)} · 电流密度</figcaption><img src='data:image/png;base64,{m.density}'></figure>");
   if(p.barrels.Count>0){
    A($"<h3>过孔电流 · {p.connectedVias} 个载流孔，最多列出 50 段</h3><table><tr><th>X / Y (mm)<th>孔径 (mm)<th>层对<th>电流 (mA)<th>损耗 (mW)");
    foreach(var v in p.barrels)A($"<tr><td>{v.x:0.###} / {v.y:0.###}<td>{v.diameter}<td>{H(v.from)} → {H(v.to)}<td>{v.ma:0.####}<td>{v.mw:G5}");
    A("</table>");
   }
  }
  Stage("供电",r.supply,i.a,i.b);Stage("回流",r.ground,i.c,i.d);
  A("<h2>计算边界与数据来源</h2><p>稳态铜箔方阻网格，20 ℃ 电阻率 1.724 × 10⁻⁸ Ω·m，温度系数 0.00393 / ℃。孔壁近似圆筒，端子接触区等势。电流分布依赖网格、铜厚和接触尺寸。供电与回流分别求解，同网恒流负载可联合求解。未模拟芯片内部、开关瞬态、额外器件或自发热。应结合细化复算、原始设计和实测核对。</p>");
  foreach(var note in b.notes)A("<p>· "+H(note)+"</p>");
  A("<small>"+H(string.Join(" · ",b.sources))+"</small></html>");return html.ToString();
 }
}

