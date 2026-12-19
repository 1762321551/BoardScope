using static BoardScope.Files;
namespace BoardScope;
public class Excitation{
 public double vin=5,series=19,cap=22,esr=20,ind=10,rise=100,step=500,end=1200,slew=5,idle=.1,load=2;
 public string sub="",ports="";
}
public class Wave{
 public double[] us=[],v=[],amps=[],outV=[];
 public string error="",deck="";
}
static class Spice{
 public static string Library(){
  string cli=Exe("kicad-cli.exe");
  string[] candidates=[Environment.GetEnvironmentVariable("BOARDSCOPE_NGSPICE"),cli==""?"":Path.Combine(Path.GetDirectoryName(cli),"ngspice.dll")];
  return candidates.FirstOrDefault(v=>!string.IsNullOrWhiteSpace(v)&&Path.IsPathFullyQualified(v)&&File.Exists(v))??"";
 }
 // Only a self-contained electrical subcircuit is accepted. No control language or file references.
 static string[] Subcircuit(Excitation e,out string instance){
  instance="";if(string.IsNullOrWhiteSpace(e.sub))return [];
  if(e.sub.Length>120000)throw new Exception("模型超过 120 kB。请使用独立的小信号子电路。");
  var lines=new List<string>();
  foreach(string r in e.sub.Replace("\r","").Split('\n')){
   string s=r.Trim();if(s.Length==0||s.StartsWith('*'))continue;
   if(s.Length>1000||!Regex.IsMatch(s,@"^[a-zA-Z0-9_ \t.+\-(),=]+$"))throw new Exception("模型含不支持的字符，仅读取独立的基础 SPICE 子电路。");
   if(s.StartsWith('+')&&lines.Count>0)lines[^1]+=" "+s[1..];
   else lines.Add(s);
  }
  if(lines.Count<3||lines.Count>1200||!Regex.IsMatch(lines[0],@"(?i)^\.subckt\s+[a-z]\w*(?:\s+\w+){2,20}$")||!Regex.IsMatch(lines[^1],@"(?i)^\.ends(?:\s+\w+)?$"))throw new Exception("请输入单个 .SUBCKT 到 .ENDS，支持 2 至 20 个端口。");
  var header=Regex.Split(lines[0],@"\s+");
  var pins=Regex.Split(e.ports.Trim().ToLowerInvariant(),@"[ ,，\t]+");
  if(pins.Length!=header.Length-2||!pins.Contains("vin")||!pins.Contains("0")||pins.Any(p=>p is not ("vin" or "0" or "out")))throw new Exception("请按 .SUBCKT 脚位顺序填 vin、0 或 out，每个脚位一个值，必须含 vin 与 0。");
  foreach(string line in lines.Skip(1).SkipLast(1)){
   if(!Regex.IsMatch(line,@"(?i)^(?:[rcldqmjefghvis]\w*\s+\S+\s+\S+\s+.+|\.model\s+\w+\s+(?:d|nmos|pmos|npn|pnp|njf|pjf|sw)\b.*)$")||Regex.IsMatch(line,@"(?i)\b(file|pwlfile|include|control|shell|code_model|xspice|external|lib|rawfile)\b"))
    throw new Exception("仅支持基础 RLC、独立源、线性受控源、二极管、三极管、MOS、开关和对应 .MODEL。请移除控制语句、子调用、表达式和文件引用。");
  }
  instance="XDEVICE "+string.Join(" ",pins)+" "+header[1];
  return lines.ToArray();
 }
 public static string[] Deck(Excitation e){
  void Test(bool ok,string reason){if(!ok)throw new Exception(reason);}
  Test(e.vin is >=.0001 and <=2000&&e.series is >=.0001 and <=1000000,"请检查电压和路径电阻。");
  Test(e.ind is >=0 and <=1e7&&e.cap is >=.00001 and <=1e8&&e.esr is >=.0001 and <=1e6,"请检查路径电感、输入电容与 ESR（需大于零）。");
  Test(e.end>0&&e.end<=10000000&&e.rise>=e.end/1e6&&e.step>e.rise&&e.slew>=e.end/1e6&&e.step+e.slew<e.end,"时间需满足上电完成 < 跳变开始 < 跳变结束 < 仿真结束。各边沿至少为总时间的百万分之一。");
  Test(e.load is >=0 and <=1e5&&e.idle is >=0 and <=1e5,"负载电流超出范围。");
  var sub=Subcircuit(e,out string inst);bool output=inst.Contains(" out ");
  var list=new List<string>{"BoardScope DC rail transient", ".options method=gear reltol=1e-5",
   $"VMAIN src 0 PWL(0 0 {e.rise}u {e.vin})",
   $"RPATH src {(e.ind==0?"vin":"mid")} {e.series*1e-3:G15}"};
  if(e.ind>0)list.Add($"LPATH mid vin {e.ind}n");
  list.Add($"RESR vin cap {e.esr*1e-3:G15}");
  list.Add($"CIN cap 0 {e.cap}u");
  if(inst.Length>0){list.AddRange(sub);list.Add(inst);}
  if(output)list.Add("RLEAK out 0 1e10");
  list.Add($"ILOAD {(output?"out":"vin")} 0 PWL(0 0 {e.rise}u {e.idle} {e.step}u {e.idle} {e.step+e.slew}u {e.load})");
  list.Add(".save v(vin) i(vmain)"+(output?" v(out)":""));
  list.Add($".tran {e.end/2200:G12}u {e.end}u 0 {e.end/2200:G12}u");
  list.Add(".end");return list.ToArray();
 }
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Print(IntPtr s,int id,IntPtr user);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Exit(int code,byte immediate,byte quit,int id,IntPtr user);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Init(Print print,IntPtr stat,Exit exit,IntPtr data,IntPtr vec,IntPtr bg,IntPtr user);

 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Circuit(IntPtr lines);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Command([MarshalAs(UnmanagedType.LPStr)]string cmd);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate IntPtr Query([MarshalAs(UnmanagedType.LPStr)]string key);
 [StructLayout(LayoutKind.Sequential)]struct Vector{public IntPtr name; public int type;public short flags;public IntPtr real,complex;public int length;}
 static Wave Evaluate(Excitation e){
  var deck=Deck(e);var lib=NativeLibrary.Load(Library());var log=new StringBuilder();
  T Func<T>(string name)where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(lib,name));
  bool exited=false;
  Print print=(s,_,_)=>{string m=Marshal.PtrToStringAnsi(s);if(log.Length<2500&&m?.StartsWith("stderr")==true)log.AppendLine(m);return 0;};
  Exit exit=(_,_,_,_,_)=>{exited=true;return 0;};
  
