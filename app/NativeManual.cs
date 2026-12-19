using static BoardScope.Files;
namespace BoardScope;
public sealed partial class Shell{
 sealed partial class Desktop {
  ComboBox docs,provider;
  TextBox keywords,pageNo,target,pinName,apiKey,modelName,url,askPages,abstractText;
  Label rangeHint,docTitle,manualNotice;
  PictureBox pdfImage;
  CheckBox images;
  Button askButton,applyEvidence,offlineButton;
  DataGridView hits;
  List<Manual> library=new();
  int sheetNo;bool updatingDoc;
  Limits candidate;
  Manual Doc=>docs.SelectedIndex>=0&&docs.SelectedIndex<library.Count?library[docs.SelectedIndex]:null;
  Control ManualPanel(){
   var root=Grid([-1,343],[-1]);
   var left=Grid([-1],[51,36,46,116,45,-1]);left.BackColor=Color.White;Place(root,left,0,0);left.Margin=new Padding(0,0,S(10),0);
   var top=Row(51);docs=Combo(290);top.Controls.AddRange([Btn("添加 PDF",119,()=>Run("manual"),true),docs]);Place(left,top,0,0);
   docTitle=Lab("",0,31,false,9,Sub);docTitle.Padding=new Padding(S(12),0,0,0);Place(left,docTitle,0,1);
   var find=Row();keywords=Input("",248);keywords.PlaceholderText="搜索手册，留空推荐工作条件页";
   find.Controls.AddRange([keywords,Btn("检索",76,SearchManual),Btn("清空",74,()=>{keywords.Text="";SearchManual();})]);Place(left,find,0,2);
   hits=Table(("物理页",68),("内容",104),("匹配原文",306));Place(left,hits,0,3);
   var pager=Row(45);pageNo=Input(1,63);
   pager.Controls.AddRange([Btn("上一页",73,()=>OpenPage(sheetNo-1)),pageNo,Btn("跳转",63,()=>OpenPage(int.Parse(pageNo.Text))),Btn("下一页",73,()=>OpenPage(sheetNo+1)),Btn("放大原页",101,ZoomPdf)]);
   Place(left,pager,0,4);
   var holder=PanelOf(Bg);holder.AutoScroll=true;
   pdfImage=new PictureBox{BackColor=Color.White,SizeMode=PictureBoxSizeMode.StretchImage};holder.Controls.Add(pdfImage);
   manualNotice=Lab("在本机查阅 PDF，选择手册后可按型号匹配器件。\n也可直接手工录入已核实的工作范围。",0,150,false,11,Sub);
   manualNotice.Dock=DockStyle.Fill;manualNotice.TextAlign=ContentAlignment.MiddleCenter;holder.Controls.Add(manualNotice);
   holder.Resize+=(_,_)=>FitPage();pdfImage.DoubleClick+=(_,_)=>Guard(ZoomPdf);
   Place(left,holder,0,5);
   var form=Vertical(12);Place(root,form,1,0);
   rangeHint=Lab("",290,46,true,10,Teal);form.Controls.Add(rangeHint);
   form.Controls.Add(Btn("手动填写工作范围",287,()=>EditRange(null)));
   form.Controls.Add(Lab("  提取工作电压",288,42,true,11));
   target=Input("");pinName=Input("");askPages=Input("");provider=Combo(287,"OpenAI Responses","兼容 Chat Completions");
   url=Input("");url.PlaceholderText="完整 HTTPS 地址";url.Enabled=false;modelName=Input("");apiKey=Input("");apiKey.UseSystemPasswordChar=true;apiKey.ShortcutsEnabled=true;
   images=CheckBoxFor("同时发送选页图像",false,288);
   form.Controls.Add(Fields(295,("目标器件型号与位号",target)));
   form.Controls.Add(Fields(147,("目标供电脚",pinName),("AI 页码，逗号分隔",askPages)));
   offlineButton=Btn("从当前页离线提取",287,LocalTable,true,38);form.Controls.Add(offlineButton);
   form.Controls.Add(Lab("  本机核对表头、引脚及上下限，需确认。",298,36,false,9,Sub));
   form.Controls.Add(Lab("  AI 摘录    ·    可选",288,42,true,11));
   form.Controls.Add(Fields(295,("接口类型",provider)));
   form.Controls.Add(Fields(295,("兼容接口地址",url)));
   form.Controls.Add(Fields(295,("模型名",modelName)));
   form.Controls.Add(Fields(295,("API Key · 仅本次请求",apiKey)));
   form.Controls.Add(images);
   form.Controls.Add(Lab("  只发送指定的 1 至 6 页及目标信息。\n  发送前将再次确认，可能涉及服务费用。",295,54,false,9,Sub));
   askButton=Btn("核对发送内容并提取",287,AskManual,true,39);form.Controls.Add(askButton);
   abstractText=Input("",286);abstractText.Multiline=true;abstractText.Height=S(133);abstractText.ReadOnly=true;abstractText.ScrollBars=ScrollBars.Vertical;abstractText.BackColor=Bg;abstractText.BorderStyle=BorderStyle.None;
   form.Controls.Add(abstractText);applyEvidence=Btn("核对原文并填写工作范围",287,()=>EditRange(candidate));form.Controls.Add(applyEvidence);
   docs.SelectedIndexChanged+=(_,_)=>{if(!changing&&!updatingDoc)Guard(ChangeDoc);};
   hits.CellClick+=(_,e)=>{if(e.RowIndex>=0)Guard(()=>OpenPage((int)hits[0,e.RowIndex].Value));};
   provider.SelectedIndexChanged+=(_,_)=>{url.Enabled=provider.SelectedIndex==1;apiKey.Text="";};
   keywords.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Guard(SearchManual);}};
   foreach(var t in new[]{target,pinName,askPages})t.TextChanged+=(_,_)=>ForgetEvidence();
   return root;
  }
  void RangeText(){
   rangeHint.Text=state.range.confirmed?$"  {state.range.target}   {state.range.min} – {state.range.max} V":"  工作电压待确认";
  }
  void ResetManual(){
   library.Clear();docs.Items.Clear();keywords.Clear();target.Clear();pinName.Clear();apiKey.Clear();askPages.Clear();pageNo.Text="1";sheetNo=0;
   docTitle.Text="  未添加手册。选页和器件匹配在本机处理。";hits.Rows.Clear();
   pdfImage.Image?.Dispose();pdfImage.Image=null;pdfImage.Visible=false;manualNotice.Visible=true;
   ForgetEvidence();RangeText();askButton.Enabled=offlineButton.Enabled=false;
  }
  void ForgetEvidence(){candidate=null;applyEvidence.Enabled=false;abstractText.Text="请核对引脚、表头和适用条件。绝对最大额定值、UVLO 和瞬态极限不能用作连续工作范围。";}
  void ReceiveManual(List<Manual> loaded){
   SelectPage(2);updatingDoc=true;
   foreach(var m in loaded){library.Add(m);docs.Items.Add(m.file);}
   docs.SelectedIndex=library.Count-loaded.Count;updatingDoc=false;
   ChangeDoc();
  }
  void ChangeDoc(){
   if(Doc==null)return;
   var m=Doc;askPages.Clear();keywords.Text="";askButton.Enabled=offlineButton.Enabled=true;apiKey.Clear();target.Clear();pinName.Clear();ForgetEvidence();
   docTitle.Text=$"  共 {m.pages} 页    ·    匹配候选 {string.Join("，",m.matches.DefaultIfEmpty("未匹配"))}    ·    SHA256 {m.sha[..12]}";
   var lead=b.items.Where(p=>m.matches.Contains(p.id)).OrderByDescending(p=>p.id==cfg.b?.label?.Split('.')[0]).FirstOrDefault();
   if(lead!=null){
    target.Text=(lead.id+" "+First(lead.mpn,lead.value,lead.device)).Trim();
    var term=lead.pins.FirstOrDefault(t=>lead.id+"."+t.no==cfg.b?.label);
    if(term!=null)pinName.Text=First(term.name,term.net);
   }
   SearchManual();
  }
  void SearchManual(){
   if(Doc==null)throw new Exception("请先添加芯片手册。");
   var found=Manuals.Search(Doc,keywords.Text);
   hits.Rows.Clear();
   foreach(var hit in found)hits.Rows.Add(hit.page,hit.type,hit.line);
   if(found.Count==0)Hint("没有匹配文字。扫描版可输入物理页码查看原图。",true);
   OpenPage(found.FirstOrDefault()?.page??1);
  }
  void OpenPage(int n,bool setPages=true){
   if(Doc==null)throw new Exception("请先添加芯片手册。");
   string image=Manuals.Image(Doc,n);
   using var stream=new MemoryStream(Convert.FromBase64String(image));using var original=Image.FromStream(stream);
   pdfImage.Image?.Dispose();pdfImage.Image=new Bitmap(original);pdfImage.Visible=true;manualNotice.Visible=false;
   pdfImage.Parent.AutoScrollOffset=Point.Empty;((Panel)pdfImage.Parent).AutoScrollPosition=new Point(0,0);
   FitPage();sheetNo=n;pageNo.Text=n.ToString();
   if(setPages&&!askPages.Text.Contains(',')&&!askPages.Text.Contains('，'))askPages.Text=pageNo.Text;
  }
  void FitPage(){
   if(pdfImage.Image==null)return;
   int width=Math.Max(12,pdfImage.Parent.ClientSize.Width-S(24));
   pdfImage.Size=new Size(width,Math.Max(1,(int)(pdfImage.Image.Height*(double)width/pdfImage.Image.Width)));
  }
  void ZoomPdf(){
   if(pdfImage.Image==null)return;
   using var win=Dialog("物理页 "+sheetNo+"   "+Doc.file,1280,920);
   var pane=PanelOf(Bg);pane.Dock=DockStyle.Fill;pane.AutoScroll=true;
   var pic=new PictureBox{Image=pdfImage.Image,SizeMode=PictureBoxSizeMode.AutoSize};pane.Controls.Add(pic);
   win.Controls.Add(pane);win.ShowDialog(host);pic.Image=null;
  }
  Limits ReadLocal(){
   var range=OperatingTable.Read(Doc,target.Text.Trim(),pinName.Text.Trim(),sheetNo);
   CheckTerminal(range);
   return range;
  }
  void CheckTerminal(Limits limits){
   var loc=cfg.b?.label;
   if(loc==null)throw new Exception("请先在电源分析选中负载输入 B。");
   var part=b.items.FirstOrDefault(p=>p.id==loc.Split('.')[0]);
   if(part==null)return;
   var terminal=part.pins.FirstOrDefault(p=>part.id+"."+p.no==loc);
   if(terminal==null)return;
   string named=OperatingTable.Symbol(terminal.name),asked=OperatingTable.Symbol(limits.pin);
   if(named.Length>0&&asked.Length>0&&!string.Equals(named,asked,StringComparison.OrdinalIgnoreCase))
    throw new Exception($"负载端 {loc} 为 {terminal.name}，与候选 {limits.pin} 不同。请核对脚号，别名可在核实后手动填写。");
   if(part.mpn!=""&&!part.mpn.Equals(limits.model,StringComparison.OrdinalIgnoreCase))
    throw new Exception($"当前负载端的料号为 {part.mpn}，与候选型号 {limits.model} 不完全一致。请核对变体后手动填写。");
  }
  void LocalTable(){
   ForgetEvidence();
   EditRange(ReadLocal());
  }
  async void AskManual(){
   try{
    if(Doc==null||target.Text.Trim()==""||pinName.Text.Trim()==""||modelName.Text.Trim()==""||apiKey.Text.Trim()=="")throw new Exception("请完整填写器件型号、供电脚、模型名和 Key。");
    var nums=askPages.Text.Split([',','，',' '],StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).Distinct().ToArray();
    var req=new Ask{doc=Doc.id,component=target.Text.Trim(),pin=pinName.Text.Trim(),pages=nums,images=images.Checked,provider=provider.SelectedIndex==0?"openai":"chat",url=url.Text.Trim(),model=modelName.Text.Trim(),key=apiKey.Text};
    apiKey.Clear();ForgetEvidence();
    try{await Post(new{op="ask",ask=req});}finally{req.key="";}
   }catch(Exception ex){Error(ex.Message);}
  }
  void Evidence(Limits t){
   if(t.page>0)OpenPage(t.page,false);
   candidate=t;applyEvidence.Enabled=t.min!=null&&t.max!=null&&t.verifiedText;
   abstractText.Text=$"物理页 {t.page}   "+(applyEvidence.Enabled?$"候选 {t.min} – {t.max} V":"未核实范围")+"\r\n"+t.quote+"\r\n"+t.condition+"\r\n"+t.note;
   ((FlowLayoutPanel)abstractText.Parent).ScrollControlIntoView(applyEvidence);
   hint=applyEvidence.Enabled?"已找到候选范围，请逐项核对原文后确认。":"证据不足，没有应用工作范围。";
  }
  void EditRange(Limits v){
   if(v!=null)CheckTerminal(v);
   using var dlg=Dialog("确认芯片连续工作电压",650,615);
   var form=Vertical();
   var g=state.range;
   bool fromManual=page==2&&Doc!=null;
   string id=cfg.b?.label??"尚未选择 B 端";
   bool useOld=v==null&&(!fromManual||g.source.Contains(Doc.sha)&&g.source.Contains($"PDF 第 {sheetNo} 页"));
   var who=Input(v!=null?v.part+" "+v.pin:fromManual?(target.Text+" "+pinName.Text).Trim():First(g.target,cfg.b?.label));
   var lo=Input(useOld?g.min:v?.min);var hi=Input(useOld?g.max:v?.max);
   var source=Input(fromManual?Doc.file+" · PDF 第 "+(v?.page??sheetNo)+" 页 · SHA256 "+Doc.sha:First(g.source,"手工输入"));source.SelectionStart=0;
   var cond=Input(useOld?g.condition:v?.condition);var quote=Input(useOld?g.quote:v?.quote,578);quote.Multiline=true;quote.Height=S(75);quote.ScrollBars=ScrollBars.Vertical;
   var confirm=CheckBoxFor("我已核对供电脚、工作范围、单位、适用条件和当前负载端",false,588);
   form.Controls.Add(Lab("  负载端 "+id+"    ·    只对照稳态供电电压。",590,40,true,10,Teal));
   form.Controls.Add(Fields(588,("位号、型号与引脚",who)));
   form.Controls.Add(Fields(294,("工作下限 V",lo),("工作上限 V",hi)));
   form.Controls.Add(Fields(588,("来源和物理页码",source)));
   form.Controls.Add(Fields(588,("适用条件",cond)));
   form.Controls.Add(Lab("  原文摘录",582,26,false,9,Sub));form.Controls.Add(quote);form.Controls.Add(confirm);
   void Done(WindowSpec next){
    state.range=next;RangeText();RenderResults();RenderReport();dlg.Close();
   }
   void Save(){
    if(cfg.b==null)throw new Exception("请先在电源分析中选择 B 端。");
    string typed=who.Text.Trim();
    var literal=Regex.Match(typed,@"(?i)^([a-z]{1,5}\d+)(?:\.(\w+))?(?=\s|$)");
    string id=cfg.b.label?.Split('.')[0]??"";
    if(literal.Success&&b.items.Any(p=>string.Equals(p.id,literal.Groups[1].Value,StringComparison.OrdinalIgnoreCase))&&
       (!id.Equals(literal.Groups[1].Value,StringComparison.OrdinalIgnoreCase)||literal.Groups[2].Success&&!cfg.b.label.Equals(literal.Value,StringComparison.OrdinalIgnoreCase)))
      throw new Exception("范围目标与负载端 B 不一致，请先核对芯片和引脚。");
    double min=Must(lo.Text),max=Must(hi.Text);
    if(min>=max||string.IsNullOrWhiteSpace(who.Text)||string.IsNullOrWhiteSpace(source.Text)||!confirm.Checked)throw new Exception("请检查上下限、填写器件与来源，并勾选核对项。");
    Done(new WindowSpec{target=who.Text.Trim(),min=min,max=max,confirmed=true,condition=cond.Text,source=source.Text,quote=quote.Text});
   }
   var foot=Row(50);foot.Width=S(590);foot.Controls.AddRange([Btn("核对并应用",150,Save,true),Btn("清除工作范围",140,()=>Done(new()))]);
   form.Controls.Add(foot);dlg.Controls.Add(form);dlg.ShowDialog(host);
  }
 }
}

