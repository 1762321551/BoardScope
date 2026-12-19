using static BoardScope.Files;
namespace BoardScope;
public sealed partial class Shell{
 sealed partial class Desktop{
  void Stackup(){
   using var dlg=Dialog("图层与求解设置",750,700);
   var stack=Grid([-1],[66,66,46,-1,47,60,42,48]);stack.BackColor=Color.White;
   var thick=Input(cfg.thick);
   var plating=Input(cfg.plating);var depth=Input(cfg.depth);var step=Input(cfg.pitch);var temp=Input(cfg.temp);var radius=Input(cfg.radius);var ox=Input(cfg.ox);var oy=Input(cfg.oy);var spacing=Input(string.Join(", ",cfg.spacing??[]));
   Place(stack,Fields(170,("默认铜厚 μm",thick),("孔铜厚度 μm",plating),("板厚 mm",depth),("铜温 ℃",temp)),0,0);
   Place(stack,Fields(170,("网格步长 mm",step),("接触半径 mm",radius),("X 偏移 ±0.5 格",ox),("Y 偏移 ±0.5 格",oy)),0,1);
   var check=Row();var across=CheckBoxFor("跨层计算，使用金属化孔",cfg.multi,227);var isolate=CheckBoxFor("仅保留目标 X2 网络和无标注图元",cfg.isolate,342);
   check.Controls.AddRange([across,isolate]);Place(stack,check,0,2);
   var grid=Table(("图层（顶层 → 底层）",240),("用途",160),("覆盖铜厚 μm",125));
   grid.ReadOnly=false;grid.Columns[0].ReadOnly=grid.Columns[1].ReadOnly=true;
   grid.Columns.Insert(0,new DataGridViewCheckBoxColumn{HeaderText="使用",FillWeight=65,MinimumWidth=S(56)});
   foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
   var films=b.layers.Where(l=>l.role is "copper" or "unknown").ToList();
   foreach(var name in state.layers.Concat(films.Select(l=>l.name)).Distinct()){
    var f=films.First(l=>l.name==name);
    int row=grid.Rows.Add(state.layers.Contains(name),name,!f.trusted?"不支持求解":f.role=="unknown"?"待确认":"铜层",cfg.copper!=null&&cfg.copper.TryGetValue(name,out double t)?t.ToString():"");
    grid.Rows[row].Tag=f;
   }
   Place(stack,grid,0,3);
   void MoveBy(int v){
    grid.EndEdit();var row=grid.CurrentRow;if(row==null)return;
    int k=row.Index+v;if(k<0||k>=grid.RowCount)return;
    grid.Rows.Remove(row);grid.Rows.Insert(k,row);grid.CurrentCell=grid[1,k];
   }
   var order=Row();order.Controls.AddRange([Btn("上移",77,()=>MoveBy(-1)),Btn("下移",77,()=>MoveBy(1)),Lab("铜厚留空时使用默认值。跨层请勾选完整同版正片。",485)]);Place(stack,order,0,4);
   Place(stack,Fields(655,("相邻铜层间距 mm，以逗号分隔，留空按板厚均分",spacing)),0,5);
   Place(stack,Lab("建议最细线路、间隙与孔径至少跨 3 格，改变偏移量可检查数值敏感性。",0,32,false,9,Sub),0,6);
   void Apply(){
    grid.EndEdit();var updated=JsonSerializer.Deserialize<Scenario>(Pack(cfg),Json);
    updated.thick=Must(thick.Text);updated.plating=Must(plating.Text);updated.depth=Must(depth.Text);updated.pitch=Must(step.Text);updated.temp=Must(temp.Text);
    updated.radius=Must(radius.Text);updated.ox=Must(ox.Text);updated.oy=Must(oy.Text);
    if(updated.pitch is <.005 or >2||updated.radius is <.015 or >10)throw new Exception("网格步长应在 0.005 至 2 mm 之间，接触半径应在 0.015 至 10 mm 之间。");
    updated.multi=across.Checked;updated.isolate=isolate.Checked;updated.copper=new();
    var selected=new List<string>();
    foreach(DataGridViewRow row in grid.Rows){
     if(row.Cells[0].Value is not true)continue;
     var film=(Film)row.Tag;
     if(!film.trusted)throw new Exception(film.name+" 有未支持的光绘指令。");
     selected.Add(film.name);
     var value=row.Cells[3].Value?.ToString();if(!string.IsNullOrWhiteSpace(value))updated.copper[film.name]=Must(value);
    }
    updated.spacing=spacing.Text.Split([',','，',' '],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(Must).ToArray();
    if(updated.spacing.Length>0&&(updated.spacing.Length!=selected.Count-1||updated.spacing.Any(z=>z<=0)))throw new Exception("间距数量应比图层数少一，且必须为正值。");
    state.layers=selected.ToArray();state.config=updated;
    foreach(var p in Contacts().Concat(cfg.branches.SelectMany(t=>new[]{t.plus,t.minus})))if(p!=null)p.radius=updated.radius;
    project.Text=$"{b.title}      {b.type}    /    {b.items.Count} 个器件   ·   {state.layers.Length} 个选中铜层";
    ClearResult();dlg.Close();
   }
   var foot=Row();foot.Controls.Add(Btn("应用叠层与网格",192,Apply,true));Place(stack,foot,0,7);
   dlg.Controls.Add(stack);dlg.ShowDialog(host);
  }
  void Branches(){
   if(cfg.a==null||cfg.b==null||Floating(cfg.b.net)||cfg.loop&&(cfg.c==null||cfg.d==null||Floating(cfg.c.net)))throw new Exception("请先指定有网络名的主负载和供电端。");
   using var dlg=Dialog("多个负载共用铜路",855,550);
   var plus=Placed().Where(p=>p.t.net==cfg.b.net).ToList();
   var minus=Placed().Where(p=>p.t.net==cfg.c?.net).ToList();
   var all=new List<Branch>(cfg.branches);
   var grid=Table(("正端",123),("地端",120),("电流 A",87),("下限 V",92),("上限 V",92));
   foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
   grid.ReadOnly=false;grid.Columns[0].ReadOnly=grid.Columns[1].ReadOnly=true;
   void RowFor(Branch tap){grid.Rows.Add(tap.plus.label,cfg.loop?tap.minus?.label:"理想回流",tap.amps,tap.min,tap.max);}
   foreach(var t in all)RowFor(t);
   var ps=Combo(226,plus.Select(p=>p.ToString()).ToArray());var ms=Combo(226,minus.Select(p=>p.ToString()).ToArray());ms.Enabled=cfg.loop;
   void DefaultGround(){if(ps.SelectedIndex>=0&&cfg.loop)ms.SelectedIndex=minus.FindIndex(m=>m.part==plus[ps.SelectedIndex].part);}
   ps.SelectedIndexChanged+=(_,_)=>DefaultGround();DefaultGround();
   var top=Row(52);
   void Add(){
    if(all.Count>=23)throw new Exception("最多添加 23 个附加负载。");
    if(ps.SelectedIndex<0||cfg.loop&&ms.SelectedIndex<0)throw new Exception("请选择负载正端和地端。");
    var p=plus[ps.SelectedIndex].Point(cfg.radius);var m=cfg.loop?minus[ms.SelectedIndex].Point(cfg.radius):null;
    if(new[]{cfg.a,cfg.b,cfg.c,cfg.d}.Concat(all.SelectMany(t=>new[]{t.plus,t.minus})).Where(t=>t!=null).Any(t=>t.label==p.label||t.label==m?.label))throw new Exception("请使用独立的引脚作为负载端点。");
    var t=new Branch{plus=p,minus=m,amps=.1};all.Add(t);RowFor(t);
   }
   void Remove(){if(grid.CurrentRow!=null){int i=grid.CurrentRow.Index;all.RemoveAt(i);grid.Rows.RemoveAt(i);}}
   top.Controls.AddRange([ps,ms,Btn("添加负载",100,Add),Btn("移除所选",100,Remove)]);
   var intro=Lab($"  主负载 {cfg.b.label}，电流 {load.Text} A。选择附加负载引脚，编辑电流和已确认的工作范围。",0,44,true,10);
   void Save(){
    grid.EndEdit();List<Branch> next=[];
    for(int i=0;i<all.Count;i++){
     var t=all[i];string Col(int k)=>grid[k,i].Value?.ToString()??"";
     var tap=new Branch{plus=t.plus,minus=t.minus,amps=Must(Col(2))};
     if(tap.amps<=0)throw new Exception("每一路电流应大于 0 A。");
     if(Col(3)!=""||Col(4)!=""){tap.min=Must(Col(3));tap.max=Must(Col(4));if(tap.min>=tap.max)throw new Exception("工作范围应满足下限小于上限。");}
     next.Add(tap);
    }
    cfg.branches=next.ToArray();ClearResult();dlg.Close();
   }
   var bottom=Row(52);bottom.Dock=DockStyle.Bottom;
   bottom.Controls.AddRange([Btn("应用设置",124,Save,true),Lab("请核对每路电流、网络和独立地端。上下限可同时留空。",600)]);
   dlg.Controls.AddRange([grid,bottom,top,intro]);intro.Dock=DockStyle.Top;dlg.ShowDialog(host);
  }
  RichTextBox details;
  Button saveReport,saveGrid,meshCheck;
  async Task CheckMesh(){
   if(host.busy||answer==null)return;
   await Post(new{op="meshCheck",config=cfg,state.layers,revision=host.revision});
  }
  Control ReportPanel(){
   var top=Row(58);
   saveReport=Btn("导出离线报告",142,()=>Export("report"),true);
   saveGrid=Btn("网格 CSV",113,()=>Export("grid"));
   meshCheck=Btn("网格偏移复核",135,async()=>{try{await CheckMesh();}catch(Exception e){Error(e.Message);}});
   top.Controls.AddRange([Lab("  直流分析报告",185,32,true,12),saveReport,saveGrid,Btn("核对工作电压",139,()=>EditRange(null)),meshCheck]);
   details=new RichTextBox{ReadOnly=true,BackColor=Color.White,ForeColor=Ink,BorderStyle=BorderStyle.None,Font=F(10),DetectUrls=false};
   var panel=PanelOf(Color.White,14);details.Dock=DockStyle.Fill;panel.Controls.Add(details);
   return Stack(top,panel);
  }
  void RenderReport(){
   var r=answer;
   saveReport.Enabled=saveGrid.Enabled=meshCheck.Enabled=r!=null;details.Clear();
   void TextLine(string msg,bool heading=false,Color? color=null){
    details.SelectionStart=details.TextLength;details.SelectionColor=color??(heading?Teal:Ink);
    using var f=F(heading?12:10,heading);details.SelectionFont=f;details.AppendText(msg+"\n\n");
   }
   if(r==null){TextLine("请先在电源分析中运行直流计算。",true);return;}
   var g=state.range;
   TextLine($"{b.title}     /     {r.status}",true);
   TextLine($"负载端 {r.delivered:F5} V        压降 {r.drop*1000:F3} mV        回路电流 {r.amps:G6} A        路径损耗 {r.totalW*1000:F3} mW",true);
   TextLine($"输入 {cfg.voltage} V    ·    等效电阻 {r.totalR*1e3:F4} mΩ    ·    负载 {r.loadW:G6} W    ·    公共串阻损耗 {r.extraW*1e3:G5} mW    ·    铜温 {cfg.temp} ℃    ·    网格 {cfg.pitch} mm");
   if(state.comparison!="")TextLine(state.comparison);
   if(!string.IsNullOrEmpty(r.sensitivity))TextLine(r.sensitivity);
   if(g.confirmed){
    bool ok=r.delivered>=g.min&&r.delivered<=g.max;
    TextLine($"{g.target}     {g.min} – {g.max} V    ·    {(ok?"设定范围内":"超出设定范围")}    ·    下限余量 {(r.delivered-g.min)*1000:F3} mV    ·    上限余量 {(g.max-r.delivered)*1000:F3} mV",true,ok?Teal:Rust);
    TextLine(Sensitivity.Budget(r,g));
    TextLine(g.source+"   "+g.condition+"\n"+g.quote);
   }else TextLine("未确认工作电压范围，暂不判断。",false,Rust);
   ReportDevice(TextLine);
   if(r.readings.Count>0){
    TextLine("多负载    /    电压和压降以主负载为准，电流与损耗为各路合计",true);
    foreach(var t in r.readings)TextLine($"{t.plus}   →   {t.minus}       {t.amps} A     供电 {t.plusMv:F3} mV     地抬升 {t.minusMv:F3} mV     负载端 {t.delivered:F5} V    "+(t.min==null?"":t.delivered>=t.min&&t.delivered<=t.max?"设定范围内":"范围外"));
   }
   void Path(string title,Result p){
    if(p==null)return;
    TextLine($"{title}     {p.mv:F4} mV     /     {p.mw:F4} mW",true);
    TextLine($"电阻 {p.resistance*1e3:F4} mΩ    ·    孔壁 {p.viaMw:F4} mW    ·    电流密度峰值 {p.peakJ:G5} A/mm²    ·    载流孔 {p.connectedVias}    ·    迭代 {p.iterations} 次    ·    守恒误差 {p.discrepancy:E2}");
    TextLine("面铜损耗（按层）    "+p.Faces());
    foreach(string note in p.notes)TextLine("•   "+note,false,Sub);
    foreach(var v in p.barrels.Take(5))TextLine($"过孔 ({v.x:0.###}, {v.y:0.###}) mm      {v.from} → {v.to}      {v.ma:F4} mA      {v.mw:G5} mW");
   }
   Path("供电 "+cfg.a.label+" → "+cfg.b.label,r.supply);if(cfg.loop)Path("回流 "+cfg.c.label+" → "+cfg.d.label,r.ground);
   TextLine("负载电流扫描    /    维持温度及路径电阻不变",true);
   foreach(double k in new[]{0,.25,.5,.75,1,1.25,1.5,2}){
    double u=cfg.voltage-r.drop*k;
    TextLine($"{k*100:0}%      {r.amps*k:G5} A      "+(u>0?$"电压 {u:F5} V       压降 {r.drop*k*1e3:F3} mV       损耗 {r.totalW*k*k*1e3:F3} mW":"无法维持正电压"));
   }
   TextLine("铜箔稳态估算。未考虑自发热、芯片内部或其他负载。请结合实际叠层、手册条件与实测核对。离线报告含各层热图及更多过孔电流。",false,Sub);
   details.Select(0,0);details.ScrollToCaret();
  }
 }
}

