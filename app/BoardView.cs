using System.Drawing.Drawing2D;
namespace BoardScope;
public sealed partial class Shell {
 sealed partial class Desktop {
  sealed partial class BoardView:Control {
   readonly Desktop ui;
   double zoom=1,offsetX,offsetY,scale=1,cx,cy;
   Point anchor,last;bool down,moved;
   Bitmap heat;string cachedHeat;
   Part selected;double markX,markY;
   static readonly Color Sea=Color.FromArgb(15,38,51),Mask=Color.FromArgb(12,76,71),Gold=Color.FromArgb(234,175,91);
   Board b=>ui.b;
   Result part=>ui.stage.SelectedIndex==1?ui.answer?.ground:ui.answer?.supply;
   public BoardView(Desktop owner){
    ui=owner;BackColor=Sea;DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Hand;TabStop=true;
   }
   protected override void Dispose(bool disposing){if(disposing)heat?.Dispose();base.Dispose(disposing);}
   public void Fit(){selected=null;zoom=1;offsetX=offsetY=0;RefreshImage();}
   public void FocusCircuit(){
    var r=part;
    if(r==null||r.maps.Count==0||r.faceMw.Count==0)return;
    bool ground=ui.stage.SelectedIndex==1;
    var highest=r.faceMw.Where(v=>r.maps.Any(m=>m.name==v.Key)).MaxBy(v=>v.Value);
    if(ui.map.SelectedIndex==0)ui.map.SelectedIndex=1;
    ui.layer.SelectedItem=highest.Key;
    var s=ui.cfg;
    var pts=new List<Contact>{ground?s.c:s.a,ground?s.d:s.b};
    pts.AddRange(s.branches.Select(q=>ground?q.minus:q.plus));
    pts.RemoveAll(q=>q==null);
    if(pts.Count<2)return;
    double left=pts.Min(p=>p.x),right=pts.Max(p=>p.x),bottom=pts.Min(p=>p.y),top=pts.Max(p=>p.y);
    int start=Array.IndexOf(r.layerNames,highest.Key)*r.w*r.h;
    double minCellLoss=highest.Value*1e-5;
    if(highest.Value>0)for(int k=0;k<r.w*r.h;k++){
     if(r.loss[start+k]*1000*ui.answer.amps*ui.answer.amps<minCellLoss)continue;
     double x=r.box[0]+(k%r.w+.5)*r.pitch,y=r.box[3]-(k/r.w+.5)*r.pitch;
     left=Math.Min(x,left);right=Math.Max(x,right);bottom=Math.Min(y,bottom);top=Math.Max(y,top);
    }
    zoom=1;offsetX=offsetY=0;Transform();
    double ideal=Math.Min((Width-ui.S(96))/Math.Max(3.0,right-left),(Height-ui.S(118))/Math.Max(3.0,top-bottom));
    zoom=Math.Clamp(ideal/scale,1,100);
    Transform();offsetX=Width*.5-X((left+right)*.5);offsetY=Height*.5-Y((top+bottom)*.5);
    Transform();RefreshImage();
    ui.Hint($"{(ground?"回流":"供电")}段    ·    {highest.Key} 面铜损耗 {highest.Value:0.###} mW，所选路径中最高。孔壁损耗另计。点「适配」看整板。");
   }
   public void Center(double x,double y,Part item=null){
    selected=item;markX=x;markY=y;
    zoom=4;offsetX=offsetY=0;Transform();
    offsetX=Width*.5-X(x);offsetY=Height*.5-Y(y);Invalidate();
   }
   void Transform(){
    if(b==null)return;
    var box=b.viewBox;scale=Math.Max(.0001,Math.Min((Width-55d)/(box[2]-box[0]),(Height-Math.Min(Height*.28,ui.S(57)))/(box[3]-box[1])))*zoom;
    cx=Width*.5+offsetX-(box[2]+box[0])*.5*scale;cy=Height*.5+offsetY+(box[3]+box[1])*.5*scale;
   }
   float X(double v)=>(float)(cx+scale*v);
   float Y(double v)=>(float)(cy-scale*v);
   public void RefreshImage(){
    HideHover();netBadges.Clear();
    string data=null;var r=part;
    if(ui.map.SelectedIndex>0&&r!=null){
     var p=r.maps.FirstOrDefault(m=>m.name==ui.layer.Text);
     data=ui.map.SelectedIndex switch{1=>p?.voltage,2=>p?.density,_=>p?.watts};
    }
    if(data!=cachedHeat){
     cachedHeat=data;heat?.Dispose();heat=null;
     if(data!=null){using var s=new MemoryStream(Convert.FromBase64String(data));using var src=Image.FromStream(s);heat=new Bitmap(src);}
    }
    Invalidate();
   }
   protected override void OnMouseWheel(MouseEventArgs e){
    HideHover();netBadges.Clear();base.OnMouseWheel(e);var z=Math.Clamp(zoom*(e.Delta>0?1.24:1/1.24),.33,120);
    offsetX=e.X-Width/2d+(offsetX+Width/2d-e.X)*z/zoom;
    offsetY=e.Y-Height/2d+(offsetY+Height/2d-e.Y)*z/zoom;
    zoom=z;Transform();Invalidate();
   }
   protected override void OnMouseDown(MouseEventArgs e){
    Focus();HideHover();
    if(e.Button==MouseButtons.Right){if(ui.pick>=0)ui.Arm(ui.pick);else ui.Highlight("");return;}
    down=Capture=true;moved=false;anchor=last=e.Location;
   }
   protected override void OnMouseMove(MouseEventArgs e){
    if(b==null)return;
    if(down){
     if(Math.Abs(e.X-anchor.X)+Math.Abs(e.Y-anchor.Y)>4)moved=true;
     if(moved){offsetX+=e.X-last.X;offsetY+=e.Y-last.Y;last=e.Location;Transform();Invalidate();}
     return;
    }
    double x=(e.X-cx)/scale,y=(cy-e.Y)/scale;
    string info=$"{x:0.###}, {y:0.###} mm";
    var r=part;
    if(heat!=null&&r!=null){
     int ix=(int)Math.Floor((x-r.box[0])/r.pitch),iy=(int)Math.Floor((r.box[3]-y)/r.pitch);
     int layer=Array.IndexOf(r.layerNames,ui.layer.Text);
     if(layer>=0&&ix>=0&&ix<r.w&&iy>=0&&iy<r.h){
      int index=(layer*r.h+iy)*r.w+ix;double i=ui.answer.amps;
      if(r.volts[index]>=0)info+=$"    {Math.Max(0,(r.mapR-r.volts[index])*1000*i):0.###} mV    {r.density[index]:0.##} A/mm²    {r.loss[index]*i*i*1000/(r.pitch*r.pitch):0.####} mW/mm²";
     }
    }else{
     if(ui.pick>=0){
      var p=Nearest(e.X,e.Y);if(p!=null)info+="     "+p+"    "+p.part.value;
     }else{
      var hover=HoverAt(e.X,e.Y);
      if(Active!="")return;
      if(hover!="")info=hover+"    ·    "+info;
     }
    }
    ui.probe.Text=(ui.pick<0?"":"设置 "+"ABCD"[ui.pick]+"    ")+info;
   }
   Pin Nearest(int x,int y){
    double best=ui.S(12)*ui.S(12);Pin point=null;
    foreach(var p in ui.pins){
     if(p.t.x==null||p.t.layer!=ui.layer.Text||p.part.dnp)continue;
     var dx=X(p.t.x.Value)-x;var dy=Y(p.t.y.Value)-y;var q=dx*dx+dy*dy;
     if(q<best){point=p;best=q;}
    }
    return point;
   }
   protected override void OnMouseUp(MouseEventArgs e){
    if(!down)return;down=Capture=false;
    if(moved||b==null)return;
    if(ui.pick<0){
     if(e.Button==MouseButtons.Left&&ui.BoardMode){
      var net=Probe(e.X,e.Y).name;
      ui.Highlight(net==Active?"":net);
     }
     return;
    }
    var x=(e.X-cx)/scale;var y=(cy-e.Y)/scale;
    var p=ModifierKeys.HasFlag(Keys.Shift)?null:Nearest(e.X,e.Y);
    if(!ui.state.layers.Contains(ui.layer.Text)){ui.Hint("请先切换到已选铜层。",true);return;}
    ui.SetOne(ui.pick,p?.Point(ui.cfg.radius)??new Contact{label=$"({x:0.##}, {y:0.##})",x=x,y=y,radius=ui.cfg.radius,layer=ui.layer.Text});
    Cursor=Cursors.Hand;
   }
   protected override bool ProcessCmdKey(ref Message m,Keys key){
    if(key==Keys.Escape&&ui.pick>=0){ui.Arm(ui.pick);return true;}
    return base.ProcessCmdKey(ref m,key);
   }
   protected override void OnPaint(PaintEventArgs e){
    netBadges.Clear();base.OnPaint(e);if(b==null||Width<60||Height<60)return;
    Transform();var g=e.Graphics;var box=b.viewBox;
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using var gridBrush=new SolidBrush(Color.FromArgb(53,83,94));
    int gap=ui.S(19);
    for(int x=gap/2;x<Width;x+=gap)for(int y=gap/2;y<Height;y+=gap)g.FillRectangle(gridBrush,x,y,1.35f,1.35f);
    if(!b.layers.Any(f=>f.shapes.Count>0)){
     using var info=ui.F(10,true);
     using var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
     g.DrawString("当前文件没有可显示的板图。\n请在「器件网络」查看清单，或添加同版 PCB 或光绘。",info,Brushes.White,ClientRectangle,center);
     return;
    }
    float Dim(double d)=>Math.Max(.15f,(float)(scale*d));
    var area=new RectangleF(X(box[0]),Y(box[3]),Dim(box[2]-box[0]),Dim(box[3]-box[1]));
    bool detailed=b.items.Count>80||b.layers.Any(l=>l.shapes.Count>500);
    var bg=heat==null?detailed?Color.FromArgb(11,58,58):Mask:Color.FromArgb(18,51,61);
    using var boardBrush=new SolidBrush(bg);using var dark=new SolidBrush(Sea);
    using var copper=new SolidBrush(heat==null?Gold:Color.FromArgb(42,78,82));using var pad=new SolidBrush(heat==null?Color.FromArgb(255,223,159):Color.FromArgb(42,78,82));
    using var plane=new SolidBrush(Color.FromArgb(36,123,111));
    using var rim=new Pen(Color.FromArgb(71,137,133),1);
    if(b.demo){
     float a=Dim(2);
     var corners=new PointF[]{new(area.Left+a,area.Top),new(area.Right-a,area.Top),new(area.Right,area.Top+a),new(area.Right,area.Bottom-a),new(area.Right-a,area.Bottom),new(area.Left+a,area.Bottom),new(area.Left,area.Bottom-a),new(area.Left,area.Top+a)};
     g.FillPolygon(boardBrush,corners);g.DrawPolygon(rim,corners);
    }else{g.FillRectangle(boardBrush,area);g.DrawRectangle(rim,area);}
    var film=b.layers.FirstOrDefault(l=>l.name==ui.layer.Text);
    var selectedName=Active;
    using var dimmed=new SolidBrush(Color.FromArgb(75,112,116));
    using var dullFill=new SolidBrush(Color.FromArgb(22,74,75));
    using var lit=new SolidBrush(Color.FromArgb(68,255,202));
    using var litPad=new SolidBrush(Color.FromArgb(255,235,148));
    using var litPlane=new SolidBrush(Color.FromArgb(36,175,147));
    var saved=g.Save();
    if(b.frame!=null&&b.preview)g.SetClip(area,CombineMode.Intersect);
    if(film!=null){
     using var pen=new Pen(copper){StartCap=LineCap.Round,EndCap=LineCap.Round};
     if(film.shapes.Count>12000)g.SmoothingMode=SmoothingMode.HighSpeed;
     foreach(var f in film.shapes){
      var a=f.data;var ink=f.clear?boardBrush:f.pin!=""?pad:copper;
      if(!f.clear&&detailed&&heat==null&&film.role is "copper" or "preview"){
       if(f.kind=="p"&&f.pin==""&&a.Length>16)ink=plane;
       else if(f.kind is "c" or "o" or "r"||f.kind=="p"&&a.Length<=16)ink=pad;
      }
      bool same=selectedName!=""&&!f.clear&&f.Name==selectedName;
      if(selectedName!=""&&!f.clear){
       bool large=f.kind=="p"&&a.Length>16&&f.pin=="";
       ink=same?(large?litPlane:f.kind=="l"?lit:litPad):large?dullFill:dimmed;
      }
      float x=X(a[0]),y=Y(a[1]);
      if(f.kind=="p"){
       var pts=new PointF[a.Length/2];
       for(int i=0;i<pts.Length;i++)pts[i]=new(X(a[2*i]),Y(a[2*i+1]));
       if(pts.Length>=3)g.FillPolygon(ink,pts,FillMode.Alternate);
      }else if(f.kind=="l"){
       var x1=X(a[2]);var y1=Y(a[3]);var width=Dim(a[4]);
       if(Math.Min(x,x1)>Width+width||Math.Max(x,x1)<-width||Math.Min(y,y1)>Height+width||Math.Max(y,y1)<-width)continue;
       pen.Color=ink.Color;pen.Width=same?Math.Max(2.3f,width):width;g.DrawLine(pen,x,y,x1,y1);
      }else{
       var w=Dim(a[2]);var h=f.kind=="c"?w:Dim(a[3]);
       if(x>Width+w||x<-w||y>Height+h||y<-h)continue;
       if(f.kind=="r")g.FillRectangle(ink,x-w/2,y-h/2,w,h);
       else if(f.kind=="o"&&Math.Abs(w-h)>.05){
        var r=Math.Min(w,h);pen.Color=ink.Color;pen.Width=r;
        g.DrawLine(pen,x-(w-r)/2,y-(h-r)/2,x+(w-r)/2,y+(h-r)/2);
       }else g.FillEllipse(ink,x-w/2,y-h/2,w,h);
      }
     }
     g.SmoothingMode=SmoothingMode.AntiAlias;
    }
    foreach(var h in b.holes){float d=Dim(h.d);g.FillEllipse(dark,X(h.x)-d/2,Y(h.y)-d/2,d,d);}
    g.Restore(saved);
    if(b.frame!=null&&heat==null&&film?.role!="outline"){
     using var edge=new Pen(Color.FromArgb(170,225,210),1.2f);
     foreach(var shape in b.layers.Where(l=>l.role=="outline").SelectMany(l=>l.shapes).Where(f=>f.kind=="l")){
      var d=shape.data;g.DrawLine(edge,X(d[0]),Y(d[1]),X(d[2]),Y(d[3]));
     }
    }
    if(heat!=null&&part!=null){
     var bb=part.box;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
     g.DrawImage(heat,new RectangleF(X(bb[0]),Y(bb[3]),Dim(bb[2]-bb[0]),Dim(bb[3]-bb[1])),new RectangleF(0,0,heat.Width,heat.Height),GraphicsUnit.Pixel);
     g.PixelOffsetMode=PixelOffsetMode.Default;
    }
    using var font=ui.F(8,true);using var badge=ui.F(9,true);
    using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
    using var tag=new SolidBrush(Color.FromArgb(209,12,36,48));using var outline=new Pen(Color.FromArgb(165,187,218,204),1);
    string label=$"{ui.layer.Text}    ·    {box[2]-box[0]:0.##} × {box[3]-box[1]:0.##} mm    ·    {zoom*100:0}%";
    var sz=g.MeasureString(label,font);
    var taken=new List<RectangleF>{new(8,8,sz.Width+18,sz.Height+12)};
    var boxN=RectangleF.Empty;string netTitle="";
    if(selectedName!=""){
     var net=ui.CurrentNet;
     string note=net!=null&&!net.areas.ContainsKey(ui.layer.Text)?"  ·  本层无标注":"";
     netTitle=selectedName+note;float w=Math.Min(Width-ui.S(16),g.MeasureString(netTitle,badge).Width+ui.S(20));
     boxN=new RectangleF(Width-w-10,10,w,sz.Height+9);
     if(boxN.Left<sz.Width+35)boxN.Y=22+sz.Height;
     taken.Add(boxN);
    }
    if(heat==null){
     void Reserve(Contact c,bool ground,int direction){
      if(c==null||c.layer!=ui.layer.Text)return;
      int r=ui.S(14);
      taken.Add(new RectangleF(X(c.x)+direction*ui.S(19)-r,Y(c.y)+ui.S(ground?17:-17)-r,2*r,2*r));
     }
     int ci=0;foreach(var c in ui.Contacts().Take(ui.cfg.loop?4:2)){Reserve(c,ci>1,ci==0||ci==3?-1:1);ci++;}
     foreach(var branch in ui.cfg.branches){Reserve(branch.plus,false,-1);if(ui.cfg.loop)Reserve(branch.minus,true,-1);}
     using var netFont=ui.F(8,true);LabelsForNets(g,taken,netFont);
    }
    if(heat==null&&(ui.labels.Checked||selected!=null)){
     foreach(var p in b.items.Where(p=>p.x.HasValue&&p.layer==ui.layer.Text&&(ui.labels.Checked||p==selected)).OrderByDescending(p=>p==selected?4:p.kind=="芯片"?3:p.kind=="连接器"?2:p.kind=="晶体管"?1:0)){
      bool highlight=p==selected;
      if(selectedName!=""&&!highlight)continue;
      if(detailed&&ui.namesCheck.Checked&&scale<9&&!highlight&&p.kind is not ("芯片" or "稳压器"))continue;
      if(detailed&&scale<9&&!highlight&&p.kind is not ("芯片" or "连接器" or "晶体管" or "稳压器" or "电感 / 磁性"))continue;
      float x=X(p.x.Value),y=Y(p.y.Value);if(x<0||x>Width||y<0||y>Height)continue;
      var pins=p.pins.Where(t=>t.x.HasValue).ToList();
      if(pins.Count!=0){
       float x1=X(pins.Min(t=>t.x.Value))-Dim(.9),x2=X(pins.Max(t=>t.x.Value))+Dim(.9);
       float y1=Y(pins.Max(t=>t.y.Value))-Dim(.9),y2=Y(pins.Min(t=>t.y.Value))+Dim(.9);
       if(!highlight&&ui.namesCheck.Checked&&ui.network.containsNames&&taken.Any(t=>t.IntersectsWith(new RectangleF(x1,y1,x2-x1,y2-y1))))continue;
       if(x2-x1>6&&y2-y1>6)g.DrawRectangle(highlight?Pens.White:outline,x1,y1,x2-x1,y2-y1);
       y=y1;
      }
      if(taken.Count>400)break;
      var size=g.MeasureString(p.id,font);
      var rect=new RectangleF(x-size.Width/2,y-size.Height-2,size.Width+2,size.Height+1);
      if(highlight){rect.X=X(markX)+ui.S(13);rect.Y=Y(markY)-rect.Height/2;}
      if(rect.Left<0||rect.Top<0||rect.Right>Width||rect.Bottom>Height||taken.Any(r=>r.IntersectsWith(rect)))continue;
      g.FillRectangle(highlight?Brushes.Gold:tag,rect);g.DrawString(p.id,font,highlight?dark:Brushes.White,rect,fmt);taken.Add(rect);
     }
     if(selected!=null&&selected.layer==ui.layer.Text){
      float x=X(markX),y=Y(markY),r=ui.S(9);
      using var marker=new Pen(Color.Gold,2);
      g.DrawEllipse(Pens.Black,x-r-1,y-r-1,2*r+2,2*r+2);g.DrawEllipse(marker,x-r,y-r,2*r,2*r);
     }
    }
    void Mark(Contact c,string text,bool ground,int direction){
     if(c==null||c.layer!=ui.layer.Text)return;
     float x=X(c.x),y=Y(c.y),dx=direction*ui.S(19),dy=ui.S(ground?17:-17),r=ui.S(text.Length>1?14:11);
     using var brush=new SolidBrush(ground?Color.FromArgb(132,204,253):Color.FromArgb(255,205,95));
     g.DrawLine(Pens.White,x,y,x+dx,y+dy);g.DrawEllipse(Pens.White,x-4,y-4,8,8);
     x+=dx;y+=dy;g.FillEllipse(brush,x-r,y-r,r*2,r*2);g.DrawEllipse(Pens.Black,x-r,y-r,r*2,r*2);g.DrawString(text,badge,dark,x,y,fmt);
    }
    int idx=0;
    foreach(var contact in ui.Contacts().Take(ui.cfg.loop?4:2)){Mark(contact,"ABCD"[idx].ToString(),idx>1,idx==0||idx==3?-1:1);idx++;}
    idx=2;foreach(var tap in ui.cfg.branches){Mark(tap.plus,"B"+idx,false,-1);if(ui.cfg.loop)Mark(tap.minus,"C"+idx,true,-1);idx++;}
    g.FillRectangle(tag,10,10,sz.Width+14,sz.Height+8);g.DrawString(label,font,Brushes.White,17,14);
    if(selectedName!=""){
     using var badgeBrush=new SolidBrush(Color.FromArgb(114,248,211));
     using var clipped=new StringFormat(fmt){Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
     g.FillRectangle(badgeBrush,boxN);g.DrawString(netTitle,badge,dark,boxN,clipped);
    }
    if(heat!=null&&part!=null){
     var p=part;var power=ui.map.SelectedIndex==3;
     string max=ui.map.SelectedIndex switch{1=>$"{p.maxMv:G4} mV",2=>$"{p.peakJ:G4} A/mm²",_=>$"{p.peak:G4} mW/mm²"};
     int x=ui.S(36),y=Height-ui.S(24),len=ui.S(162);
     g.FillRectangle(tag,6,y-6,ui.S(353),ui.S(26));g.DrawString("0",font,Brushes.White,ui.S(17),y-2);
     var palette=power?new[]{0x142943,0x116276,0x00aa96,0xe5c855,0xfa7840,0xd63841}:new[]{0x214f96,0x168ea9,0x12bb9a,0xe7cf59,0xfd9c46,0xe34f37};
     using var gradient=new LinearGradientBrush(new Rectangle(x,y,len,10),Color.Blue,Color.Red,0f);
     gradient.InterpolationColors=new ColorBlend{Colors=palette.Select(c=>Color.FromArgb(c|unchecked((int)0xff000000))).ToArray(),Positions=[0,.2f,.4f,.6f,.8f,1]};
     g.FillRectangle(gradient,x,y+2,len,ui.S(10));g.DrawString(max,font,Brushes.White,x+len+9,y-2);
    }
   }
  }
 }
}


