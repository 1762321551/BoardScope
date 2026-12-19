using static BoardScope.Files;
namespace BoardScope;

static class Resistance {
 public record R(string id,string a,string b,double value);
 public record Sink(string node,double amps);
 public record Reading(R part,double drop,double? amps,double loss);
 public record Network(Dictionary<string,double> volts,List<Reading> branches,double current,double loss,double load);
 public static double? Ohms(string text){
  string s=Regex.Replace(text.Trim(),"(?i)Ω|ohms?","R");
  s=Regex.Replace(s,@"(\d)\s+([RkKmMgG])(?=$|\s|R)","$1$2");
  if(Regex.IsMatch(s,@"(?i)\b(?:NC|DNP|DNI|N/A|NM)\b|不贴"))return null;
  var m=Regex.Match(s,@"^(\d+(?:\.\d+)?|\.\d+)([rRkKmMgG]?)(\d*)[rR]?(?=$|[\s,/±%])");
  if(!m.Success||m.Groups[3].Length>0&&m.Groups[1].Value.Contains('.'))return null;
  double factor=m.Groups[2].Value switch{"k" or "K"=>1e3,"M"=>1e6,"m"=>1e-3,"G" or "g"=>1e9,_=>1};
  double v=Num(m.Groups[1].Value+(m.Groups[3].Length==0?"":"."+m.Groups[3].Value),-1)*factor;
  return v>=0&&v<1e13?v:null;
 }
 public static IEnumerable<Part> Parts(Board b)=>b.items.Where(p=>p.kind=="电阻"&&p.pins.Count==2&&p.pins.All(t=>!Floating(t.net))&&p.pins[0].net!=p.pins[1].net);
 public static Network Solve(List<R> rs,string src,string gnd,double v,List<Sink> sinks){
  if(rs.Count<1||rs.Count>3000)throw new Exception("请勾选 1 至 3000 个电阻。");
  if(src==""||gnd==""||src==gnd||!(v>0&&v<=2000))throw new Exception("请指定电源、参考地和有效电压。");
  Dictionary<string,string> remap=new();
  string Find(string n){while(remap.TryGetValue(n,out var t))n=t;return n;}
  foreach(var r in rs){
   if(!double.IsFinite(r.value)||r.value is <0 or >1e12 or >0 and <1e-7)throw new Exception(r.id+" 阻值无效。");
   string a=Find(r.a),b=Find(r.b);if(a!=b&&r.value==0)remap[a]=b;
  }
  src=Find(src);gnd=Find(gnd);
  if(src==gnd)throw new Exception("零欧电阻将电源短接到地，请核对装配。");
  var use=new HashSet<string>{src,gnd};
  bool more=true;
  while(more){
   more=false;
   foreach(var r in rs){
    string a=Find(r.a),b=Find(r.b);
    if(use.Contains(a)!=use.Contains(b)){use.Add(a);use.Add(b);more=true;}
   }
  }
  var nodes=use.Where(t=>t!=src&&t!=gnd).ToList();int n=nodes.Count;
  if(n>450)throw new Exception("未知网络数超过 450，请缩小电路范围。");
  var idx=nodes.Select((k,i)=>(k,i)).ToDictionary(t=>t.k,t=>t.i);
  var volts=new Dictionary<string,double>{{src,v},{gnd,0}};
  var matrix=new double[n,n+1];
  void Stamp(string a,string b,double g){
   if(!idx.TryGetValue(a,out int i))return;
   matrix[i,i]+=g;
   if(volts.TryGetValue(b,out double fixedV))matrix[i,n]+=g*fixedV;else matrix[i,idx[b]]-=g;
  }
  var active=rs.Where(r=>use.Contains(Find(r.a))).ToList();
  if(active.Count==0)throw new Exception("选择的电阻未接入电源或地。");
  foreach(var r in active){
   string a=Find(r.a),b=Find(r.b);
   if(a!=b){Stamp(a,b,1/r.value);Stamp(b,a,1/r.value);}
  }
  foreach(var s in sinks){
   string a=Find(s.node);
   if(!use.Contains(a)||a==gnd||!double.IsFinite(s.amps)||s.amps<0)throw new Exception("负载网络未接入或电流无效。");
   if(a!=src)matrix[idx[a],n]-=s.amps;
  }
  for(int k=0;k<n;k++){
   int pivot=k;
   for(int j=k+1;j<n;j++)if(Math.Abs(matrix[j,k])>Math.Abs(matrix[pivot,k]))pivot=j;
   if(Math.Abs(matrix[pivot,k])<1e-16)throw new Exception("节点方程奇异，请核对是否有浮空网络。");
   if(pivot!=k)for(int j=k;j<=n;j++)(matrix[k,j],matrix[pivot,j])=(matrix[pivot,j],matrix[k,j]);
   for(int i=k+1;i<n;i++){
    double f=matrix[i,k]/matrix[k,k];if(f==0)continue;
    for(int j=k;j<=n;j++)matrix[i,j]-=matrix[k,j]*f;
   }
  }
  for(int i=n-1;i>=0;i--){
   double u=matrix[i,n];for(int j=i+1;j<n;j++)u-=matrix[i,j]*volts[nodes[j]];
   volts[nodes[i]]=u/matrix[i,i];
  }
  var currents=use.ToDictionary(t=>t,t=>0d);var parts=new List<Reading>();double loss=0,demand=0;
  foreach(var r in active){
   string a=Find(r.a),b=Find(r.b);double dv=volts[a]-volts[b];double i=r.value==0?0:dv/r.value;
   volts[r.a]=volts[a];volts[r.b]=volts[b];currents[a]+=i;currents[b]-=i;loss+=dv*i;parts.Add(new(r,dv,r.value==0?null:i,dv*i));
  }
  foreach(var s in sinks){
   var a=Find(s.node);volts[s.node]=volts[a];currents[a]+=s.amps;demand+=s.amps*volts[a];
   if(s.amps>0&&volts[a]<=0)throw new Exception("负载使节点电压不大于零。请核对电阻或减小负载。");
  }
  double current=currents[src];double err=Math.Abs(v*current-loss-demand);
  if(!double.IsFinite(err)||err>Math.Max(1e-10,Math.Abs(v*current)*1e-6)||nodes.Any(k=>Math.Abs(currents[k])>Math.Max(1e-10,Math.Abs(current)*1e-6)))throw new Exception("未通过功率或电流守恒检查。请核对阻值跨度。");
  return new(volts,parts,current,loss,demand);
 }
}
public sealed partial class Shell{
 sealed partial class Desktop {
  TextBox findPart,partInfo;
  ComboBox category;
  DataGridView list,terminals;
  Label partCount;
  Control PartsPanel(){
   var root=Grid([-1],[56,-1,38]);root.BackColor=Color.White;
   var bar=Row(56);Place(root,bar,0,0);findPart=Input("",216);findPart.PlaceholderText="位号、型号、封装、网络";
   category=Combo(119,"全部类别");
   bar.Controls.AddRange([findPart,category,Btn("电阻网络",110,Resistors,true),Btn("器件 CSV",108,()=>Export("bom")),Btn("网络 CSV",108,()=>Export("net")),Btn("追加资料",104,()=>Run("append"))]);
   var inner=Grid([-62,-38],[-1]);Place(root,inner,0,1);
   list=Table(("位号",75),("类别",95),("标称值 / 料号",186),("封装",151),("引脚数",72));
   Place(inner,list,0,0);list.Margin=new Padding(0,0,S(7),0);
   var side=Grid([-1],[158,46,-1]);side.BackColor=Color.White;Place(inner,side,1,0);
   partInfo=new TextBox{Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Ink,ScrollBars=ScrollBars.Vertical,Font=F(9.5f)};
   Place(side,partInfo,0,0,9);
   var options=Row(46);options.Controls.AddRange([Btn("在板图定位",116,Locate),Btn("查看手册",109,()=>{
    SelectPage(2);if(list.CurrentRow?.Tag is Part p)target.Text=(p.id+" "+First(p.mpn,p.value,p.device)).Trim();
   })]);
   Place(side,options,0,1);
   terminals=Table(("引脚",58),("名称",99),("网络",146),("层",71));Place(side,terminals,0,2);
   partCount=Lab("",0,32,false,9,Sub);Place(root,partCount,0,2);
   findPart.TextChanged+=(_,_)=>{if(!changing)PopulateParts();};
   category.SelectedIndexChanged+=(_,_)=>{if(!changing)PopulateParts();};
   list.SelectionChanged+=(_,_)=>ShowPart();
   terminals.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Guard(()=>Locate(true));};
   list.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Guard(Locate);};
   return root;
  }
  void ResetParts(){
   findPart.Text="";Options(category,new[]{"全部类别"}.Concat(b.items.Select(p=>p.kind).Distinct()));PopulateParts();
  }
  void PopulateParts(){
   string query=findPart.Text.Trim();
   list.Rows.Clear();int matches=0;
   foreach(var p in b.items){
    if(category.SelectedIndex>0&&p.kind!=category.Text)continue;
    if(query!=""&&!string.Join(' ',p.id,p.mpn,p.value,p.package,p.device,p.sheet,p.schematicValue).Contains(query,StringComparison.OrdinalIgnoreCase)&&!p.pins.Any(t=>(t.name+" "+t.net).Contains(query,StringComparison.OrdinalIgnoreCase)))continue;
    if(++matches>5000)continue;
    list.Rows[list.Rows.Add(p.id+(p.dnp?" *":""),p.kind,First(p.value,p.mpn,p.device),p.package,p.pins.Count)].Tag=p;
   }
   partCount.Text=$"   已匹配 {matches} / {b.items.Count} 个器件   ·   * 表示不贴装   ·   双击引脚定位到板图   "+(matches>5000?"只显示前 5000 项，请缩小搜索范围。":"");
   ShowPart();
  }
  void ShowPart(){
   terminals.Rows.Clear();partInfo.Text="";
   if(list.CurrentRow?.Tag is not Part p)return;
   partInfo.Text=$"{p.id}     {p.kind}     {p.value}\r\n型号    {First(p.mpn,"未提供")}\r\n封装    {p.package}\r\n库名    {p.device}\r\n来源    {p.source}  {p.sheet}  {p.schematicValue}\r\n位置    "+(p.x.HasValue?$"{p.layer}    {p.x:0.###}, {p.y:0.###} mm":"无板级坐标");
   foreach(var t in p.pins)terminals.Rows[terminals.Rows.Add(t.no,t.name,t.net,t.layer)].Tag=t;
  }
  void Locate()=>Locate(false);
  void Locate(bool highlight){
   if(list.CurrentRow?.Tag is not Part p)return;
   Terminal t=terminals.CurrentRow?.Tag as Terminal;
   if(!p.x.HasValue&&t?.x==null)throw new Exception("当前器件没有坐标，请添加同版 PCB 或坐标文件。");
   SelectPage(0);map.SelectedIndex=0;
   string name=t?.layer??p.layer;if(layer.Items.Contains(name))layer.SelectedItem=name;
   Highlight(highlight&&t!=null&&!Floating(t.net)?t.net:"");
   boardView.Center(t?.x??p.x.Value,t?.y??p.y.Value,p);
   Hint(p.id+"    "+p.value+"    "+p.package+"    "+t?.net);
  }
  void Resistors(){
   using var dlg=Dialog("电阻网络 · 直流工作点",1060,730);
   var form=Grid([-1],[44,65,48,-1,50,-1]);form.BackColor=Color.White;
   Place(form,Lab("  理想电源和独立恒流负载。仅包含所选双端电阻，零欧按短接合并，未计入铜阻、芯片和其他电源。",0,36,false,9,Sub),0,0);
   var parts=Resistance.Parts(b).ToList();
   string[] nets=parts.SelectMany(p=>p.pins).Concat(pins.Select(p=>p.t)).Select(t=>t.net).Where(n=>!Floating(n)).Distinct().OrderBy(n=>n).ToArray();
   var pos=Combo(180,nets);var neg=Combo(180,nets);var voltage=Input(cfg.voltage);var sink=Combo(160,nets);var amps=Input("");
   neg.SelectedItem=nets.FirstOrDefault(n=>n=="GND"||n=="0")??nets.FirstOrDefault(n=>n.Contains("GND"));
   pos.SelectedItem=cfg.b?.net??nets.FirstOrDefault(n=>Regex.IsMatch(n,"(?i)VCC|VBAT|VIN|3V3|5V|KL[0-9]{2}|VBUS"))??nets.FirstOrDefault();
   Place(form,Fields(170,("电源网络",pos),("参考地",neg),("电压 V",voltage),("负载节点",sink),("负载电流 mA",amps)),0,1);
   List<Resistance.Sink> sinks=[];var line=Row();var loads=Combo(274);
   var result=Lab("",0,40,true,9,Teal);
   var output=Grid([-35,-65],[-1]);var nodes=Table(("节点",134),("电压 V",104));var values=Table(("位号",72),("电流方向",168),("压差 V",96),("电流 mA",89),("损耗 mW",93));
   Place(output,nodes,0,0);Place(output,values,1,0);Place(form,output,0,5);
   void Reset(){result.Text="";values.Rows.Clear();nodes.Rows.Clear();}
   void LoadList(){Options(loads,sinks.Select(s=>s.node+"   "+(s.amps*1e3).ToString("G7")+" mA"));Reset();}
   line.Controls.AddRange([Btn("添加负载",105,()=>{sinks.Add(new(sink.Text,Must(amps.Text)*.001));LoadList();amps.Text="";}),loads,Btn("移除",70,()=>{if(loads.SelectedIndex>=0){sinks.RemoveAt(loads.SelectedIndex);LoadList();}}),Lab("只计算已添加的负载，支持多路。",300)]);
   Place(form,line,0,2);
   var grid=Table(("位号",77),("原始值",122),("网络 1",157),("网络 2",157),("阻值 Ω · 可编辑",134));grid.ReadOnly=false;
   foreach(DataGridViewColumn col in grid.Columns)col.ReadOnly=col.Index!=4;
   grid.Columns.Insert(0,new DataGridViewCheckBoxColumn{HeaderText="使用",MinimumWidth=S(55),FillWeight=60});
   foreach(var p in parts){
    var r=Resistance.Ohms(p.value);
    grid.Rows.Add(!p.dnp&&r!=null,p.id,p.value+(p.dnp?" DNP":""),p.pins[0].net,p.pins[1].net,r?.ToString());
   }
   Place(form,grid,0,3);
   grid.CurrentCellDirtyStateChanged+=(_,_)=>{if(grid.IsCurrentCellDirty&&grid.CurrentCell is DataGridViewCheckBoxCell)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
   grid.CellValueChanged+=(_,_)=>Reset();pos.SelectedIndexChanged+=(_,_)=>Reset();neg.SelectedIndexChanged+=(_,_)=>Reset();voltage.TextChanged+=(_,_)=>Reset();
   void Compute(){
    Reset();grid.EndEdit();
    var rs=new List<Resistance.R>();
    foreach(DataGridViewRow row in grid.Rows){
     string C(int i)=>row.Cells[i].Value?.ToString()??"";
     if(row.Cells[0].Value is true)rs.Add(new(C(1),C(3),C(4),Must(C(5))));
    }
    var res=Resistance.Solve(rs,pos.Text,neg.Text,Must(voltage.Text),sinks);
    result.Text=$"  电源 {res.current*1e3:G6} mA     电阻损耗 {res.loss*1e3:G6} mW     负载 {res.load*1e3:G6} mW   ·   {res.branches.Count} 条支路";
    foreach(var (node,v) in res.volts)nodes.Rows.Add(node,v.ToString("G8"));
    foreach(var r in res.branches.OrderByDescending(r=>r.loss))values.Rows.Add(r.part.id,r.part.a+" → "+r.part.b,r.drop.ToString("G7"),(r.amps*1000)?.ToString("G7")??"—",(r.loss*1000).ToString("G7"));
   }
   var calc=Row();result.Width=S(660);calc.Controls.AddRange([Btn("计算直流工作点",160,Compute,true),result]);Place(form,calc,0,4);
   dlg.Controls.Add(form);dlg.ShowDialog(host);
  }
 }
}