  if(Func<Init>("ngSpice_Init")(print,0,exit,0,0,0,0)!=0)throw new Exception("ngspice 初始化失败。");
  var lines=deck.Select(Marshal.StringToHGlobalAnsi).Append(IntPtr.Zero).ToArray();var ptr=Marshal.AllocHGlobal(lines.Length*IntPtr.Size);
  try{
   Marshal.Copy(lines,0,ptr,lines.Length);
   if(Func<Circuit>("ngSpice_Circ")(ptr)!=0||exited||Func<Command>("ngSpice_Command")("run")!=0||exited)throw new Exception("ngspice 无法求解。"+log);
   double[] Read(string key,double factor=1){
    var addr=Func<Query>("ngGet_Vec_Info")(key);
    if(addr==0)throw new Exception("未返回 "+key+"，请检查模型与节点。"+log);
    var v=Marshal.PtrToStructure<Vector>(addr);
    if(v.real==0||v.length<2||v.length>200000)throw new Exception("瞬态仿真未收敛或采样过多，请调整模型。");
    var data=new double[v.length];Marshal.Copy(v.real,data,0,v.length);
    for(int k=0;k<data.Length;k++)data[k]*=factor;
    return data;
   }
   var wave=new Wave{deck=string.Join("\r\n",deck),us=Read("time",1e6),v=Read("vin"),amps=Read("vmain#branch",-1)};
   if(deck.Any(x=>x.StartsWith(".save")&&x.Contains("v(out)")))wave.outV=Read("out");
   if(wave.us[^1]<e.end*.999999||wave.us.Length!=wave.v.Length||wave.us.Length!=wave.amps.Length||wave.outV.Length>0&&wave.outV.Length!=wave.us.Length||Regex.IsMatch(log.ToString(),"(?i)error|failed|aborted|unrecognized|ignored|unknown parameter"))throw new Exception("瞬态结果不完整，检查模型、步长和端口。"+log);
   return wave;
  }finally{Marshal.FreeHGlobal(ptr);foreach(var l in lines)if(l!=0)Marshal.FreeHGlobal(l);GC.KeepAlive(print);GC.KeepAlive(exit);}
 }
 public static void Save(Wave wave,string dst){
  using var zip=new ZipArchive(File.Create(dst),ZipArchiveMode.Create);
  using(var net=new StreamWriter(zip.CreateEntry("rail.cir").Open(),Encoding.ASCII))net.Write(wave.deck);
  using var data=new StreamWriter(zip.CreateEntry("wave.csv").Open(),new UTF8Encoding(true));
  data.WriteLine("time_us,VIN_V,source_A"+(wave.outV.Length>0?",OUT_V":""));
  for(int i=0;i<wave.us.Length;i++)data.WriteLine($"{wave.us[i]},{wave.v[i]},{wave.amps[i]}"+(wave.outV.Length>0?$",{wave.outV[i]}":""));
 }
 public static int Worker(){
  using var stdout=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true};
  try{
   using var reader=new StreamReader(Console.OpenStandardInput(),Encoding.UTF8);
   var e=JsonSerializer.Deserialize<Excitation>(reader.ReadToEnd(),Json);
   Environment.CurrentDirectory=Program.work;
   stdout.WriteLine(Pack(Evaluate(e)));return 0;
  }catch(Exception ex){stdout.WriteLine(Pack(new Wave{error=ex.Message}));return 1;}
 }
 public static async Task<Wave> Run(Excitation e,CancellationToken token){
  if(Library()=="")throw new Exception("未找到 ngspice.dll，请安装 KiCad 或配置 BOARDSCOPE_NGSPICE。");
  Deck(e);
  var start=new ProcessStartInfo(Environment.ProcessPath,"--transient-worker"){WorkingDirectory=Program.work,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8,StandardInputEncoding=new UTF8Encoding(false)};
  start.Environment["HOME"]=Program.work;start.Environment["USERPROFILE"]=Program.work;
  using var p=Process.Start(start);var output=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
  using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(30000);
  try{
   await p.StandardInput.WriteAsync(Pack(e).AsMemory(),timeout.Token);p.StandardInput.Close();
   await p.WaitForExitAsync(timeout.Token);
   var last=(await output).Split('\n').LastOrDefault(t=>t.StartsWith("{"));
   if(last==null)throw new Exception("ngspice 进程未返回结果，请核对模型和本机运行库。");
   var wave=JsonSerializer.Deserialize<Wave>(last,Json);
   if(wave.error!="")throw new Exception(wave.error);
   return wave;
  }catch(OperationCanceledException){throw new Exception("仿真已取消或超过 30 秒。");}
  finally{if(!p.HasExited)try{p.Kill(true);}catch{}}
 }
}
