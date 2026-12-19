using static BoardScope.Files;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;


namespace BoardScope;
public sealed partial class Shell:Form{
 WebView2 web=new(){Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(240,244,247)};
 string[] names=[]; Board board; RunResult result;int[] cancel=[0];CancellationTokenSource stop=new();
 bool busy=false,closing=false,selfCheck;string[] args;int revision=0;
 public int code=0;
 Wave wave;
 public Shell(string[] argv){
  args=argv;Text="BoardScope 0.9.2   /   PCB 电源分析";StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size((int)(930*DeviceDpi/96.0),(int)(580*DeviceDpi/96.0));Size=new Size((int)(1450*DeviceDpi/96.0),(int)(940*DeviceDpi/96.0));
  var size=Screen.PrimaryScreen.WorkingArea.Size;
  if(size.Width<Width+50||size.Height<Height+40)WindowState=FormWindowState.Maximized;
  Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath);
  selfCheck=args.Contains("--self-check");
  if(selfCheck){Opacity=0;ShowInTaskbar=false;WindowState=FormWindowState.Normal;ClientSize=new Size(1440,912);}
  Controls.Add(web);
  Shown+=async(_,_)=>await Begin();
  FormClosing+=(_,e)=>{closing=true;Cancel();};
 }
 void Cancel(){if(cancel.Length>0)Volatile.Write(ref cancel[0],1);stop.Cancel();}
 static string Resource(string file){
  var assembly=typeof(Shell).Assembly;
  var key=assembly.GetManifestResourceNames().Single(n=>n.EndsWith(".wwwroot."+file,StringComparison.Ordinal));
  using var s=assembly.GetManifestResourceStream(key);using var r=new StreamReader(s);return r.ReadToEnd();
 }
 public static string Html()=>Resource("index.html").Replace("/*THEME*/",Resource("style.css")).Replace("/*LOGIC*/",Resource("client.js").Replace("/*WAVE*/",Resource("wave.js")+"\n"+Resource("network.js")+"\n"+Resource("branches.js")));
 async Task Begin(){
  if(args.FirstOrDefault()!="--web"){
   await LaunchNative();return;
  }
  _=CheckStartup();
  try{
   string basePath=Path.Combine(Program.work,"wv");
   string browserFlags="--disable-gpu --disable-background-networking --disable-features=msEdgeSidebarV2,msEdgeShoppingAssistant";
   var env=await CoreWebView2Environment.CreateAsync(null,basePath,new CoreWebView2EnvironmentOptions(browserFlags));
   if(closing||startingNative)return;
   web.CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=basePath,IsInPrivateModeEnabled=true,AdditionalBrowserArguments=browserFlags};
   await web.EnsureCoreWebView2Async(env);
   if(closing||startingNative)return;
   var core=web.CoreWebView2;
   core.ProcessFailed+=(_,e)=>{
    if(e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)
     RequestNative();
   };
   core.NavigationCompleted+=(_,e)=>{if(!e.IsSuccess)RequestNative();};
   try{Program.browser=Process.GetProcessById((int)core.BrowserProcessId);}catch{}
   core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultScriptDialogsEnabled=false;core.Settings.IsStatusBarEnabled=false;
   core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;core.Settings.IsBuiltInErrorPageEnabled=false;
   core.NewWindowRequested+=(_,e)=>e.Handled=true;
   core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
   core.NavigationStarting+=(_,e)=>{if(e.Uri!="about:blank"&&!e.Uri.StartsWith("data:text/html",StringComparison.Ordinal))e.Cancel=true;};
   core.WebMessageReceived+=async(_,e)=>{
    if(e.Source!="about:blank"||closing||desktop!=null)return;
    try{
     using var j=JsonDocument.Parse(e.WebMessageAsJson);
     await Receive(j.RootElement.Clone());
    }catch(Exception ex){Send("error",new{message=ex.Message});}
   };
   core.NavigateToString(Html());
   if(selfCheck)_=CheckInstallation();
  }catch(Exception e){Log(e.Message);RequestNative();}
 }
 void Log(string msg)=>Debug.WriteLine(msg);
 void Fail(Exception ex){
  code=1;
  
  if(!selfCheck)MessageBox.Show(this,"窗口启动失败。\n"+ex.Message,"BoardScope",MessageBoxButtons.OK,MessageBoxIcon.Warning);
  Close();
 }
 void Send(string type,object data){
  if(closing||IsDisposed)return;
  if(desktop!=null){desktop.Message(type,data);return;}
  if(startingNative||web.CoreWebView2==null){RequestNative();return;}
  try{web.CoreWebView2.PostWebMessageAsJson(Pack(new{type,data}));}
  catch(InvalidOperationException){RequestNative();}
  catch(COMException){RequestNative();}
 }
 void Status(string msg){Send("busy",new{msg});}
 string[] Browse(string kind){
  if(kind=="folder"){
   using var d=new FolderBrowserDialog{Description="选择一块板的工程或制造文件目录",UseDescriptionForTitle=true};
   return d.ShowDialog(this)==DialogResult.OK?[d.SelectedPath]:[];
  }
  using var dlg=new OpenFileDialog{Title=kind=="manual"?"选择器件技术手册":kind=="session"?"打开 BoardScope 快照":"选择一块板，可按 Ctrl 多选同版工程、网表和制造文件",Multiselect=kind!="session",CheckFileExists=true,RestoreDirectory=true};
  dlg.Filter=kind switch{
   "manual"=>"技术手册 PDF|*.pdf",
   "session"=>"BoardScope 快照|*.bscope",
   _=>"工程与制造文件|*.PrjPcb;*.PcbDoc;*.SchDoc;*.opj;*.dsn;*.brd;*.kicad_pro;*.kicad_pcb;*.kicad_sch;*.net;*.xml;*.dat;*.zip;*.gbr;*.art;*.gtl;*.gbl;*.g1;*.g2;*.g3;*.g4;*.drl;*.xln;*.xlsx;*.csv;*.tsv;*.pos;*.txt;*.bscope|主工程|*.PrjPcb;*.opj;*.kicad_pro|PCB 与原理图|*.PcbDoc;*.SchDoc;*.brd;*.dsn;*.kicad_sch;*.kicad_pcb|制造包和光绘|*.zip;*.gbr;*.art;*.gtl;*.gbl;*.g*;*.xln;*.drl;*.tap;*.txt|网表与 BOM|*.net;*.xml;*.dat;*.xlsx;*.csv;*.tsv;*.pos|所有文件|*.*"};
  return dlg.ShowDialog(this)==DialogResult.OK?dlg.FileNames:[];
 }
 string SaveAs(string ext,string label,string suffix){
  using var dlg=new SaveFileDialog{Filter=label+"|*."+ext,DefaultExt=ext,AddExtension=true,OverwritePrompt=true,RestoreDirectory=true,
   FileName=string.Concat(board.title.Split(Path.GetInvalidFileNameChars()))+"_"+suffix+"."+ext};
  if(dlg.ShowDialog(this)!=DialogResult.OK)return null;
  if(!Path.GetExtension(dlg.FileName).Equals("."+ext,StringComparison.OrdinalIgnoreCase))throw new Exception("请保留文件扩展名 ."+ext);
  if(names.Contains(dlg.FileName,StringComparer.OrdinalIgnoreCase)||File.Exists(dlg.FileName)&&board.sources.Contains(Path.GetFileName(dlg.FileName),StringComparer.OrdinalIgnoreCase))throw new Exception("请选择其他文件名，避免覆盖输入文件。");
  return dlg.FileName;
 }
 async Task ImportFiles(string[] selected,bool append=false){
  if(selected.Length==0)return;
  if(selected.All(f=>Ext(f)==".pdf")){await AddManual(selected);return;}
  if(selected.Any(f=>Ext(f)==".pdf"))throw new Exception("请先导入工程，再单独添加 PDF。");
  if(append&&names.Length==0)throw new Exception("请先打开原工程文件。快照和示例不能追加，请多选原始文件一起打开。");
  if(append)selected=names.Concat(selected).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  Status("正在读取工程副本，整理器件、网络与铜层…");
  JsonElement? state=null;Board next;
  if(selected.Length==1&&Ext(selected[0])==".bscope"){
   var snap=await Task.Run(()=>Reports.Open(selected[0]));next=snap.board;state=snap.state;selected=[];
  }else next=await Task.Run(()=>Import.Load(selected));
  names=selected;
  Replace(next,state);
 }
 void Replace(Board next,JsonElement? state=null){
  board=next;revision++;result=null;wave=null;Manuals.library.Clear();
  Text="BoardScope 0.9.2   /   "+next.title;
  Send("board",new{board,revision,state,append=names.Length>0});
 }
 async Task AddManual(string[] files){
  if(files.Length>10)throw new Exception("请每批最多添加 10 份手册。");
  var loaded=new List<Manual>();
  foreach(var file in files){
   Status("本地解析 "+Path.GetFileName(file)+" …");
   loaded.Add(await Task.Run(()=>Manuals.Load(file,board)));
  }
  Send("manuals",loaded);
 }
 async Task Receive(JsonElement e){
  string op=e.GetProperty("op").GetString();
  if(op=="cancel"){Cancel();return;}
  if(op=="probe"){
   if(busy||result==null)return;
   var part=e.GetProperty("stage").GetString()=="ground"?result.ground:result.supply;
   if(part==null)return;
   int l=Array.IndexOf(part.layerNames,e.GetProperty("layer").GetString());
   int x=(int)Math.Floor((e.GetProperty("x").GetDouble()-part.box[0])/part.pitch);
   int y=(int)Math.Floor((part.box[3]-e.GetProperty("y").GetDouble())/part.pitch);
   int id=(l*part.h+y)*part.w+x;
   if(l<0||x<0||x>=part.w||y<0||y>=part.h||part.volts[id]<0){Send("reading",new{valid=false});return;}
   Send("reading",new{valid=true,mv=Math.Max(0,(part.mapR-part.volts[id])*1000*result.amps),density=part.density[id],watts=part.loss[id]*1e3*result.amps*result.amps/(part.pitch*part.pitch)});
   return;
  }
  if(op=="diagnostic"){Log("JS "+e.GetProperty("message").GetString());return;}
  if(busy){Send("wait",new{message="请等待当前操作完成，或取消计算。"});return;}
  busy=true;cancel=[0];stop.Dispose();stop=new();
  try{
   switch(op){
    case "ready":
     if(desktop!=null||webReady)break;
     webReady=true;
     Send("tools",new{kicad=Exe("kicad-cli.exe")!="",cadence=Exe("extracta.exe")!="",spice=Spice.Library()!=""});
     names=[];Replace(Demo.Board());
     if(args.Length>0&&args.Where(p=>p!="--web").All(p=>Directory.Exists(p)||File.Exists(p)))await ImportFiles(args.Where(p=>p!="--web").Select(Path.GetFullPath).ToArray());
     break;
    case "demo":names=[];Replace(Demo.Board());break;
    case "browse":case "append":case "folder":case "session":case "manual":await ImportFiles(Browse(op),op=="append");break;
    case "solve":case "refine":case "meshCheck":{
     if(board==null)throw new Exception("请先导入工程。");
     if(e.GetProperty("revision").GetInt32()!=revision)throw new Exception("工程已变化，请重新选点。");
     var cfg=e.GetProperty("config").Deserialize<Scenario>(Json);
     var selected=e.GetProperty("layers").EnumerateArray().Select(v=>v.GetString()).ToArray();
     var choice=board.layers.Where(l=>selected.Contains(l.name)&&l.role is "copper" or "unknown").ToArray();
     if(choice.Length==0)throw new Exception("请在图层设置中确认铜层用途。");
     var cut=new Board{box=board.box,items=board.items,holes=board.holes,notes=board.notes};
     foreach(var n in selected.Distinct()){
      var film=choice.FirstOrDefault(f=>f.name==n);
      if(film==null)continue;
      cut.layers.Add(new Film{name=n,side=film.side,role="copper",trusted=film.trusted,shapes=film.shapes,minWidth=film.minWidth});
     }
     if(op=="meshCheck"){
      if(result==null||Pack(result.inputs)!=Pack(cfg))throw new Exception("当前参数已变更，请先重新运行直流分析。");
      string comparison=await Sensitivity.Run(cut,cfg,result,cancel,text=>Status(text));
      if(cancel[0]!=0)throw new OperationCanceledException();
      result.sensitivity=comparison;Send("meshDone",new{});break;
     }
     Status(op=="solve"?"C++ 求解中，正在检查连通性和电流守恒…":"使用更小的网格复算…");
     var ans=await Task.Run(()=>Power.Solve(cut,cfg,cancel));
     if(cancel[0]!=0)throw new Exception("已取消计算。");
     result=ans;
     Send("result",new{result,revision,refined=op=="refine"});break;
    }
    case "transient":{
     Status("ngspice 求解负载阶跃响应…");
     var input=e.GetProperty("input").Deserialize<Excitation>(Json);
     wave=await Spice.Run(input,stop.Token);Send("wave",wave);break;
    }
    case "waveExport":{
     if(wave==null)throw new Exception("请先运行瞬态分析。");
     var dst=SaveAs("zip","波形与网表 ZIP","瞬态波形");if(dst==null)return;
     Spice.Save(wave,dst);Send("saved",new{file=Path.GetFileName(dst)});break;
    }
    case "search":{
     var m=Manuals.Get(e.GetProperty("id").GetString());var q=e.GetProperty("q").GetString();
     var hits=await Task.Run(()=>Manuals.Search(m,q));Send("hits",new{id=m.id,hits});break;
    }
    case "page":{
     var m=Manuals.Get(e.GetProperty("id").GetString());int page=e.GetProperty("page").GetInt32();
     var image=await Task.Run(()=>Manuals.Image(m,page));
     Send("page",new{id=m.id,page,image,text=m.text[page-1]});break;
    }
    case "ask":{
     var a=e.GetProperty("ask").Deserialize<Ask>(Json);
     if(a==null||a.provider is not ("openai" or "chat"))throw new Exception("不支持该接口类型。");
     var m=Manuals.Get(a.doc);
     if(a.pages.Length is <1 or >6||a.pages.Any(p=>p<1||p>m.pages))throw new Exception("请选择 1 至 6 页。");
     var dest=a.provider=="openai"?"https://api.openai.com/v1/responses":a.url;
     if(!Uri.TryCreate(dest,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Query!=""||uri.UserInfo!=""||uri.Fragment!=""||dest.Any(char.IsControl))throw new Exception("请填写可信的完整 HTTPS 接口地址，不要在地址中填 Key。");
     int size=a.pages.Sum(i=>m.text[i-1].Length);
     if(MessageBox.Show(this,$"目的地  {uri.Authority}\n接口  {uri.AbsolutePath}\n模型  {a.model}\n器件  {a.component}  {a.pin}\n手册  {m.file}\n物理页  {string.Join(", ",a.pages)}\n内容  {size} 字符"+(a.images?"，附所选页图像":"，仅文字")+"\n\n会将上述选页内容、目标器件及引脚、分析指令发送到该服务。不会发送整块板。API Key 用于本次认证，可能产生费用。仅向你信任且有权共享资料的服务发送。","确认发送给 AI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){a.key="";return;}
     Status("等待 AI 提取手册证据…");
     var evidence=await Task.Run(()=>Manuals.Request(a,stop.Token));Send("evidence",new{evidence,id=m.id});break;
    }
    case "export":{
     var kind=e.GetProperty("kind").GetString();var state=e.GetProperty("state").Clone();
     var (ext,label,suffix)=kind switch{"bom"=>("csv","器件与引脚 CSV","器件表"),"net"=>("csv","网络 CSV","网络表"),"session"=>("bscope","工程快照","快照"),"grid"=>("zip","求解网格 ZIP","电位与损耗"),"report"=>("html","离线结果报告","电源分析"),_=>throw new Exception("未知导出类型。")};
     var path=SaveAs(ext,label,suffix);if(path==null)return;
     Status("正在保存 "+label);
     var current=e.TryGetProperty("current",out var cur)&&cur.ValueKind==JsonValueKind.True?result:null;
     await Task.Run(()=>Reports.Save(path,kind,board,current,state));
     Send("saved",new{file=Path.GetFileName(path)});break;
    }
   }
  }finally{busy=false;Send("idle",new{});}
 }
 async Task CheckInstallation(){
  try{
   for(int i=0;i<180;i++){
    await Task.Delay(140);
    if(startingNative||closing)return;
    string state=await web.CoreWebView2.ExecuteScriptAsync("(()=>{if(!document.querySelector('#projectName')?.textContent)return 0;if(document.querySelector('dialog').open)return -1;if(!window.checkStarted){window.checkStarted=true;document.querySelector('#solve').click()}return document.querySelector('#heroValue')?.textContent.includes('4.9620')?1:0})()");
    if(state=="-1"){code=2;Close();return;}
    if(state=="1"){
     var manual=await Task.Run(()=>Manuals.SelfCheck());
     code=manual?0:3;Close();return;
    }
   }
   code=4;Close();
  }catch{RequestNative();}
 }
}
