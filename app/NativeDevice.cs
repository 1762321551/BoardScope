using static BoardScope.Files;
namespace BoardScope;
public sealed partial class Shell {
 sealed partial class Desktop {
  Button deviceButton;
  void EditDevice(){
   if(cfg.branches.Length!=0)throw new Exception("请先在多负载界面移除附加负载。芯片模型使用一个负载端。");
   if(cfg.b==null)throw new Exception("请先在电源回路中选择负载端 B。");
   using var dlg=Dialog("芯片负载与工作条件",685,684);
   var panel=Vertical();
   var prev=cfg.device??new Device{source=b.demo?"教学假设":"",tolerance=5};
   var kind=Combo(290,"负载开关","LDO 线性稳压器","DC/DC 恒效率");
   kind.SelectedIndex=prev.kind=="switch"?0:prev.kind=="ldo"?1:2;
   var current=Input(cfg.mode=="device"||cfg.mode=="current"?load.Text:cfg.amps.ToString());
   var output=Input(prev.output);var bias=Input(prev.bias);var ron=Input(prev.on);var headroom=Input(prev.headroom);var eta=Input(prev.efficiency);
   var imax=Input(prev.imax);var temp=Input(prev.ambient);var theta=Input(prev.theta);var tj=Input(prev.tj);
   var tol=Input(prev.tolerance);var hot=Input(prev.hot);var source=Input(prev.source);
   source.PlaceholderText="型号、手册页、测试条件或手动假设";
   var p=pins.FirstOrDefault(v=>v.id==cfg.b.label);
   panel.Controls.Add(Lab("  主负载 "+cfg.b.label+"     "+(p==null?"":First(p.part.mpn,p.part.value,p.part.device)),605,38,true,11,Teal));
   panel.Controls.Add(Fields(300,("芯片模型",kind),("输出负载电流 A",current)));
   panel.Controls.Add(Fields(200,("导通电阻 mΩ",ron),("目标输出 V",output),("最小压差 V",headroom)));
   panel.Controls.Add(Fields(200,("静态或接地电流 mA",bias),("整级效率 %",eta),("连续输出上限 A · 可选",imax)));
   panel.Controls.Add(Fields(200,("环境温度 ℃",temp),("θJA ℃/W · 可选",theta),("结温上限 ℃ · 可选",tj)));
   panel.Controls.Add(Fields(300,("输入电压容差 ±%",tol),("对比铜温 ℃",hot)));
   panel.Controls.Add(Fields(600,("参数来源 · 默认值仅供试算",source)));
   var note=Lab("",596,74,false,9,Sub);panel.Controls.Add(note);
   void Update(){
    int k=kind.SelectedIndex;
    ron.Enabled=k==0;headroom.Enabled=k==1;eta.Enabled=k==2;
    temp.Enabled=theta.Enabled=tj.Enabled=bias.Enabled=k!=2;output.Enabled=k!=0;
    note.Text=k==2?"  按整级效率反推输入电流和总损耗，已包含静态功耗。\n  未求开关纹波、控制环路、占空比和单颗芯片的结温。":"  热估计使用环境温度与 θJA，受实际散热条件影响。未建模保护动作。\n  报告比较标称及电源偏差、铜温变化下的工作点。";
   }
   kind.SelectedIndexChanged+=(_,_)=>Update();Update();
   void Apply(){
    string name=kind.SelectedIndex==0?"switch":kind.SelectedIndex==1?"ldo":"converter";
    double? Opt(TextBox t)=>string.IsNullOrWhiteSpace(t.Text)||!t.Enabled?null:Must(t.Text);
    double Value(TextBox t,double fallback)=>t.Enabled?Must(t.Text):fallback;
    var d=new Device{kind=name,source=source.Text.Trim(),output=Value(output,3.3),efficiency=Value(eta,90),on=Value(ron,0),headroom=Value(headroom,0),bias=Value(bias,0),imax=Opt(imax),ambient=Value(temp,25),theta=Opt(theta),tj=Opt(tj),hot=Must(hot.Text),tolerance=Must(tol.Text)};
    double i=Must(current.Text);
    Devices.Validate(new Scenario{mode="device",device=d,load=i});
    changing=true;
    try{cfg.device=d;cfg.mode="device";cfg.load=i;mode.SelectedIndex=3;load.Text=i.ToString();}finally{changing=false;}
    ClearResult();dlg.Close();
   }
   var end=Row(56);end.Width=S(602);end.Controls.AddRange([Btn("应用芯片模型",148,Apply,true),Btn("返回恒流模型",152,()=>{mode.SelectedIndex=0;dlg.Close();})]);
   panel.Controls.Add(end);dlg.Controls.Add(panel);dlg.ShowDialog(host);
  }
  void ClearDevice(){
   cfg.device=null;
   if(cfg.mode=="device"){cfg.mode="current";mode.SelectedIndex=0;load.Text=cfg.amps.ToString();}
  }
  void ReportDevice(Action<string,bool,Color?> output){
   if(answer.device==null)return;
   var eval=answer.device;
   output("芯片负载与供电余量",true,Teal);
   output(eval.parameters+"  来源  "+cfg.device.source,false,Ink);
   foreach(var p in new[]{eval.work}.Concat(eval.corners)){
    string msg=Devices.Description(p,state.range);
    string detail=$"{p.label}     {p.sourceV:G6} V    /    铜温 {p.temp} ℃      {msg}";
    if(p.vin!=null)detail+=$"\n芯片输入 {p.vin:F5} V    ·    取电 {p.amps:G6} A    ·    路径损耗 {p.pathW*1000:F3} mW";
    if(p.vout!=null)detail+=$"    ·    输出 {p.vout:F5} V    ·    器件或整级损耗 {p.loss*1000:F3} mW";
    if(p.junction!=null)detail+=$"    ·    估计结温 {p.junction:F2} ℃";
    if(p.margin!=null)detail+=$"    ·    压差裕量 {p.margin*1e3:F3} mV";
    output(detail,false,p.valid&&(!state.range.confirmed||p.vin>=state.range.min&&p.vin<=state.range.max)?Ink:Rust);
   }
   output(eval.note,false,Sub);
  }
 }
}
