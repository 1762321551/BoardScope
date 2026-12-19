using static BoardScope.Files;
using System.Drawing.Drawing2D;
namespace BoardScope;
public sealed partial class Shell{
 sealed partial class Desktop{
  sealed partial class BoardView{
   readonly List<(RectangleF box,string net)> netBadges=new();
   Label tip;
   NetIndex.Sheet Sheet=>ui.network?.sheets.GetValueOrDefault(ui.layer.Text);
   string Active=>ui.BoardMode?ui.activeNet:"";
   public void ClearPart()=>selected=null;
   public void FitNet(NetIndex.Net n){
    if(!n.areas.TryGetValue(ui.layer.Text,out var box))return;
    selected=null;zoom=1;offsetX=offsetY=0;Transform();
    double max=Math.Min((Width-ui.S(92))/Math.Max(box.width,6),(Height-ui.S(82))/Math.Max(box.height,6));
    zoom=Math.Clamp(max/scale,1,30);Transform();
    if(zoom>1){offsetX=Width*.5-X(box.x);offsetY=Height*.5-Y(box.y);}
    Transform();RefreshImage();
   }
   public void HideHover(){
    if(tip!=null)tip.Visible=false;
   }
   protected override void OnMouseLeave(EventArgs e){
    base.OnMouseLeave(e);HideHover();ui.NetStatus();
   }
   protected override void OnResize(EventArgs e){
    base.OnResize(e);HideHover();netBadges.Clear();
   }
   (string name,string id) Probe(int px,int py){
    if(Sheet is not {} s)return ("","");
    foreach(var (rect,name) in netBadges)if(rect.Contains(px,py))return(name,"");
    double x=(px-cx)/scale,y=(cy-py)/scale;
    var f=s.Hit(x,y);
    if(f?.clear==true)return ("","");
    string net=f?.Name??"";
    if(Floating(net))net="";
    if(s.hasNames&&net=="")return ("","");
    var point=net==""?null:net;
    double best=net!=""?Math.Max(.06,Math.Min(.85,ui.S(8)/scale)):Math.Min(.29,ui.S(4)/scale);
    string pin=f?.pin??"";
    foreach(var v in s.pins){
     if(point!=null&&v.t.net!=point)continue;
     double dx=x-v.t.x.Value,dy=y-v.t.y.Value,d2=dx*dx+dy*dy;
     if(d2>=best*best)continue;
     if(point==null&&f!=null&&f.kind!="p"&&f.kind!="l"&&!NetIndex.Box(f).Includes(v.t.x.Value,v.t.y.Value))continue;
     if(point==null&&ui.b.mismatchedDrill)continue;
     best=Math.Sqrt(d2);pin=v.label;net=v.t.net;
    }
    return(net,pin);
   }
   string HoverAt(int px,int py){
    if(!ui.BoardMode||ui.pick>=0||!ui.network.containsNames){HideHover();return "";}
    var (name,id)=Probe(px,py);
    if(name==""){HideHover();return "";}
    if(tip==null){
     tip=new Label{Visible=false,AutoSize=true,Font=ui.F(9,true),BackColor=Color.FromArgb(226,255,244),ForeColor=Color.FromArgb(7,64,66),UseMnemonic=false,Padding=new Padding(ui.S(7),ui.S(4),ui.S(7),ui.S(4)),BorderStyle=BorderStyle.FixedSingle};
     Controls.Add(tip);
    }
    string text=name+(id==""?"":"    ·    "+id);
    if(tip.Text!=text){tip.MaximumSize=new Size(Math.Max(80,Width-ui.S(14)),0);tip.Text=text;}
    var size=tip.PreferredSize;
    int gap=ui.S(13),left=Math.Clamp(px+gap,4,Math.Max(4,Width-size.Width-4));
    int top=py>=size.Height+gap+4?py-size.Height-gap:py+gap;
    tip.Location=new Point(left,top);tip.Visible=true;tip.BringToFront();
    return text;
   }
   static Color Accent(NetIndex.Net n)=>n.ground?Color.FromArgb(148,215,255):n.power?Color.FromArgb(255,205,117):Color.FromArgb(124,255,216);
   void LabelsForNets(Graphics g,List<RectangleF> taken,Font font){
    if(!ui.BoardMode||Sheet is not {} sheet||ui.pick>=0)return;
    bool locked=Active!="";
    if(locked){
     using var ring=new Pen(Color.FromArgb(108,255,224),1.6f);
     foreach(var p in sheet.pins.Where(z=>z.t.net==Active)){
      float x=X(p.t.x.Value),y=Y(p.t.y.Value),r=(float)Math.Clamp(.35*scale,ui.S(3),ui.S(13));
      g.DrawEllipse(ring,x-r,y-r,2*r,2*r);
     }
    }
    if(!ui.namesCheck.Checked)return;
    var box=b.viewBox;
    bool full=zoom<1.45;
    float margin=ui.S(5);
    using var bg=new SolidBrush(Color.FromArgb(241,7,34,47));
    using var brush=new SolidBrush(Color.White);
    using var light=new Pen(Color.White,1.15f);
    using var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap};
    int maximum=Math.Clamp((int)(Width*(double)Height/Math.Pow(ui.S(full?122:100),2)),4,48);
    int limit=locked?Math.Min(18,maximum+3):maximum;
    var anchors=new List<PointF>();
    bool Tag(NetIndex.Net net,NetIndex.Site site,string label){
     float x=X(site.x),y=Y(site.y);
     if(x<3||y<3||x>Width-3||y>Height-3||site.x<box[0]-.1||site.x>box[2]+.1||site.y<box[1]-.1||site.y>box[3]+.1)return false;
     if(anchors.Any(q=>Math.Abs(q.X-x)<ui.S(25)&&Math.Abs(q.Y-y)<ui.S(18)))return false;
     if(taken.Any(r=>r.Contains(x,y))&&!locked)return false;
     if(site.reference==""&&sheet.At(site.x,site.y)!=net.name)return false;
     if(label.Length>30)label=label[..27]+"…";
     SizeF size=g.MeasureString(label,font);
     float w=(float)Math.Ceiling(size.Width)+ui.S(8),h=(float)Math.Ceiling(size.Height)+ui.S(3);
     float dir=x<Width/2?-1:1,dy=y<Height/2?-1:1;
     var p=new PointF(x,y);
     var candidates=new List<(float x,float y)>();
     if(full){
      float side=dir<0?X(box[0])-ui.S(9)-w:X(box[2])+ui.S(9);
      if(Math.Abs(x-(side+(dir<0?w:0)))<ui.S(96)){
       foreach(var v in new[]{0f,dy,-dy})candidates.Add((side,y-h/2+v*(h+4)));
      }
     }
     foreach(float d in new[]{dir,-dir})foreach(float vertical in new[]{dy,-dy,0}){
      candidates.Add((x+d*ui.S(12)-(d<0?w:0),y-h/2+vertical*(h*.52f+ui.S(6))));
     }
     foreach(float d in new[]{dy,-dy})candidates.Add((x-w/2,y+d*ui.S(14)-(d<0?h:0)));
     foreach(var pos in candidates){
      var rect=new RectangleF(pos.x,pos.y,w,h);
      if(rect.Left<margin||rect.Top<margin||rect.Bottom>Height-margin||rect.Right>Width-margin)continue;
      var pad=RectangleF.Inflate(rect,ui.S(3),ui.S(2));
      if(taken.Any(r=>r.IntersectsWith(pad))||anchors.Any(q=>pad.Contains(q)))continue;
      var q=new PointF(Math.Clamp(x,rect.Left,rect.Right),Math.Clamp(y,rect.Top,rect.Bottom));
      if(!locked&&taken.Any(r=>r.Contains((q.X+x)/2,(q.Y+y)/2)))continue;
      var tone=locked?Color.FromArgb(115,255,218):Accent(net);
      light.Color=Color.FromArgb(225,tone);brush.Color=tone;
      g.DrawLine(light,p,q);g.FillEllipse(brush,x-2.4f,y-2.4f,4.8f,4.8f);
      g.FillRectangle(bg,rect);g.DrawLine(light,rect.Left,rect.Top+1,rect.Left,rect.Bottom-1);
      g.DrawString(label,font,brush,rect,fmt);
      taken.Add(rect);anchors.Add(p);netBadges.Add((rect,net.name));return true;
     }
     return false;
    }
    if(locked){
     var n=ui.CurrentNet;
     if(n==null||!sheet.sites.TryGetValue(n.name,out var list))return;
     foreach(var site in list.Where(v=>v.reference!="").OrderByDescending(v=>selected!=null&&v.x==markX&&v.y==markY)){
      if(netBadges.Count>=limit)break;
      if(!full||n.pins.Count<30)Tag(n,site,site.reference);
     }
     if(netBadges.Count==0)foreach(var site in list)if(Tag(n,site,n.name))break;
     return;
    }
    foreach(var net in ui.network.labels){
     if(netBadges.Count>=limit)break;
     if(!sheet.sites.TryGetValue(net.name,out var sites))continue;
     if(full&&net.generic&&netBadges.Count>=3)continue;
     if(full&&sites.Count>2){
      float left=X(box[0]),right=X(box[2]);
      var outer=sites.Where(s=>Math.Min(X(s.x)-left,right-X(s.x))<ui.S(82)&&s.weight>4).Take(12);
      if(outer.Any(s=>Tag(net,s,net.name)))continue;
     }
     foreach(var site in sites)if(Tag(net,site,net.name))break;
    }
   }
  }
 }
}