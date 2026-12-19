using static BoardScope.Files;
namespace BoardScope;
public sealed partial class Shell{
 sealed partial class Desktop{
  TextBox[] waveFields;
  TextBox submodel,portMap;
  Label sampleRead,metrics;
  Button exportWave;
  PictureBox chart;
  CheckBox jump;
  double t0,t1;
  Control WavePanel(){
   var root=Grid([-1,350],[-1]);var left=Grid([-1],[54,-1,42,68]);left.BackColor=Color.White;Place(root,left,0,0);left.Margin=new Padding(0,0,S(12),0);
   var top=Row(54);
   jump=CheckBoxFor("阶跃附近",false,102);exportWave=Btn("导出波形和网表",143,()=>Run("waveExport"));
   top.Controls.AddRange([Lab("  上电与负载阶跃",167,34,true,11),jump,exportWave]);Place(left,top,0,0);
   chart=new PictureBox{BackColor=Color.White};Place(left,chart,0,1);
   sampleRead=Lab("",0,42,false,9,Sub);Place(left,sampleRead,0,2);
   metrics=Lab("",0,68,true,10,Teal);metrics.BackColor=Pale;metrics.Padding=new Padding(S(10),0,0,0);Place(left,metrics,0,3);
   chart.Paint+=Plot;chart.Resize+=(_,_)=>chart.Invalidate();jump.CheckedChanged+=(_,_)=>chart.Invalidate();
   chart.MouseMove+=(_,e)=>{
    var w=host.wave;if(w==null)return;
    double t=t0+Math.Clamp((double)(e.X-S(75))/Math.Max(1,chart.Width-S(110)),0,1)*(t1-t0);
    int k=Array.BinarySearch(w.us,t);k=k<0?Math.Min(~k,w.us.Length-1):k;
    sampleRead.Text=$"   {w.us[k]:0.####} μs     VIN {w.v[k]:F6} V     {w.amps[k]:F5} A"+(w.outV.Length>0?$"    OUT {w.outV[k]:F6} V":"");
   };
   var side=Grid([-1],[-1,60]);Place(root,side,1,0);side.BackColor=Color.White;
   var form=Vertical(11);Place(side,form,0,0);
   var quick=Row(48);quick.Width=S(303);quick.Controls.AddRange([Btn("带入直流结果",140,FromDC),Btn("选择去耦电容",135,PickCaps)]);form.Controls.Add(quick);
   string[] names=["电源电压 V","路径电阻 mΩ","电感 nH","等效电容 μF","ESR mΩ","上电时间 μs","初始电流 A","目标电流 A","阶跃时刻 μs","边沿时间 μs","结束时间 μs"];
   waveFields=names.Select(_=>Input("")).ToArray();
   for(int i=0;i<names.Length;i+=2)form.Controls.Add(i+1<names.Length?Fields(149,(names[i],waveFields[i]),(names[i+1],waveFields[i+1])):Fields(149,(names[i],waveFields[i])));
   form.Controls.Add(Lab("  可选 SPICE 子电路",288,38,true,10));
   submodel=Input("",286);submodel.Multiline=true;submodel.Height=S(124);submodel.ScrollBars=ScrollBars.Vertical;submodel.PlaceholderText="粘贴单个 .SUBCKT 至 .ENDS";
   portMap=Input("");form.Controls.Add(submodel);form.Controls.Add(Fields(293,("按声明顺序映射 vin、0、out",portMap)));
   var actions=Row();actions.Width=S(300);actions.Controls.AddRange([Btn("50 mΩ 示例",132,Example),Btn("清空模型",110,()=>{portMap.Clear();submodel.Clear();})]);form.Controls.Add(actions);
   var run=Row(60);run.Padding=Pad(10);run.Controls.Add(Btn("运行瞬态分析",306,ComputeWave,true,40));Place(side,run,0,1);
   foreach(var t in waveFields.Append(portMap).Append(submodel))t.TextChanged+=(_,_)=>{if(!changing){host.wave=null;DrawWave();}};
   return root;
  }
  void Example(){submodel.Text=".SUBCKT PASS IN GND OUT\r\nRP IN OUT 0.05\r\nRG OUT GND 1e10\r\n.ENDS PASS";portMap.Text="vin 0 out";}
  void FromDC(){
   if(answer==null)throw new Exception("请先运行直流分析。");
   if(answer.readings.Count>0)throw new Exception("当前有多个负载，请先切换到单路直流工况。");
   waveFields[0].Text=cfg.voltage.ToString();waveFields[1].Text=(answer.totalR*1000).ToString("G12");waveFields[7].Text=answer.amps.ToString("G9");
  }
  static double? Microfarads(string v){
   var m=Regex.Match(v,@"^\s*(\d+(?:\.\d+)?|\.\d+)\s*([pPnNuUµμm]?)\s*[fF]?(?:$|\s|/|,|±)");
   if(!m.Success||m.Groups[2].Value==""&&!Regex.IsMatch(v,@"(?i)^\s*[\d.]+\s*F"))return null;
   double scale=m.Groups[2].Value.ToLowerInvariant() switch{"p"=>1e-6,"n"=>.001,"u" or "μ" or "µ"=>1,"m"=>1e3,_=>1e6};
   return Num(m.Groups[1].Value)*scale;
  }
  List<(Part p,double? cap)> Caps(){
   string net=cfg.b?.net;
   if(Floating(net))return [];
   return b.items.Where(p=>p.kind=="电容"&&!p.dnp&&p.pins.Count==2&&p.pins.Any(t=>t.net==net)&&p.pins.Any(t=>cfg.loop?t.net==cfg.c?.net:Regex.IsMatch(t.net,@"(?i)GND|VSS|^0$"))).Select(p=>(p,Microfarads(p.value))).ToList();
  }
  void PickCaps(){
   var caps=Caps();
   if(caps.Count==0)throw new Exception("没有识别到所选电源网与地之间的两脚电容。请核对 B、C 端网络，或手动输入电容。");
   using var dlg=Dialog("去耦电容 · 并联等效",650,476);
   var grid=Table(("位号",100),("标称值",143),("等效 μF",144));
   grid.ReadOnly=false;grid.Columns[0].ReadOnly=grid.Columns[1].ReadOnly=true;
   grid.Columns.Insert(0,new DataGridViewCheckBoxColumn{HeaderText="使用",FillWeight=67,MinimumWidth=S(58)});
   foreach(var (p,c) in caps)grid.Rows.Add(c>0,p.id,p.value,c?.ToString());
   var bar=Row(60);bar.Dock=DockStyle.Bottom;
   bar.Controls.AddRange([Btn("勾选求和并带入",162,()=>{
    grid.EndEdit();double total=0;
    foreach(DataGridViewRow r in grid.Rows)if(r.Cells[0].Value is true){
     double v=Must(r.Cells[3].Value?.ToString()??"");if(v<=0)throw new Exception("容值应大于 0。");total+=v;
    }
    if(total<=0)throw new Exception("请选择电容。");waveFields[3].Text=total.ToString("G10");dlg.Close();
   },true),Lab("请根据偏压、温度和装配修正标称值。",330)]);
   dlg.Controls.AddRange([grid,bar]);dlg.ShowDialog(host);
  }
  void ResetWave(){
   string[] values=["5","19","10","22","20","100","0.1","2","500","5","1200"];
   for(int i=0;i<waveFields.Length;i++)waveFields[i].Text=values[i];
   portMap.Text=submodel.Text="";jump.Checked=false;DrawWave();
  }
  Excitation InputWave(){
   double n(int i)=>Must(waveFields[i].Text);
   return new Excitation{vin=n(0),series=n(1),ind=n(2),cap=n(3),esr=n(4),rise=n(5),idle=n(6),load=n(7),step=n(8),slew=n(9),end=n(10),sub=submodel.Text,ports=portMap.Text};
  }
  async void ComputeWave(){try{await Post(new{op="transient",input=InputWave()});}catch(Exception ex){Error(ex.Message);}}
  void DrawWave(){
   var w=host.wave;chart.Invalidate();exportWave.Enabled=jump.Enabled=w!=null;
   sampleRead.Text=w==null?"   可带入直流路径电阻，电感和 ESR 需结合实际条件填写。":"   悬停波形查看数据。";
   if(w==null){metrics.Text=Spice.Library()==""?"未找到 ngspice.dll，请配置本机 KiCad。":"本机 ngspice    /    集总 RLC 模型，含可选子电路。";return;}
   var values=w.v.Where((v,i)=>w.us[i]>=Num(waveFields[8].Text));
   metrics.Text=$"阶跃后 VIN 最低 {values.Min():F5} V      末值 {w.v[^1]:F5} V\n电源电流峰值 {w.amps.Max():F5} A      {w.us.Length} 个采样点"+(w.outV.Length>0?$"      OUT 末值 {w.outV[^1]:F5} V":"");
   hint="瞬态按用户输入及等效模型计算。输出仅供工况评估。";
  }
  void Plot(object sender,PaintEventArgs e){
   var w=host.wave;var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   using var title=F(10,true);using var font=F(8);using var text=new SolidBrush(Sub);using var axes=new Pen(Line);
   if(w==null){
    var center=new Rectangle(10,10,chart.Width-20,chart.Height-20);
    TextRenderer.DrawText(g,"先核对路径电阻、电感和输入电容\n再运行瞬态分析，查看电压跌落与电源电流。",title,center,Sub,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
    return;
   }
   var step=Num(waveFields[8].Text);var edge=Num(waveFields[9].Text);
   t0=jump.Checked?Math.Max(0,step-Math.Max(2*edge,5)):0;t1=jump.Checked?Math.Min(w.us[^1],step+Math.Max(6*edge,15)):w.us[^1];
   int first=Array.FindIndex(w.us,t=>t>=t0),last=Array.FindLastIndex(w.us,t=>t<=t1);
   if(first<0||last-first<2||t1<=t0)return;
   int width=chart.Width-S(110),half=chart.Height/2,height=half-S(77);
   if(width<10||height<12)return;
   void Graph(int y,string caption,Color color,double[] array,double[] second=null){
    int x=S(75);var values=array[first..(last+1)];
    double lo=values.Min(),hi=values.Max();
    if(second?.Length>0){lo=Math.Min(lo,second[first..(last+1)].Min());hi=Math.Max(hi,second[first..(last+1)].Max());}
    double extra=Math.Max(.0001,(hi-lo)*.085);lo-=extra;hi+=extra;
    using var brush=new SolidBrush(color);
    g.DrawString(caption,title,brush,x,y);if(second?.Length>0)g.DrawString("OUT   /   V",title,Brushes.DarkOrange,x+S(155),y);y+=S(32);
    for(int i=0;i<=4;i++){
     float a=y+height*i/4f;g.DrawLine(axes,x,a,x+width,a);g.DrawString((hi-(hi-lo)*i/4).ToString("G5"),font,text,S(6),a-S(8));
    }
    for(int i=0;i<=5;i++){
     float a=x+width*i/5f;g.DrawLine(axes,a,y,a,y+height);g.DrawString((t0+(t1-t0)*i/5).ToString("G4")+" μs",font,text,a-S(22),y+height+S(8));
    }
    void Draw(double[] a,Color c){
     var points=new PointF[last-first+1];for(int j=first;j<=last;j++)points[j-first]=new(x+(float)(width*(w.us[j]-t0)/(t1-t0)),y+(float)(height*(hi-a[j])/(hi-lo)));
     using var line=new Pen(c,S(2));g.DrawLines(line,points);
    }
    Draw(array,color);if(second?.Length>0)Draw(second,Color.DarkOrange);
   }
   Graph(0,"VIN   /   V",Teal,w.v,w.outV);Graph(half,"电源电流   /   A",Color.FromArgb(31,107,179),w.amps);
  }
 }
}
