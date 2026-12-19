using static BoardScope.Files;
namespace BoardScope;

public sealed partial class Shell {
 Desktop desktop;
 bool webReady,startingNative;
 async Task CheckStartup(){
  await Task.Delay(8000);
  if(!webReady&&!closing&&!IsDisposed)RequestNative();
 }
 void RequestNative(){
  if(startingNative||closing||IsDisposed||!IsHandleCreated)return;
  startingNative=true;
  BeginInvoke(new Action(async()=>await LaunchNative()));
 }
 async Task LaunchNative(){
  if(closing||desktop!=null)return;
  startingNative=true;
  try{
   Log("Native desktop");
   Controls.Remove(web);
   try{web.Dispose();}catch{}
   desktop=new Desktop(this);
   Controls.Add(desktop);
   if(board==null)Replace(Demo.Board());
   else desktop.Attach(null);
   if(!selfCheck){
    var files=args.Where(a=>a!="--native"&&a!="--web").ToArray();
    if(files.Length!=0&&files.All(p=>Directory.Exists(p)||File.Exists(p))){
     try{await ImportFiles(files.Select(Path.GetFullPath).ToArray());}
     catch(Exception e){desktop.Error(e.Message);}
     finally{desktop.Message("idle",null);}
    }
   }
   if(selfCheck){
    await Task.Delay(260);
    await desktop.Check();
    if(!Manuals.SelfCheck())throw new Exception("PDFium");
    Log("PASS");code=0;Close();
   }
  }catch(Exception e){Fail(e);}
 }
 // Share the import, simulation, confirmation and export paths with the WebView host.
 sealed partial class Desktop:UserControl {
  readonly Shell host;
  Board b=>host.board;
  RunResult answer=>host.result;
  Scenario cfg=>state.config;
  UiState state=new();
  string hint="";bool changing;
  static Color Ink=Color.FromArgb(22,50,69),Sub=Color.FromArgb(82,106,124),Teal=Color.FromArgb(0,112,99),Pale=Color.FromArgb(227,245,241),Bg=Color.FromArgb(241,245,247),Line=Color.FromArgb(216,228,233),Rust=Color.FromArgb(167,71,23);
  int S(double n)=>(int)Math.Round(n*host.DeviceDpi/96d);
  Padding Pad(int n)=>new(S(n));
  Font F(float n=9,bool bold=false)=>new("Microsoft YaHei UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);
  Panel content,header;
  Label project,status;Button cancelButton;
  Button[] tabs;
  Control[] pages;
  int page;
  Label Lab(string caption="",int width=0,int height=32,bool bold=false,float size=9,Color? color=null){
   return new Label{Text=caption,Size=new Size(S(width),S(height)),ForeColor=color??Ink,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,Font=F(size,bold),Margin=Padding.Empty,UseMnemonic=false};
  }
  Button Btn(string text,int width,Action click,bool primary=false,int h=34){
   var bt=new Button{Text=text,Size=new Size(S(width),S(h)),FlatStyle=FlatStyle.Flat,ForeColor=primary?Color.White:Teal,BackColor=primary?Teal:Color.White,Font=F(9,true),Cursor=Cursors.Hand,UseMnemonic=false,Margin=new Padding(S(3),0,S(3),0),TabStop=true};
   bt.FlatAppearance.BorderSize=primary?0:1;bt.FlatAppearance.BorderColor=Line;
   bt.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(0,91,82):Pale;
   bt.Click+=(_,_)=>Guard(click);
   return bt;
  }
  void Guard(Action f){try{f();}catch(Exception ex){Error(ex.Message);}}
  public void Error(string msg){
   host.Log("Native error: "+msg);Hint(msg,true);
   if(!host.selfCheck&&!host.closing)MessageBox.Show(host,msg,"BoardScope",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }
  TextBox Input(object value,int w=116)=>new(){Text=value?.ToString()??"",Width=S(w),Font=F(10),ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(S(4))};
  ComboBox Combo(int w=140,params string[] options){
   var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=S(w),DropDownWidth=S(Math.Max(w,210)),Font=F(9),ForeColor=Ink,IntegralHeight=false,DropDownHeight=S(280),Margin=new Padding(S(3),S(4),S(3),0)};
   Options(c,options);return c;
  }
  static void Options(ComboBox c,IEnumerable<string> opts,string pick=null){
   c.BeginUpdate();c.Items.Clear();c.Items.AddRange(opts.Cast<object>().ToArray());
   c.SelectedIndex=pick!=null&&c.Items.Contains(pick)?c.Items.IndexOf(pick):c.Items.Count==0?-1:0;c.EndUpdate();
  }
  CheckBox CheckBoxFor(string text,bool value,int width=140)=>new(){Text=text,Checked=value,Width=S(width),Height=S(32),Margin=Padding.Empty,ForeColor=Ink,AutoEllipsis=true};
  Panel PanelOf(Color color,int p=0)=>new(){BackColor=color,Padding=Pad(p),Margin=Padding.Empty};
  FlowLayoutPanel Row(int height=44)=>new(){Dock=DockStyle.Top,Height=S(height),WrapContents=false,Padding=new Padding(S(6),S((height-34)/2),0,0),BackColor=Color.White,Margin=Padding.Empty,AutoScroll=false};
  Panel Column(int width,int pad=12)=>new(){Dock=DockStyle.Right,Width=S(width),BackColor=Color.White,Padding=Pad(pad),Margin=Padding.Empty};
  Panel Stack(params Control[] children){
   var p=PanelOf(Color.White);p.Dock=DockStyle.Fill;
   for(int i=children.Length-1;i>=0;i--){children[i].Dock=i==children.Length-1?DockStyle.Fill:DockStyle.Top;p.Controls.Add(children[i]);}
   return p;
  }
  TableLayoutPanel Grid(int[] cols,int[] rows,int gap=0){
   var t=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=Padding.Empty,ColumnCount=cols.Length,RowCount=rows.Length,BackColor=Bg,CellBorderStyle=TableLayoutPanelCellBorderStyle.None};
   foreach(int col in cols)t.ColumnStyles.Add(new ColumnStyle(col>0?SizeType.Absolute:SizeType.Percent,col>0?S(col):Math.Abs(col)));
   foreach(int row in rows)t.RowStyles.Add(new RowStyle(row>0?SizeType.Absolute:SizeType.Percent,row>0?S(row):Math.Abs(row)));
   t.CellPaint+=(_,e)=>{if(gap>0)e.Graphics.FillRectangle(SystemBrushes.Control,e.CellBounds);};
   return t;
  }
  void Place(TableLayoutPanel grid,Control item,int x,int y,int edge=0){
   item.Dock=DockStyle.Fill;item.Margin=Pad(edge);grid.Controls.Add(item,x,y);
  }
  DataGridView Table(params (string,int)[] fields){
   var t=new DataGridView{Dock=DockStyle.Fill,Margin=Padding.Empty,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,MultiSelect=false,ReadOnly=true,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeight=S(36),ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,BorderStyle=BorderStyle.None,BackgroundColor=Color.White,GridColor=Line,EnableHeadersVisualStyles=false,CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,SelectionMode=DataGridViewSelectionMode.FullRowSelect,ClipboardCopyMode=DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText};
   t.RowTemplate.Height=S(33);
   t.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Bg,ForeColor=Sub,SelectionBackColor=Bg,SelectionForeColor=Sub,Padding=new Padding(S(5),0,0,0),Font=F(9,true)};
   t.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.White,ForeColor=Ink,SelectionBackColor=Pale,SelectionForeColor=Teal,Padding=new Padding(S(5),0,0,0)};
   foreach(var (title,width) in fields)t.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=title,FillWeight=width,MinimumWidth=S(Math.Min(width,120)),SortMode=DataGridViewColumnSortMode.Automatic});
   return t;
  }
  Form Dialog(string title,int width,int height){
   var area=Screen.FromControl(host).WorkingArea;
   return new Form{Text=title+"   /   BoardScope",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(Math.Min(area.Width-S(48),S(width)),Math.Min(area.Height-S(64),S(height))),ShowInTaskbar=false,MinimizeBox=false,MaximizeBox=false,Font=Font,BackColor=Color.White,Padding=Pad(16),Icon=host.Icon,MinimumSize=new Size(Math.Min(area.Width-S(40),S(Math.Min(470,width))),S(Math.Min(380,height)))};
  }
  public Desktop(Shell owner){
   host=owner;Dock=DockStyle.Fill;Font=F();ForeColor=Ink;BackColor=Bg;
   SuspendLayout();
   var baseGrid=Grid([-1],[64,48,-1,36]);Controls.Add(baseGrid);
   header=PanelOf(Color.White,0);Place(baseGrid,header,0,0);
   var brand=Lab("BoardScope",167,60,true,13,Ink);brand.Padding=new Padding(S(48),0,0,0);brand.Dock=DockStyle.Left;
   brand.Paint+=(_,e)=>{if(host.Icon!=null)e.Graphics.DrawIcon(host.Icon,new Rectangle(S(13),S(17),S(30),S(30)));};
   var tools=Row(64);tools.Dock=DockStyle.Right;tools.Width=S(264);
   var menu=new ContextMenuStrip{Font=F(10)};
   void Option(string text,Action action)=>menu.Items.Add(text,null,(_,_)=>Guard(action));
   Option("追加同版网表或制造文件",()=>Run("append"));Option("打开单板目录",()=>Run("folder"));Option("打开快照",()=>Run("session"));Option("载入教学板",()=>Run("demo"));Option("查看导入信息",Overview);
   menu.Items.Add(new ToolStripSeparator());
   Option("快速上手",Help);
   Option("使用说明",()=>{var file=Path.Combine(AppContext.BaseDirectory,"使用说明.md");if(File.Exists(file))Process.Start(new ProcessStartInfo("notepad.exe"){ArgumentList={file},UseShellExecute=false});else Overview();});
   var more=Btn("更多",58,()=>{});more.Click+=(_,_)=>menu.Show(more,new Point(0,more.Height));
   tools.Controls.AddRange([Btn("保存",64,()=>Export("session")),Btn("打开工程",103,()=>Run("browse"),true),more]);
   var nav=Grid([-1,-1,-1,-1,-1],[-1]);nav.BackColor=Color.White;
   tabs=new[]{"电源分析","器件网络","芯片手册","瞬态波形","结果报告"}.Select((title,k)=>Btn(title,92,()=>SelectPage(k))).ToArray();
   for(int k=0;k<tabs.Length;k++){Place(nav,tabs[k],k,0);tabs[k].FlatAppearance.BorderSize=0;tabs[k].Margin=new Padding(0,S(10),0,S(10));}
   header.Controls.AddRange([nav,tools,brand]);
   var sub=PanelOf(Bg);Place(baseGrid,sub,0,1);
   project=Lab("",0,42,true,10);project.Dock=DockStyle.Fill;project.Padding=new Padding(S(16),0,0,0);
   var help=Btn("使用帮助",92,Help);help.Dock=DockStyle.Right;help.FlatAppearance.BorderSize=0;help.BackColor=Bg;
   var info=Btn("导入信息",106,Overview);info.Dock=DockStyle.Right;info.FlatAppearance.BorderSize=0;info.BackColor=Bg;
   sub.Controls.AddRange([project,info,help]);
   content=PanelOf(Bg);content.Padding=new Padding(S(12),0,S(12),0);Place(baseGrid,content,0,2);
   var bottom=PanelOf(Bg);Place(baseGrid,bottom,0,3);
   status=Lab("",0,32,false,9,Sub);status.Dock=DockStyle.Fill;status.Padding=new Padding(S(16),0,0,0);
   cancelButton=Btn("取消计算",116,()=>host.Cancel());cancelButton.Dock=DockStyle.Right;cancelButton.Visible=false;
   bottom.Controls.AddRange([status,cancelButton]);
   pages=[PowerPanel(),PartsPanel(),ManualPanel(),WavePanel(),ReportPanel()];
   foreach(var p in pages){p.Dock=DockStyle.Fill;p.Visible=false;content.Controls.Add(p);}
   AllowDrop=true;
   DragEnter+=(_,e)=>{if(!host.busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
   DragDrop+=async(_,e)=>{
    if(host.busy||e.Data.GetData(DataFormats.FileDrop) is not string[] paths)return;
    await OpenUser(paths);
   };
   ResumeLayout(true);
  }
  async Task OpenUser(string[] files){
   if(host.busy||host.closing)return;
   host.busy=true;
   try{await host.ImportFiles(files);}catch(Exception ex){Error(ex.Message);}finally{host.busy=false;Message("idle",null);}
  }
  void Help(){
   using var dlg=Dialog("快速上手",655,532);
   var form=Vertical(4);
   void Line(string text,int h,bool title=false){
    var lab=Lab(text,580,h,title,title?11:9.5f,title?Teal:Ink);lab.AutoEllipsis=false;form.Controls.Add(lab);
   }
   Line("01    先跑一次教学板",34,true);
   Line("点右下角「运行直流分析」。5 V、2 A 示例应得到约 4.9620 V。\n左上方切换供电、回流和热图，滚轮缩放，鼠标悬停查看读数。",54);
   Line("02    打开工程，核对器件",34,true);
   Line("勾选「网名」直接看板图。单击高亮，F3 切层，Esc 清除。\n按 Ctrl+F 查找网络、位号或引脚，双击引脚跳到板图。",54);
   Line("03    选对电源和地",34,true);
   Line("A 是电源正端，B 是芯片输入，C 是芯片地，D 是电源地。\n点「按网络选点」，或点「点选」后在板图上选择焊盘。",54);
   Line("04    设定工况，查看余量",34,true);
   Line("确认铜厚、网格和负载。芯片手册可离线提取工作电压。核对后，\n到「结果报告」查看供电余量。真实芯片功能仍需厂商模型及实测。",58);
   var controls=Row(54);controls.Width=S(590);
   controls.Controls.AddRange([Btn("载入教学板",132,()=>{dlg.Close();Run("demo");},true),Btn("继续当前工程",145,()=>dlg.Close())]);
   form.Controls.Add(controls);dlg.Controls.Add(form);dlg.ShowDialog(host);
  }
  void SelectPage(int k){
   for(int i=0;i<pages.Length;i++){
    pages[i].Visible=i==k;tabs[i].BackColor=i==k?Pale:Color.White;tabs[i].ForeColor=i==k?Teal:Sub;
   }
   page=k;pages[k].BringToFront();
   if(k==4)RenderReport();
  }
  void Hint(string text,bool error=false){status.Text=text;status.ForeColor=error?Rust:Sub;}
  void SetBusy(bool value){
   header.Enabled=content.Enabled=!value;cancelButton.Visible=value;
   if(!value)Hint(hint);
  }
  void Overview(){
   using var dialog=Dialog("导入信息",740,544);
   var text=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,Font=F(10),BackColor=Color.White,ForeColor=Ink};
   var lines=new List<string>{b.title+"    "+b.type,b.info,$"{b.items.Count} 个器件   {b.holes.Count} 个圆孔   {b.holes.Count(h=>h.plated)} 个金属化孔","","导入提醒"};
   lines.AddRange(b.notes.DefaultIfEmpty("无额外提醒。请核对版本和叠层。").Select(n=>"•  "+n));
   lines.AddRange(["","图层与光绘"]);
   string Role(Film f)=>f.role switch{"copper"=>"铜层","outline"=>"板框","preview"=>"仅预览","unknown"=>"待确认",_=>"辅助层"};
   lines.AddRange(b.layers.Select(l=>$"{l.name}     {Role(l)}    {l.shapes.Count} 图元    {(l.trusted||l.role=="preview"?"":"有未解析指令")}"));
   lines.AddRange(["","数据来源"]);lines.AddRange(b.sources);
   lines.AddRange(["","运行环境","BoardScope 0.9.2     Windows 原生界面     C++ 直流求解器","KiCad  "+(Exe("kicad-cli.exe")==""?"未找到":"已找到")+"      Cadence Extracta  "+(Exe("extracta.exe")==""?"未找到":"已找到")+"      ngspice  "+(Spice.Library()==""?"未找到":"已找到")]);
   text.Text=string.Join("\r\n",lines);text.Select(0,0);
   dialog.Controls.Add(text);dialog.ShowDialog(host);
  }
  public void Attach(UiState restored){
   changing=true;
   try{
    state=restored??new UiState{layers=b.layers.Where(l=>l.role=="copper").Select(l=>l.name).ToArray()};
    if(restored==null){
     cfg.multi=state.layers.Length>1&&b.holes.Any(h=>h.plated);
     if(b.designCopper?.Count>0)cfg.copper=new(b.designCopper);
    }
    pins=b.items.SelectMany(p=>p.pins.Select(t=>new Pin(p,t))).ToList();
    activeNet="";network=new NetIndex(b);
    if(b.demo&&restored==null){
     var pair=Pairs().First();SetContacts(pair,false);
     state.range=new WindowSpec{target="U1.1 VIN",min=4.75,max=5.25,source="教学假设",condition="示例负载",confirmed=true};
    }
    project.Text=$"{b.title}      {b.type}    /    {b.items.Count} 个器件    ·    {network.nets.Count} 个网络    ·    {state.layers.Length} 个铜层";
    if(b.preview)project.Text=$"{b.title}   /   布局预览   ·   {b.items.Count} 个器件   ·   {b.layers.Count(l=>l.role=="preview")} 个预览层";
    hint=b.demo?"教学板已选好 A → B 供电与 C → D 回流。点「运行直流分析」查看结果，或在「更多」打开其他示例。":b.notes.FirstOrDefault()??"导入完成。请核对板层、引脚、条件和手册版本。";
    host.result=null;host.wave=null;state.comparison="";
    ResetPower();ResetParts();ResetManual();ResetWave();RenderReport();
    SelectPage(state.layers.Length>0||b.preview?0:1);Hint(hint);
   }finally{changing=false;}
  }
  async Task Post(object request){
   if(host.closing||host.busy)return;
   try{await host.Receive(JsonSerializer.SerializeToElement(request,Json));}
   catch(Exception e){if(host.selfCheck)throw;Error(e.Message);}
  }
  async void Run(string operation){await Post(new{op=operation});}
  async void Export(string kind){
   try{if(kind=="session")ReadValues();await Post(new{op="export",kind,current=answer!=null,state});}catch(Exception e){Error(e.Message);}
  }
  public void Message(string type,object data){
   JsonElement Body()=>JsonSerializer.SerializeToElement(data,Json);
   switch(type){
    case "board":
     var value=data.GetType().GetProperty("state")?.GetValue(data);
     Attach(value is JsonElement el?el.Deserialize<UiState>(Json):null);break;
    case "busy":SetBusy(true);Hint(Body().GetProperty("msg").GetString());break;
    case "result":RenderResults();break;
    case "meshDone":hint="网格复核完成，基准结果保持不变。";RenderReport();break;
    case "manuals":ReceiveManual((List<Manual>)data);break;
    case "evidence":Evidence(Body().GetProperty("evidence").Deserialize<Limits>(Json));break;
    case "wave":DrawWave();break;
    case "saved":hint="已保存 "+Body().GetProperty("file").GetString();break;
    case "idle":SetBusy(false);break;
    case "error":case "wait":Error(Body().GetProperty("message").GetString());break;
   }
  }
  public async Task Check(){
   void Assert(bool ok,string name){if(!ok)throw new Exception("Native check: "+name);}
   Assert(cfg.b?.label=="U1.1"&&cfg.c?.label=="U1.2"&&cfg.loop,"demo points");
   await Solve(false);Assert(Math.Abs(answer.delivered-4.96196639)<1e-6,"demo power");
  }
 }
}
