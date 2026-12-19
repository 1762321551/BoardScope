using static BoardScope.Files;
namespace BoardScope;
public sealed partial class Shell{
 sealed partial class Desktop{
  NetIndex network;
  CheckBox namesCheck;
  Button findNet,clearNet,nextNetLayer;
  string activeNet="";
  NetIndex.Net CurrentNet=>network?.nets.GetValueOrDefault(activeNet);
  bool BoardMode=>map.SelectedIndex<=0;
  string[] NetLayers(NetIndex.Net n)=>network.order.Where(k=>n.areas.ContainsKey(k)).ToArray();
  void AddNetworkTools(FlowLayoutPanel bar,Panel lower){
   namesCheck=CheckBoxFor("网名",true,61);
   namesCheck.AccessibleName="显示网络名称";
   namesCheck.CheckedChanged+=(_,_)=>{boardView.HideHover();boardView.Invalidate();};
   findNet=Btn("查找网络",86,()=>FindNetwork());
   findNet.AccessibleDescription="Ctrl+F 按网名、位号或引脚搜索";
   var fit=Btn("适配",55,()=>boardView.Fit());
   labels.Width=S(58);
   bar.Controls.AddRange([layer,stage,map,labels,namesCheck,findNet,fit]);
   void Arrange(){
    bool narrow=bar.Width<S(594);
    layer.Width=S(narrow?92:119);stage.Width=S(narrow?59:76);map.Width=S(narrow?82:96);
    findNet.Width=S(narrow?78:92);
    if(bar.Width<S(490)){layer.Width=S(78);map.Width=S(74);findNet.Text="找网";findNet.Width=S(54);}
    else findNet.Text="查找网络";
   }
   bar.SizeChanged+=(_,_)=>Arrange();Arrange();
   nextNetLayer=Btn("下一层",72,()=>StepLayer());
   clearNet=Btn("清除",55,()=>Highlight(""));
   foreach(var bt in new[]{nextNetLayer,clearNet}){
    bt.Dock=DockStyle.Right;bt.Visible=false;bt.FlatAppearance.BorderSize=0;bt.BackColor=Pale;
    lower.Controls.Add(bt);
   }
   lower.Controls.Add(focusButton);
  }
  protected override bool ProcessCmdKey(ref Message m,Keys key){
   if(page==0&&!host.busy&&network!=null){
    if(key==(Keys.Control|Keys.F)){Guard(()=>FindNetwork());return true;}
    if(key==Keys.Escape&&pick>=0){Arm(pick);return true;}
    if(key==Keys.Escape&&activeNet!=""){Highlight("");return true;}
    if(key==Keys.F3&&BoardMode&&CurrentNet!=null){StepLayer();return true;}
   }
   return base.ProcessCmdKey(ref m,key);
  }
  void NetStatus(){
   if(network==null||probe==null||clearNet==null)return;
   var n=CurrentNet;
   bool visible=n!=null&&BoardMode&&pick<0;
   clearNet.Visible=visible;
   nextNetLayer.Visible=visible&&n.areas.Count>1;
   namesCheck.Enabled=BoardMode&&network.containsNames;
   findNet.Enabled=network.nets.Count>0;
   probe.BackColor=visible?Pale:Color.White;probe.ForeColor=visible?Teal:Sub;
   if(pick>=0){probe.Text="点选 "+"ABCD"[pick]+"    ·    Shift 关闭吸附，右键取消";return;}
   if(visible){
    var layers=NetLayers(n);int ix=Array.IndexOf(layers,layer.Text);
    string where=ix>=0?$"{layer.Text}  ({ix+1}/{layers.Length})":"当前层未标注";
    probe.Text=$"{n.name}    ·    {n.pins.Count} 个引脚    ·    {where}";
    if(n.shapes==0)probe.Text+="    ·    仅引脚";
   }else if(!BoardMode)probe.Text="悬停查看坐标和读数    ·    切回板图查看网名";
   else if(!network.containsNames)probe.Text="没有可定位的网名，可补充同版 PCB 或带网络属性的光绘。";
   else probe.Text="悬停看网名    ·    单击高亮    ·    滚轮缩放    ·    Ctrl+F 查找网络";
  }
  void Highlight(string name,bool fit=false,NetIndex.Node at=null){
   if(network==null)return;
   var n=network.nets.GetValueOrDefault(name??"");
   if(n!=null&&n.areas.Count==0){Hint(n.name+" 没有可定位的铜层或引脚坐标。",true);return;}
   activeNet=n?.name??"";
   boardView.HideHover();
   if(n!=null){
    if(pick>=0)Arm(pick);
    if(!BoardMode)map.SelectedIndex=0;
    if(at!=null&&at.t.x.HasValue&&n.areas.ContainsKey(at.t.layer)){
     layer.SelectedItem=at.t.layer;boardView.Center(at.t.x.Value,at.t.y.Value,at.part);
    }else{
     if(!n.areas.ContainsKey(layer.Text))layer.SelectedItem=NetLayers(n).First();
     if(fit)boardView.FitNet(n);else boardView.ClearPart();
    }
    Hint(n.name+"    ·    "+string.Join("  /  ",NetLayers(n))+"    ·    F3 切层，Esc 清除。"+(n.shapes==0?"仅有引脚标注。":"同名高亮不代表铜箔连通。"));
   }else{boardView.ClearPart();Hint(hint);}
   NetStatus();boardView.Invalidate();
  }
  void StepLayer(){
   if(CurrentNet is not {} n)return;
   var order=NetLayers(n);
   if(order.Length==0)return;
   layer.SelectedItem=order[(Array.IndexOf(order,layer.Text)+1)%order.Length];
   boardView.FitNet(n);NetStatus();
  }
  void FindNetwork(string initial=""){
   if(network==null||network.nets.Count==0){Hint("当前文件没有已命名网络。",true);return;}
   using var dlg=Dialog("查找网络",874,570);
   var root=Grid([-51,-49],[58,-1,52]);root.BackColor=Color.White;
   var search=Input("",300);search.PlaceholderText="输入网络名、位号或引脚，如 U1.1";
   search.Name="netFilter";search.Text=initial;
   var count=Lab("",260,32,true,10,Teal);
   var bar=Row(50);bar.Controls.AddRange([search,count]);Place(root,bar,0,0);root.SetColumnSpan(bar,2);
   var results=Table(("网络名称",190),("引脚",63),("层数",55));results.Name="netList";
   Place(root,results,0,1);results.Margin=new Padding(0,0,S(9),0);
   var right=Grid([-1],[36,56,-1]);right.BackColor=Color.White;Place(root,right,1,1);
   var caption=Lab("",0,32,true,11,Teal);var description=Lab("",0,46,false,9,Sub);
   Place(right,caption,0,0);Place(right,description,0,1);
   var refs=Table(("引脚",92),("名称",116),("所在层",100));refs.Name="netPins";Place(right,refs,0,2);
   var full=new ToolTip();dlg.Disposed+=(_,_)=>full.Dispose();
   Button go=null,locate=null;
   go=Btn("高亮网络",108,()=>Choose(false),true);
   locate=Btn("定位引脚",109,()=>Choose(true));
   var cancel=Btn("取消",68,()=>dlg.Close());dlg.CancelButton=cancel;
   var foot=Row(50);foot.Controls.AddRange([go,locate,cancel,Lab("   双击左侧网络高亮，双击右侧引脚定位。",326)]);
   Place(root,foot,0,2);root.SetColumnSpan(foot,2);
   NetIndex.Net chosen=null;NetIndex.Node targetPin=null;
   bool refreshing=false;
   void Details(){
    if(refreshing)return;
    var net=results.CurrentRow?.Tag as NetIndex.Net;
    refs.Rows.Clear();caption.Text=net?.name??"没有匹配的网络";
    full.SetToolTip(caption,caption.Text);
    go.Enabled=net?.areas.Count>0;locate.Enabled=false;
    description.Text=net==null?"请调整搜索词。":net.areas.Count==0?"没有板级坐标":(net.shapes==0?"仅引脚    ":"")+string.Join("  /  ",NetLayers(net));
    full.SetToolTip(description,description.Text);
    if(net==null)return;
    var q=search.Text.Trim();
    foreach(var v in net.pins.OrderByDescending(p=>p.label.Equals(q,StringComparison.OrdinalIgnoreCase)).ThenByDescending(p=>q!=""&&p.label.StartsWith(q+".",StringComparison.OrdinalIgnoreCase)).Take(5000)){
     var row=refs.Rows[refs.Rows.Add(v.label+(v.part.dnp?" *":""),First(v.t.name,v.part.value,"—"),v.t.layer)];row.Tag=v;
    }
    CanLocate();
   }
   void CanLocate(){locate.Enabled=go.Enabled&&!b.mismatchedDrill&&refs.CurrentRow?.Tag is NetIndex.Node v&&v.t.x.HasValue&&network.sheets.ContainsKey(v.t.layer);}
   void Filter(){
    refreshing=true;results.Rows.Clear();
    var list=network.Search(search.Text).ToList();
    count.Text=$"   {list.Count} / {network.nets.Count} 个网络"+(list.Count>3000?"   显示前 3000 个":"");
    foreach(var net in list.Take(3000))results.Rows[results.Rows.Add(net.name,net.pins.Count,net.areas.Count)].Tag=net;
    refreshing=false;
    if(results.Rows.Count>0)results.CurrentCell=results.Rows[0].Cells[0];
    Details();
   }
   void Choose(bool pin){
    if(!go.Enabled||pin&&!locate.Enabled||results.CurrentRow?.Tag is not NetIndex.Net sel)return;
    chosen=sel;targetPin=pin?refs.CurrentRow?.Tag as NetIndex.Node:null;dlg.Close();
   }
   search.TextChanged+=(_,_)=>Filter();
   search.KeyDown+=(_,e)=>{
    if(e.KeyCode is Keys.Down or Keys.Up&&results.Rows.Count>0){
     int index=Math.Clamp((results.CurrentRow?.Index??0)+(e.KeyCode==Keys.Down?1:-1),0,results.Rows.Count-1);
     results.CurrentCell=results.Rows[index].Cells[0];e.SuppressKeyPress=true;
    }
    if(e.KeyCode==Keys.Enter){Choose(false);e.SuppressKeyPress=true;}
   };
   results.SelectionChanged+=(_,_)=>Details();refs.SelectionChanged+=(_,_)=>CanLocate();
   results.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Choose(false);};refs.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Choose(true);};
   dlg.Controls.Add(root);dlg.Shown+=(_,_)=>{Filter();search.Focus();search.SelectAll();};dlg.ShowDialog(host);
   if(chosen!=null){SelectPage(0);Highlight(chosen.name,true,targetPin);boardView.Focus();}
  }
 }
}
