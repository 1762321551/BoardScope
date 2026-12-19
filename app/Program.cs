global using System.Text;
global using System.Text.Json;
global using System.Text.RegularExpressions;
global using System.Globalization;
global using System.Runtime.InteropServices;
global using System.Diagnostics;
global using System.Reflection;
global using System.IO.Compression;
global using System.Text.Json.Serialization;


namespace BoardScope;
static class Program {


 public static string work;
 public static Process browser;
 [STAThread] public static int Main(string[] args){
 try{
 Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
 CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
 Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
 Application.EnableVisualStyles();
 work=Directory.CreateTempSubdirectory("BoardScope-").FullName;
 if(args.Length==1&&args[0]=="--transient-worker"){var dir=Environment.CurrentDirectory;try{return Spice.Worker();}finally{Environment.CurrentDirectory=dir;}}
#if TEST
 if(args.Length>=2&&args[0]=="--test"){Verification.Run(args[1]);return 0;}
 if(args.Length>=4&&args[0]=="--solve"){
  var b=JsonSerializer.Deserialize<Board>(Files.Text(args[1]),Files.Json);
  var scenario=JsonSerializer.Deserialize<Scenario>(Files.Text(args[2]),Files.Json);
  var answer=Power.Solve(b,scenario,new int[1],args.Length<5);
  File.WriteAllText(args[3],Files.Pack(answer));return 0;
 }
 if(args.Length>=3&&args[0]=="--inspect"){
  var board=Import.Load(args.Skip(2).Select(Path.GetFullPath).ToArray());
  File.WriteAllText(args[1],Files.Pack(board));return 0;
 }
 if(args.Length==2&&args[0]=="--demo"){File.WriteAllText(args[1],Files.Pack(Demo.Board()));return 0;}
#endif
 using var f=new Shell(args);
 Application.Run(f);return f.code;
 }catch(Exception e){
#if TEST
 File.WriteAllText("probe-fail.txt",e.ToString());
#else
 MessageBox.Show(e.Message,"BoardScope",MessageBoxButtons.OK,MessageBoxIcon.Error);
#endif
 return 1;}
 finally{
 if(browser!=null){try{browser.WaitForExit(3200);browser.Dispose();}catch{}}
 if(work!=null&&Path.GetFileName(work).StartsWith("BoardScope-")&&Path.GetDirectoryName(work)==Path.TrimEndingDirectorySeparator(Path.GetTempPath())){
  for(int i=0;i<16;i++)try{if(Directory.Exists(work))Directory.Delete(work,true);break;}catch{Thread.Sleep(100);}
 }
 }
 }
}
