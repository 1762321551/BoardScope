using static BoardScope.Files;
namespace BoardScope;

// Re-evaluate the same geometry and operating point at three more grid origins.
// Preserve both the baseline and the displayed maps.
internal static class Sensitivity{
 public static string Budget(RunResult result,WindowSpec g){
  if(g?.confirmed!=true||g.min==null||result.inputs==null)return "";
  double allow=(result.inputs.voltage-g.min.Value)*1000;
  if(allow<=0)return "电源本身已没有正向压降余量。请核对电源下偏及芯片工作下限。";
  string res=result.readings.Count==0&&result.amps>0?$"按当前 {result.amps:G5} A 折算，整条路径的电阻预算 {allow/result.amps:F3} mΩ，含附加串阻。":"多负载时仅对主负载评估压降。";
  return $"由输入电压到工作下限允许压降 {allow:F3} mV，当前已用 {result.drop*1e5/allow:F1}%。"+res+"只检查下限，不代表载流能力。";
 }
 public static async Task<string> Run(Board cut,Scenario config,RunResult reference,int[] cancel,Action<string> status){
  if(reference==null||reference.totalR<=0)throw new Exception("请先求解基准工况。");
  var s=JsonSerializer.Deserialize<Scenario>(Pack(config),Json);
  double x=s.ox,y=s.oy;
  double Shift(double a)=>a>0?a-.5:a+.5;
  string Line(RunResult p)=>$"{p.drop*1000:F3} mV，{p.totalW*1000:F3} mW，等效电阻 {(p.totalR/reference.totalR-1)*100:+0.00;-0.00;0.00}%";
  var lines=new List<string>{$"网格复核   ·   {s.pitch:G5} mm    ·    基准偏移 ({x:G4}, {y:G4}) 格", "原位置　"+Line(reference)};
  double low=reference.drop,high=reference.drop,variation=0;
  int k=0,failed=0;
  foreach(var (label,dx,dy) in new[]{("X 半格",Shift(x),y),("Y 半格",x,Shift(y)),("双向半格",Shift(x),Shift(y))}){
   status?.Invoke($"网格复核  {++k} / 3     {label}，请稍候…");
   if(cancel[0]!=0)throw new OperationCanceledException();
   s.ox=dx;s.oy=dy;
   try{
    var sample=await Task.Run(()=>Power.Solve(cut,s,cancel,false));
    low=Math.Min(low,sample.drop);high=Math.Max(high,sample.drop);
    variation=Math.Max(variation,Math.Abs(sample.totalR/reference.totalR-1));
    lines.Add($"{label}　"+Line(sample));
   }catch(Exception ex)when(cancel[0]==0&&ex is not OperationCanceledException and not OutOfMemoryException){
    failed++;lines.Add(label+"　复核未完成。"+ex.Message);
   }
   if(cancel[0]!=0)throw new OperationCanceledException();
  }
  lines.Add(failed>0?"部分偏移无法完成。请复核接触点、最窄间隙和回路连通性。":
   $"四个位置的{(reference.readings.Count>0?"主负载":"回路")}压降范围 {low*1000:F3} – {high*1000:F3} mV，等效电阻相对原位置最大变化 {variation*100:F2}%。");
  lines.Add("仅反映网格位置影响。请同时细化步长，核对实际铜厚、叠层与接触条件。热图仍为原位置。");
  return string.Join("\n",lines);
 }
}
