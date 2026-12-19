namespace BoardScope;

// The output load is specified by the user. All voltages refer to the local return pad.
// DC/DC efficiency is total stage efficiency, so Iq must not be added a second time.
public class Device {
 public string kind="switch",source="";
 public double output=3.3,efficiency=90,on=50,bias=0,headroom=.3,ambient=25;
 public double? imax,theta,tj;
 public double tolerance=0,hot=85;
 public string name=>kind switch{"switch"=>"负载开关","ldo"=>"LDO 线性稳压器","converter"=>"DC/DC 恒效率模型",_=>"未知"};
}
public class DevicePoint {
 public string label="",issue="";
 public double sourceV,temp;
 public double? vin,amps,vout,loss,efficiency,junction,margin,pathW;
 public bool valid=>issue=="";
}
public class DeviceResult {
 public DevicePoint work;
 public List<DevicePoint> corners=new();
 public string note="",parameters="";
}
static class Devices{
 public static void Validate(Scenario cfg){
  if(cfg.device==null||cfg.device.kind is not ("switch" or "ldo" or "converter"))throw new Exception("请选择芯片负载模型。");
  Device d=cfg.device;
  if(cfg.branches?.Length>0)throw new Exception("当前芯片模型只支持单一负载。");
  if(cfg.load is <.000001 or >100000)throw new Exception("芯片输出电流应大于零。");
  if(string.IsNullOrWhiteSpace(d.source)||d.source.Length>600)throw new Exception("请注明模型参数来源或标注为假设。");
  if(d.bias is <0 or >100000||d.on is <0 or >1000000||d.headroom is <0 or >1000||d.efficiency is <=0 or >100||d.output is <=0 or >2000)throw new Exception("请检查导通电阻、偏置电流、输出电压、压差和效率。");
  if(d.imax is <=0 or >100000||d.theta is <=0 or >5000||d.tj is <-60 or >600||d.ambient is <-100 or >300)throw new Exception("请检查额定电流、热阻、环境温度和结温限制。");
  if(d.tolerance is <0 or >50||d.hot is <-60 or >200)throw new Exception("输入容差范围为 0 至 50%，对比铜温为 −60 至 200 ℃。");
  if(d.theta==null&&d.tj!=null)throw new Exception("计算结温需提供匹配板况的 θJA。");
 }
 static DevicePoint Point(Scenario s,double r,string name,double voltage,double temp){
  var d=s.device;bool conv=d.kind=="converter",sw=d.kind=="switch";
  var p=new DevicePoint{label=name,sourceV=voltage,temp=temp};
  var issues=new List<string>();
  var path=(r-s.extra*.001)*(1+.00393*(temp-20))/(1+.00393*(s.temp-20))+s.extra*.001;
  double power=d.output*s.load*100/d.efficiency;
  if(conv&&voltage*voltage<=4*path*power){p.issue="已达到或超过路径最大可传输功率";return p;}
  double i=conv?2*power/(voltage+Math.Sqrt(voltage*voltage-4*path*power)):s.load+d.bias*.001;
  double vin=voltage-path*i;
  if(!double.IsFinite(i)||vin<=0){p.issue="路径压降过大，无法维持正电压";return p;}
  p.amps=i;p.vin=vin;p.pathW=i*i*path;
  if(d.imax.HasValue&&s.load>d.imax.Value)issues.Add("输出电流超出设定上限");
  double output=sw?vin-d.on*.001*s.load:d.output;
  if(!conv&&!sw){
   p.margin=vin-d.output-d.headroom;
   if(p.margin<0)issues.Add("LDO 压差不足，无法保证稳压");
  }
  if(output<=0)issues.Add("开关导通压降过大");
  if(issues.Count==0){
   p.vout=output;double loss=i*vin-s.load*output;
   if(loss<-1e-7||!double.IsFinite(loss))throw new Exception("器件参数未通过能量检查。");
   p.loss=Math.Max(0,loss);p.efficiency=100*output*s.load/(vin*i);
   if(d.theta!=null&&!conv){
    p.junction=d.ambient+d.theta*p.loss;
    if(d.tj!=null&&p.junction>d.tj)issues.Add("估计结温超出设定上限");
   }
  }
  p.issue=string.Join("；",issues);return p;
 }
 public static DeviceResult Evaluate(Scenario cfg,double totalR){
  Validate(cfg);
  var d=cfg.device;
  var r=new DeviceResult{work=Point(cfg,totalR,"标称",cfg.voltage,cfg.temp)};
  string known=d.kind switch{
   "switch"=>$"导通电阻 {d.on} mΩ，静态电流 {d.bias} mA",
   "ldo"=>$"目标输出 {d.output} V，所需最小压差 {d.headroom} V，接地电流 {d.bias} mA",
   _=>$"目标输出 {d.output} V，整级效率 {d.efficiency}%（含静态损耗）"
  };
  r.parameters=$"{d.name}，负载 {cfg.load} A，{known}。"+(d.imax==null?"未设输出电流上限。":$"连续输出电流上限 {d.imax} A。");
  if(d.kind!="converter"&&d.theta!=null)r.parameters+=$"环境 {d.ambient} ℃，θJA {d.theta} ℃/W。"+(d.tj==null?"未设结温上限。":$"结温上限 {d.tj} ℃。");
  r.note="只估算稳态导通工况。"+(d.kind=="converter"?"假定能维持目标输出，未核对占空比、拓扑、开关限流和环路。损耗指整个转换级，不分配到单颗芯片。":"未模拟使能、保护动作、参数随温度变化或过载后的工作点。热阻只在对应测试板及散热条件下适用。")+"对比工况只改变电源电压与铜温，附加串阻固定。各项限制需依据具体型号和使用条件核实。";
  if(r.work.amps==null)throw new Exception("芯片模型无法求解。"+r.work.issue);
  foreach(double t in new[]{cfg.temp,d.hot}.Distinct()){
   foreach(double k in new[]{1-d.tolerance*.01,1d,1+d.tolerance*.01}.Distinct()){
    if(t==cfg.temp&&k==1)continue;
    r.corners.Add(Point(cfg,totalR,(k==1?"标称电源":k<1?"电源下偏":"电源上偏")+(t!=cfg.temp?" · 对比铜温":""),cfg.voltage*k,t));
   }
  }
  return r;
 }
 public static string Description(DevicePoint p,WindowSpec g){
  var list=new List<string>();
  if(!p.valid)list.Add(p.issue);
  if(p.vin.HasValue){
   if(g?.confirmed!=true)list.Add("输入范围待核对");
   else if(p.vin<g.min||p.vin>g.max)list.Add("输入电压超出设定窗口");
  }
  return list.Count>0?string.Join("，",list):"所设条件未超限";
 }
}
