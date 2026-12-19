using static BoardScope.Files;
namespace BoardScope;
public sealed partial class Shell {
 sealed partial class Desktop {
  record Pin(Part part,Terminal t){
   public string id=>part.id+"."+t.no;
   public Contact Point(double radius)=>new(){label=id,net=t.net,x=t.x.Value,y=t.y.Value,layer=t.layer,radius=radius};
   public override string ToString()=>id+"   "+t.net+"   "+t.name;
  }
  record Pair(Pin a,Pin b,Pin c,Pin d);
  List<Pin> pins=[];
  IEnumerable<Pin> Placed()=>pins.Where(p=>p.t.x.HasValue&&state.layers.Contains(p.t.layer)&&!p.part.dnp);
  List<Pair> Pairs(){
   var available=Placed().Where(p=>!Floating(p.t.net)).ToList();
   var byPart=available.ToLookup(p=>p.part);
   var byNet=available.Where(p=>p.part.kind is "连接器" or "测试点").ToLookup(p=>p.t.net);
   List<Pair> pairs=[];
   foreach(var u in b.items.Where(q=>q.kind is "芯片" or "稳压器")){
    var chip=byPart[u];
    foreach(var pt in chip.Where(p=>Regex.IsMatch(p.t.net+" "+p.t.name,@"(?i)V(B|DD|CC|IN|BAT|BUS|PWR)|\bIN\b|\+|\dV|SUPPLY|KL[0-9]{2}")&&!Regex.IsMatch(p.t.net,@"(?i)GND|VSS"))){
     foreach(var lead in byNet[pt.t.net]){
      var c=chip.FirstOrDefault(p=>Regex.IsMatch(p.t.net,"(?i)GND|VSS|^0$")&&byPart[lead.part].Any(d=>d.t.net==p.t.net));
      var d=c==null?null:byPart[lead.part].First(p=>p.t.net==c.t.net);
      pairs.Add(new(lead,pt,c,d));if(pairs.Count>4096)break;
     }
     if(pairs.Count>4096)break;
    }
    if(pairs.Count>4096)break;
   }
   return pairs.OrderByDescending(p=>p.d!=null).ToList();
  }
  BoardView boardView;
  ComboBox layer,stage,map,mode;
  CheckBox loop,labels;
  Label probe,summary,modelLabel;
  Button[] points;Button multiButton,rangeButton,runButton,refineButton,focusButton;
  TextBox volts,load,extra;
  Label[] stats,statLabels;
  int pick=-1;double baseline=0;
  Contact[] Contacts()=>[cfg.a,cfg.b,cfg.c,cfg.d];
  FlowLayoutPanel Fields(int cellWidth,params (string title,Control value)[] items){
   var row=Row(66);row.Padding=Padding.Empty;
   foreach(var item in items){
    var p=PanelOf(Color.White,0);p.Size=new Size(S(cellWidth),S(64));p.Padding=new Padding(S(6),0,S(6),0);
    var caption=Lab(item.title,0,26,false,9,Sub);caption.Dock=DockStyle.Top;
    item.value.Dock=DockStyle.Top;p.Controls.AddRange([item.value,caption]);row.Controls.Add(p);
   }
   return row;
  }
  FlowLayoutPanel Vertical(int pad=0)=>new(){Dock=DockStyle.Fill,BackColor=Color.White,Padding=Pad(pad),FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Margin=Padding.Empty};
  Control PowerPanel(){
   var root=Grid([-1,348],[-1]);var left=Grid([-1],[52,-1,36,108]);Place(root,left,0,0);left.Margin=new Padding(0,0,S(12),0);
   var top=Row(52);Place(left,top,0,0);
   layer=Combo(120);stage=Combo(85,"供电","回流");map=Combo(94,"板图","压降","电流密度","损耗密度");
   labels=CheckBoxFor("位号",true,63);

   boardView=new BoardView(this);Place(left,boardView,0,1);
   layer.SelectedIndexChanged+=(_,_)=>{boardView.RefreshImage();NetStatus();};
   labels.CheckedChanged+=(_,_)=>boardView.Invalidate();
   map.SelectedIndexChanged+=(_,_)=>UpdateLayer();stage.SelectedIndexChanged+=(_,_)=>UpdateLayer();
   probe=Lab("",0,32,false,9,Sub);probe.BackColor=Color.White;probe.Padding=new Padding(S(10),0,0,0);var probeBar=PanelOf(Color.White);Place(left,probeBar,0,2);
   probe.Dock=DockStyle.Fill;focusButton=Btn("定位回路",90,()=>boardView.FocusCircuit());focusButton.Dock=DockStyle.Right;
   probeBar.Controls.Add(probe);
   AddNetworkTools(top,probeBar);
   var data=Grid([-1,-1,-1,-1],[30,36,34]);data.BackColor=Color.White;Place(left,data,0,3);data.Margin=new Padding(0,S(8),0,0);
   stats=new Label[4];statLabels=new Label[4];string[] titles=["负载端电压","总压降","回路电流","路径损耗"];
   for(int i=0;i<4;i++){
    var l=statLabels[i]=Lab(titles[i],0,28,false,9,Sub);l.Padding=new Padding(S(10),0,0,0);Place(data,l,i,0);
    var v=stats[i]=Lab("—",0,38,true,13,i==0?Teal:Ink);v.Padding=l.Padding;Place(data,v,i,1);
   }
   summary=Lab("",0,34,false,9,Teal);summary.Padding=new Padding(S(10),0,0,0);Place(data,summary,0,2);data.SetColumnSpan(summary,4);
   var side=Grid([-1],[-1,62]);side.BackColor=Color.White;Place(root,side,1,0);
   var form=Vertical(12);Place(side,form,0,0);
   var r=Row(46);r.Width=S(296);
   r.Controls.AddRange([Lab("电源回路",162,34,true,12),Btn("按网络选点",112,ChoosePair)]);
   form.Controls.Add(r);
   points=new Button[4];loop=CheckBoxFor("计入回流    负载地 → 电源地",true,294);
   for(int k=0;k<4;k++){
    int i=k;
    if(k==0)form.Controls.Add(Lab("  供电     电源正端 → 负载正端",288,30,false,9,Sub));
    if(k==2){loop.Margin=new Padding(S(6),S(8),0,0);form.Controls.Add(loop);}
    var pt=points[k]=Btn("",239,()=>ChoosePoint(i),false,37);pt.TextAlign=ContentAlignment.MiddleLeft;pt.AutoEllipsis=true;
    var row=Row(43);row.Width=S(303);row.Padding=Padding.Empty;
    row.Controls.AddRange([pt,Btn("点选",50,()=>Arm(i),false,37)]);form.Controls.Add(row);
   }
   form.Controls.Add(Lab("  输入与负载",300,40,true,10));
   volts=Input("");mode=Combo(124,"恒流","恒阻","恒功率","芯片负载");load=Input("");extra=Input("");
   form.Controls.Add(Fields(149,("电源电压 V",volts),("负载模型",mode)));
   var loadFields=Fields(149,("负载电流 A",load),("附加串阻 mΩ",extra));modelLabel=(Label)loadFields.Controls[0].Controls[1];form.Controls.Add(loadFields);
   multiButton=Btn("",292,Branches);rangeButton=Btn("",292,()=>EditRange(null));
   deviceButton=Btn("芯片负载",292,EditDevice);
   foreach(var t in new[]{multiButton,deviceButton,Btn("图层、铜厚和网格",292,Stackup),rangeButton}){
    t.Margin=new Padding(S(5),S(6),0,0);form.Controls.Add(t);
   }
   var footer=Row(62);footer.Padding=new Padding(S(13),S(10),0,0);Place(side,footer,0,1);
   runButton=Btn("运行直流分析",208,async()=>{try{if(b.preview){Run(b.mismatchedDrill||host.names.Length==0?"browse":"append");return;}await Solve(false);}catch(Exception ex){Error(ex.Message);}},true,42);
   refineButton=Btn("细化复算",94,async()=>{try{await Solve(true);}catch(Exception ex){Error(ex.Message);}},false,42);footer.Controls.AddRange([runButton,refineButton]);
   loop.CheckedChanged+=(_,_)=>{if(changing)return;cfg.loop=loop.Checked;cfg.branches=[];ClearResult();};
   mode.SelectedIndexChanged+=(_,_)=>{
    if(changing)return;
    if(mode.SelectedIndex==3){changing=true;mode.SelectedIndex=cfg.mode=="current"?0:cfg.mode=="resistor"?1:2;changing=false;Guard(EditDevice);return;}
    if(cfg.mode=="current")cfg.amps=Num(load.Text,cfg.amps);
    cfg.device=null;cfg.mode=Mode();cfg.branches=[];
    var v=Num(volts.Text,5);
    load.Text=(cfg.mode=="current"?cfg.amps:cfg.mode=="resistor"?v/Math.Max(.000001,cfg.amps):v*cfg.amps).ToString("G8");
    ClearResult();
   };
   foreach(var v in new[]{volts,load,extra})v.TextChanged+=(_,_)=>{if(!changing)ClearResult();};
   return root;
  }
  string Mode()=>mode.SelectedIndex switch{1=>"resistor",2=>"power",3=>"device",_=>"current"};
  void ResetPower(){
   volts.Text=cfg.voltage.ToString();mode.SelectedIndex=cfg.mode=="current"?0:cfg.mode=="resistor"?1:cfg.mode=="device"?3:2;
   load.Text=(cfg.mode=="current"?cfg.amps:cfg.load).ToString();
   extra.Text=cfg.extra.ToString();loop.Checked=cfg.loop;pick=-1;
   stage.SelectedIndex=0;map.SelectedIndex=0;
   Options(layer,b.layers.Select(f=>f.name),cfg.a?.layer??state.layers.FirstOrDefault());
   boardView.Fit();RenderResults();
  }
  void ReadValues(){
   cfg.voltage=Must(volts.Text);cfg.mode=Mode();cfg.extra=Must(extra.Text);
   if(cfg.mode=="current")cfg.amps=Must(load.Text);else cfg.load=Must(load.Text);
   cfg.loop=loop.Checked;
  }
  async Task Solve(bool refine){
   if(host.busy)return;
   ReadValues();pick=-1;
   if(refine&&answer!=null){
    if(cfg.pitch*.8<.005)throw new Exception("最小步长为 0.005 mm。");
    baseline=answer.totalR;cfg.pitch=Math.Round(cfg.pitch*.8,6);
   }
   else baseline=0;
   ClearResult();
   await Post(new{op=refine?"refine":"solve",config=cfg,state.layers,revision=host.revision});
  }
  void ClearResult(){
   host.result=null;state.comparison="";
   if(host.wave!=null){host.wave=null;DrawWave();}
   if(map.SelectedIndex!=0)map.SelectedIndex=0;
   RenderResults();
  }
  void UpdateLayer(){
   if(b==null||changing)return;
   var p=stage.SelectedIndex==1?answer?.ground:answer?.supply;
   if(map.SelectedIndex>0&&p!=null){
    Options(layer,p.maps.Select(t=>t.name),layer.Text);
   }else Options(layer,b.layers.Select(f=>f.name),layer.Text);
   boardView.RefreshImage();NetStatus();
  }
  void RenderResults(){
   var contacts=Contacts();
   for(int i=0;i<4;i++){
    var a=contacts[i];var bt=points[i];
    bt.Text="  "+"ABCD"[i]+"     "+(a==null?"选择引脚":a.label+"      "+a.net);
    bt.Parent.Enabled=i<2||cfg.loop;
    bt.BackColor=pick==i?Pale:Color.White;bt.ForeColor=i<2?Color.FromArgb(132,83,15):Color.FromArgb(23,91,138);
   }
   deviceButton.Text="芯片负载    ·    "+(cfg.device?.name??"开关 / LDO / DC-DC");
   modelLabel.Text=cfg.mode=="device"?"输出负载电流 A":cfg.mode=="current"?"负载电流 A":cfg.mode=="power"?"负载功率 W":"负载电阻 Ω";
   multiButton.Text=cfg.branches.Length==0?"多负载    ·    添加同网负载":"多负载    ·    "+(cfg.branches.Length+1)+" 路";
   multiButton.Enabled=cfg.mode=="current";
   var g=state.range;
   rangeButton.Text="工作电压    ·    "+(g.confirmed?$"{g.min} – {g.max} V":"待确认");
   var r=answer;var active=r!=null;
   runButton.Text=b.preview?(b.mismatchedDrill||host.names.Length==0?"重新打开原始工程":"追加同版光绘和钻孔"):"运行直流分析";
   runButton.Enabled=state.layers.Length>0||b.preview;
   stage.Visible=stage.Enabled=active&&r.ground!=null;map.Visible=map.Enabled=refineButton.Enabled=active;focusButton.Visible=active;
   if(!stage.Enabled)stage.SelectedIndex=0;
   bool many=r?.readings.Count>0;
   statLabels[0].Text=many?"主负载电压":cfg.mode=="device"?"芯片输入电压":"负载端电压";statLabels[1].Text=many?"主负载压降":"总压降";statLabels[2].Text=many?"总电流":"回路电流";statLabels[3].Text=many?"总路径损耗":"路径损耗";
   string[] values=active?[$"{r.delivered:F4} V",$"{r.drop*1000:0.###} mV",$"{r.amps:G5} A",$"{r.totalW*1000:0.###} mW"]:["—","—","—","—"];
   for(int i=0;i<4;i++)stats[i].Text=values[i];
   if(active){
    if(baseline>0){state.comparison=$"细化后等效电阻变化 {(r.totalR/baseline-1)*100:+0.00;-0.00;0.00}%";baseline=0;}
    string outcome=!g.confirmed?"工作范围未确认":r.delivered>=g.min&&r.delivered<=g.max?"电压在设定窗口内":"电压超出设定窗口";
    summary.Text=$"{outcome}    ·    {r.totalR*1000:0.###} mΩ    ·    {cfg.pitch} mm    "+state.comparison;
    summary.ForeColor=g.confirmed&&!(r.delivered>=g.min&&r.delivered<=g.max)?Rust:Teal;
    if(r.device!=null){
     var w=r.device.work;
     summary.Text=cfg.device.name+"    "+(w.vout==null?"":$"输出 {w.vout:F4} V    损耗 {w.loss*1e3:F2} mW    ")+Devices.Description(w,g)+"    "+state.comparison;
     if(!w.valid)summary.ForeColor=Rust;
     if(r.device.corners.Any(p=>!p.valid||g.confirmed&&(p.vin<g.min||p.vin>g.max))){summary.Text+="    ·    对比工况超限，见报告";summary.ForeColor=Rust;}
    }
    hint=r.status+"   "+string.Join("  ",r.supply.notes.Concat(r.ground?.notes??[]).Distinct().Take(2))+"   详见结果报告。";
    if(map.SelectedIndex==0)map.SelectedIndex=1;
   }else{
    summary.ForeColor=b.mismatchedDrill?Rust:Sub;summary.Text=b.mismatchedDrill?"钻孔与板文件不符。请先单独打开原始 BRD。":b.preview?"仅预览位置与图形。完整同版铜层可用于压降计算。":state.layers.Length==0?"还缺铜层，请追加同版 Gerber。":cfg.loop?"使用 A → B 供电与 C → D 回流。请核对电流及叠层。":"仅计算供电段，回流假设为零电阻。";
   }
   NetStatus();
   boardView.RefreshImage();
   if(rangeHint!=null)RangeText();
  }
  void Arm(int index){
   pick=pick==index?-1:index;if(pick>=0)activeNet="";map.SelectedIndex=0;
   var t=Contacts()[index];if(t!=null&&layer.Items.Contains(t.layer))layer.SelectedItem=t.layer;
   boardView.Cursor=pick>=0?Cursors.Cross:Cursors.Hand;RenderResults();
  }
  void SetOne(int k,Contact c){
   var prior=Contacts()[k];
   if(k is 1 or 2&&(prior==null||c.label!=prior.label||c.layer!=prior.layer||c.x!=prior.x||c.y!=prior.y)){state.range=new();ClearDevice();}
   cfg.branches=[];
   switch(k){case 0:cfg.a=c;break;case 1:cfg.b=c;break;case 2:cfg.c=c;break;case 3:cfg.d=c;break;}
   layer.SelectedItem=c.layer;pick=-1;ClearResult();
  }
  void SetContacts(Pair pair,bool update=true){
   cfg.a=pair.a.Point(cfg.radius);cfg.b=pair.b.Point(cfg.radius);cfg.c=pair.c?.Point(cfg.radius);cfg.d=pair.d?.Point(cfg.radius);cfg.loop=cfg.d!=null;cfg.branches=[];
   state.range=new();
   if(!update)return;
   ClearDevice();loop.Checked=cfg.loop;pick=-1;layer.SelectedItem=cfg.a.layer;ClearResult();boardView.Fit();
  }
  void ChoosePair(){
   var pairs=Pairs();
   if(pairs.Count==0)throw new Exception("未找到候选供电路径。请逐个选择引脚或在板图上点选。没有铜层时，可在器件网络中计算分压。");
   using var dlg=Dialog("选择候选供电路径",760,490);
   var table=Table(("供电",180),("网络",120),("回流",180),("地",100));
   foreach(var p in pairs)table.Rows.Add(p.a.id+" → "+p.b.id,p.b.t.net,p.d==null?"仅供电":p.c.id+" → "+p.d.id,p.d?.t.net);
   for(int n=0;n<pairs.Count;n++)table.Rows[n].Tag=pairs[n];
   void Choose(){if(table.CurrentRow?.Tag is Pair p){SetContacts(p);dlg.Close();}}
   table.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Choose();};
   var foot=Row(50);foot.Dock=DockStyle.Bottom;foot.Controls.AddRange([Btn("使用所选路径",155,Choose,true),Lab("候选来自同名网络，请核实源端、负载及回流。",424)]);
   dlg.Controls.AddRange([table,foot]);dlg.ShowDialog(host);
  }
  void ChoosePoint(int index){
   using var dlg=Dialog("选择端点 "+"ABCD"[index],730,540);
   var search=Input("",240);search.PlaceholderText="搜索位号、网络、引脚";
   var other=Contacts()[index^1];
   var filter=CheckBoxFor("仅显示同网端点",other!=null&&!Floating(other.net),161);
   var row=Row(48);row.Controls.AddRange([search,filter,Btn("在板图点选",126,()=>{dlg.Close();pick=-1;Arm(index);})]);
   var table=Table(("引脚",102),("网络",158),("名称",120),("图层",97),("坐标 mm",142));
   var choices=Placed().ToList();
   void Populate(){
    table.Rows.Clear();
    foreach(var p in choices.Where(p=>(!filter.Checked||p.t.net==other?.net)&&p.ToString().Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Take(3000)){
     table.Rows[table.Rows.Add(p.id,p.t.net,p.t.name,p.t.layer,$"{p.t.x:0.###}, {p.t.y:0.###}")].Tag=p;
    }
   }
   search.TextChanged+=(_,_)=>Populate();filter.CheckedChanged+=(_,_)=>Populate();
   void Choose(){if(table.CurrentRow?.Tag is Pin p){SetOne(index,p.Point(cfg.radius));dlg.Close();}}
   table.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Choose();};
   var foot=Row(48);foot.Dock=DockStyle.Bottom;foot.Controls.AddRange([Btn("确定引脚",120,Choose,true),Lab("仅列出选中铜层上有坐标的前 3000 个匹配引脚。",430)]);
   dlg.Controls.AddRange([table,foot,row]);Populate();dlg.ShowDialog(host);
  }
 }
}

