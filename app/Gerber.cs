using static BoardScope.Files;
namespace BoardScope;
static class Gerber {
 static readonly Regex xy=new(@"([XYIJDG])([+-]?(?:\d+\.?\d*|\.\d+))",RegexOptions.Compiled);
 static readonly Regex Fmt=new(@"^FS([LT]?)([AI])X(\d)(\d)Y(\d)(\d)");
 static readonly Regex Add=new(@"^ADD(\d+)([^,]+)(?:,(.*))?");
 static Film Detect(string path,string s){
  var f=new Film{file=Path.GetFileName(path),name=Stem(path)};
  var n=Path.GetFileName(path).ToUpperInvariant();
  var attr=Regex.Match(s,@"(?i)TF\.FileFunction,([^*%]+)").Groups[1].Value;
  var m=Regex.Match(attr,@"(?i)^Copper,L(\d+),(\w+)");
  if(m.Success){
   f.order=int.Parse(m.Groups[1].Value);f.side=m.Groups[2].Value.ToLowerInvariant() switch{"top"=>"top","bot" or "bottom"=>"bottom",_=>"inner"};
   f.name=f.side=="top"?"F.Cu":f.side=="bottom"?"B.Cu":"In"+(f.order-1)+".Cu";
  }else if(Regex.IsMatch(attr,"(?i)Profile")||Regex.IsMatch(n,@"EDGE[_. -]?CUTS|OUTLINE|\.GKO$|\.GML$|\.GM[1-9]$|BOARD[_-]?SHAPE"))f.role="outline";
  else if(attr!=""||Regex.IsMatch(n,@"SOLDER|SILK|LEGEND|MASK|PASTE|PADS_|ASSEMBLY|FABRICATION|DRILL|STENCIL|\.G[TB][SOP]$|\.G[DT]D$"))f.role="other";
  else if(Regex.IsMatch(n,@"(BOTTOM|B[_\-.]CU|\.GBL$|BOT[_\-\.])")){f.side="bottom";f.order=1000;}
  else if(Regex.IsMatch(n,@"(TOP|F[_\-.]CU|\.GTL$)")){f.side="top";f.order=1;}
  else if(Regex.Match(n,@"(?:_L|\.G|IN|LAYER|INNER[_-]?)(\d+)") is {Success:true} inner){f.side="inner";f.order=int.Parse(inner.Groups[1].Value);}
  else {f.side="unknown";f.role="unknown";}
  return f;
 }
 record Aperture(string code,double[] v);
 static double[] Rot(double[] p,double deg,double x,double y){
  double a=deg*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);
  for(int i=0;i<p.Length;i+=2){double u=p[i],v=p[i+1];p[i]=x+u*c-v*s;p[i+1]=y+u*s+v*c;}return p;
 }
 public static void Read(Board board,string path,bool source=true,bool native=false){
  if(source)board.Source(path);
  string text=Text(path);var f=Detect(path,text);board.layers.Add(f);
  if(text.Length>60_000_000)throw new Exception("文件过大，请分层导入。");
  int xi=2,xd=4,yi=2,yd=4,mode=1,op=2,tool=0;
  bool trailing=false,region=false,clear=false,hasFmt=false,hasUnits=false,oneQuadrant=false,ended=false;
  double scale=1,x=0,y=0;
  var aps=new Dictionary<int,Aperture>();var macros=new Dictionary<string,string[]>();
  var poly=new List<double>();string net="",rid="",pin="",func="";int regions=0;
  double Coord(string s,int i,int d){
   if(s.Contains('.'))return Must(s)*scale;
   int sign=s.StartsWith('-')?-1:1;string digits=s.TrimStart('-','+');
   if(digits.Length>i+d)f.Problem("坐标长度与 FS 不符");
   if(trailing)digits=digits.PadRight(i+d,'0');return sign*Must(digits)*scale/Math.Pow(10,d);
  }
  void Flash(double X,double Y){
   if(!aps.TryGetValue(tool,out var ap)){f.Problem("未定义光圈 D"+tool);return;}
   var v=ap.v;double V(int j)=>v.Length>j?v[j]*scale:0;
   string key=rid==""?"":rid+"."+pin;
   double w=V(0),h=V(1);int hidx=0;
   switch(ap.code){
    case "C":f.Add("c",[X,Y,w],clear,net,key);hidx=1;break;
    case "R":case "O":f.Add(ap.code=="R"?"r":"o",[X,Y,w,h],clear,net,key);hidx=2;break;
    case "P":{
     int n=(int)v[1];if(n<3||n>256)throw new Exception("多边形光圈边数无效");
     var pts=Enumerable.Range(0,n).SelectMany(j=>new[]{w/2*Math.Cos(2*Math.PI*j/n),w/2*Math.Sin(2*Math.PI*j/n)}).ToArray();
     f.Add("p",Rot(pts,v.Length>2?v[2]:0,X,Y),clear,net,key);hidx=3;break;}
    default:{
     if(!macros.TryGetValue(ap.code,out var expr)){f.Problem("未知宏 "+ap.code);return;}
     if(ap.code.Equals("RoundRect",StringComparison.OrdinalIgnoreCase)&&v.Length>=9&&expr.Length==9&&expr[0].StartsWith("4,1,4,")&&expr.Skip(1).Take(4).All(q=>q.StartsWith("1,1,"))&&expr.Skip(5).All(q=>q.StartsWith("20,1,"))){
      double r=V(0);var pts=Enumerable.Range(1,8).Select(V).ToArray();var seg=new List<double>();
      for(int j=0;j<4;j++){
       int prev=(j+3)%4,next=(j+1)%4;
       var ax=pts[j*2];var ay=pts[j*2+1];
       double aa=Math.Atan2(pts[prev*2+1]-ay,pts[prev*2]-ax),bb=Math.Atan2(pts[next*2+1]-ay,pts[next*2]-ax);
       if(Math.Abs(pts[next*2+1]-ay)+Math.Abs(pts[next*2]-ax)<1e-9||Math.Abs(pts[prev*2+1]-ay)+Math.Abs(pts[prev*2]-ax)<1e-9){seg.Clear();break;}
       double delta=Math.Atan2(Math.Sin(bb-aa),Math.Cos(bb-aa));double a=aa-Math.Sign(delta)*Math.PI/2;
       for(int q=0;q<=10;q++){
        double phi=a-Math.Sign(delta)*q*Math.PI/20;
        seg.Add(ax+r*Math.Cos(phi));seg.Add(ay+r*Math.Sin(phi));
       }
      }
      if(seg.Count>0){
       var q=Rot(seg.ToArray(),0,X,Y);
       f.Add("p",q,clear,net,key);w=pts.Where((p,i)=>i%2==0).Max()-pts.Where((p,i)=>i%2==0).Min()+2*r;
       h=pts.Where((p,i)=>i%2==1).Max()-pts.Where((p,i)=>i%2==1).Min()+2*r;break;
      }
      var line=pts.Chunk(2).ToArray();double dx=line[0][0]-line[2][0],dy=line[0][1]-line[2][1];
      f.Add("l",[X+line[0][0],Y+line[0][1],X+line[2][0],Y+line[2][1],2*r],clear,net,key);w=h=2*r;break;
     }
     foreach(string e in expr){
      string[] q=e.Split(',');
      if(q.Length<3||q[1]!="1"||e.Contains('$')){f.Problem("复杂宏 "+ap.code);continue;}
      if(q[0]=="4"&&int.TryParse(q[2],out var n)&&n is >=3 and <=3000&&q.Length==6+2*n){
       var pts=q.Skip(3).Take(2*n).Select(a=>Must(a)*scale).ToArray();
       f.Add("p",Rot(pts,Must(q[^1]),X,Y),clear,net,key);w=pts.Where((a,k)=>k%2==0).Max()-pts.Where((a,k)=>k%2==0).Min();h=0;
      }else if(q[0]=="1"&&q.Length is 5 or 6){
       var center=Rot([Must(q[3])*scale,Must(q[4])*scale],q.Length>5?Must(q[5]):0,X,Y);
       w=Must(q[2])*scale;f.Add("c",[center[0],center[1],w],clear,net,key);
      }else f.Problem("未支持宏 "+ap.code);
     }
     break;}
   }
   if(hidx>0&&v.Length>hidx&&v[hidx]>0)f.Problem("带孔光圈，需正片重导");
   if(rid!=""&&Valid(rid)&&pin!=""&&f.role=="copper"&&!clear){
    if(native&&board.byId.TryGetValue(rid,out var part)){
     var pt=part.pins.FirstOrDefault(p=>p.no==pin&&p.x.HasValue&&Math.Abs(p.x.Value-X)<.015&&Math.Abs(p.y.Value-Y)<.015);
     if(pt!=null){pt.name=First(pt.name,func);if(pt.diameter<=0)pt.diameter=h>0?Math.Min(w,h):w;}
    }else if(!native){
     var p=board.Get(rid,"Gerber X2");
     var existing=p.pins.FirstOrDefault(q=>q.no==pin&&q.x.HasValue&&Math.Abs(q.x.Value-X)<.015&&Math.Abs(q.y.Value-Y)<.015);
     if(existing==null)p.Pin(pin,net,func,X,Y,f.name,h>0?Math.Min(w,h):w);
     else if(existing.net!=net&&net!=""&&existing.net!="")board.Note(rid+"."+pin+" 网络与光绘不一致，已保留原值。");
    }
   }
  }
  void EndPoly(){
   if(poly.Count>=6){if(regions++>0)f.Problem("多轮廓区域需复核");f.Add("p",poly.ToArray(),clear,net);}
   poly.Clear();
  }
  void CoordCmd(string s){
   if(s.StartsWith("G04")||s.StartsWith("G4 ")||s.StartsWith("G4#"))return;
   if(s=="M02"||s=="M2"){ended=true;return;}
   if(s=="M00"||s=="M01"||s=="G54")return;
   double u=x,v=y,i=0,j=0;bool move=false;int n=0;
   foreach(Match a in xy.Matches(s)){
    n+=a.Length;
    var t=a.Groups[2].Value;
    switch(a.Groups[1].Value){
     case "X":u=Coord(t,xi,xd);move=true;break;
     case "Y":v=Coord(t,yi,yd);move=true;break;
     case "I":i=Coord(t,xi,xd);move=true;break;
     case "J":j=Coord(t,yi,yd);move=true;break;
     case "G":switch((int)Must(t)){
      case 1:mode=1;break;case 2:mode=2;break;case 3:mode=3;break;
      case 36:region=true;regions=0;poly.Clear();break;case 37:EndPoly();region=false;break;
      case 75:oneQuadrant=false;break;case 74:oneQuadrant=true;break;
      case 70:scale=25.4;hasUnits=true;break;case 71:scale=1;hasUnits=true;break;
      case 54:case 55:case 90:break;
      default:f.Problem("G"+t);break;
     }break;
     case "D":int d=(int)Must(t);if(d>=10)tool=d;else{op=d;if(d==3)move=true;}break;
    }
   }
   if(n!=s.Length)f.Problem("未知指令 "+s[..Math.Min(18,s.Length)]);
   if(!move)return;
   if(op==2){if(region){EndPoly();poly.Add(u);poly.Add(v);}}
   else if(op==3)Flash(u,v);
   else if(op==1){
    double stroke=0;
    if(!region){
     if(!aps.TryGetValue(tool,out var ap)||ap.v.Length==0)f.Problem("缺少绘图光圈");
     else{stroke=ap.v[0]*scale;if(ap.code!="C")f.Problem("非圆形绘图光圈");}
    }
    void Step(double a,double b){
     if(region){if(poly.Count==0){poly.Add(x);poly.Add(y);}poly.Add(a);poly.Add(b);}
     else if(stroke>0)f.Add("l",[x,y,a,b,stroke],clear,net);
     x=a;y=b;
    }
    if(mode==1)Step(u,v);
    else{
     double cx=x+i,cy=y+j,r=Math.Sqrt(i*i+j*j),delta=0,start=0;
     double arc(double ax,double ay){
      start=Math.Atan2(y-ay,x-ax);
      double ang=Math.Atan2(v-ay,u-ax)-start;
      if(mode==3&&ang<=1e-10)ang+=Math.PI*2;if(mode==2&&ang>=-1e-10)ang-=Math.PI*2;
      return ang;
     }
     if(oneQuadrant){
      double best=double.PositiveInfinity;
      foreach(int si in new[]{1,-1})foreach(int sj in new[]{1,-1}){
       double tx=x+si*i,ty=y+sj*j,err=Math.Abs(Math.Sqrt((u-tx)*(u-tx)+(v-ty)*(v-ty))-r);
       if(err<best&&Math.Abs(arc(tx,ty))<=Math.PI*.501){best=err;cx=tx;cy=ty;}
      }
      if(best>.005)f.Problem("单象限弧中心不确定");
     }
     delta=arc(cx,cy);
     if(r<1e-7||Math.Abs(Math.Sqrt((u-cx)*(u-cx)+(v-cy)*(v-cy))-r)>.01)f.Problem("圆弧端点不闭合");
     int pieces=Math.Clamp((int)Math.Ceiling(Math.Abs(delta)*Math.Sqrt(Math.Max(r,.001)/.008)),3,1600);
     for(int k=1;k<pieces;k++){double ang=start+delta*k/pieces;Step(cx+r*Math.Cos(ang),cy+r*Math.Sin(ang));}
     Step(u,v);
    }
   }else f.Problem("D"+op);
   x=u;y=v;
  }
  void Param(string a){
   if(a.StartsWith("FS")){
    var m=Fmt.Match(a);if(!m.Success){f.Problem("坐标格式错误");return;}
    if(m.Groups[2].Value!="A")f.Problem("增量坐标");
    trailing=m.Groups[1].Value=="T";xi=int.Parse(m.Groups[3].Value);xd=int.Parse(m.Groups[4].Value);yi=int.Parse(m.Groups[5].Value);yd=int.Parse(m.Groups[6].Value);hasFmt=true;
   }else if(a is "MOIN" or "MOMM"){hasUnits=true;scale=a=="MOIN"?25.4:1;}
   else if(a=="LPD")clear=false;else if(a=="LPC")clear=true;
   else if(a.StartsWith("ADD")){
    var m=Add.Match(a);if(!m.Success){f.Problem("光圈格式错误");return;}
    aps[int.Parse(m.Groups[1].Value)]=new(m.Groups[2].Value,m.Groups[3].Value.Split('X',StringSplitOptions.RemoveEmptyEntries).Select(Must).ToArray());
   }else if(a.StartsWith("TO.P,")){string[] z=a.Split(',');rid=z.ElementAtOrDefault(1)??"";pin=z.ElementAtOrDefault(2)??"";func=z.ElementAtOrDefault(3)??"";}
   else if(a.StartsWith("TO.N,"))net=a[5..];
   else if(a=="TD"){rid=pin=net=func="";}
   else if(a=="TD.N")net="";
   else if(a=="TD.P"){rid=pin=func="";}
   else if(a.StartsWith("TF.FilePolarity,Negative",StringComparison.OrdinalIgnoreCase))f.Problem("负片层");
   else if(a.StartsWith("TF.")||a.StartsWith("TO.")||a.StartsWith("TA.")||a.StartsWith("TD.")||a.StartsWith("LN")||a.StartsWith("IN"))return;
   else if(a is "IPPOS" or "IR0" or "MIA0B0" or "ASAXBY" or "LMN" or "LR0" or "LS1" or "SR"||Regex.IsMatch(a,@"^(OFA0(\.0+)?B0(\.0+)?|SFA1(\.0+)?B1(\.0+)?)$"))return;
   else f.Problem("暂不支持 %"+a[..Math.Min(a.Length,24)]);
  }
  try{
   for(int u=0;u<text.Length;){
    if(char.IsWhiteSpace(text[u])){u++;continue;}
    bool parm=text[u]=='%';if(parm)u++;
    int k=text.IndexOf(parm?'%':'*',u);if(k<0){f.Problem("文件不完整");break;}
    string line=text[u..k].Replace("\r","").Replace("\n","").Trim();u=k+1;
    if(line=="")continue;
    if(parm){
     var seq=line.Split('*',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
     if(seq.Length==0)continue;
     if(seq[0].StartsWith("AM"))macros[seq[0][2..]]=seq.Skip(1).Where(s=>!s.StartsWith("0")).Select(s=>s.Replace(" ","")).ToArray();
     else foreach(var a in seq)Param(a);
    }else if(line.StartsWith("G04 #@! "))Param(line[8..].Trim());
    else CoordCmd(line.Replace(" ",""));
   }
   if(!hasFmt||!hasUnits)f.Problem("缺少坐标格式或单位");
   if(!ended||region)f.Problem("文件未完整结束");
  }catch(Exception e){f.Problem(e.Message);}
  if(f.role=="unknown")board.Note(f.name+" 未注明图层用途，确认是正片铜层后才能参与求解。");
 }
 public static void Drill(Board b,string path){
  b.Source(path);
  string s=Text(path);string n=Path.GetFileName(path);
  if(s.StartsWith("A!DRILL_HOLE_TYPE!")){
   foreach(var row in s.Split('\n').Where(t=>t.StartsWith("S!"))){
    var q=row.Split('!');if(q.Length<15||q[1]!="CIRCLE_DRILL"||Num(q[2])<=0)continue;
    b.holes.Add(new(Must(q[8]),Must(q[9]),Must(q[2]),q[5]=="PLATED",q[11],q[12]));
   }
   b.Note("Cadence 钻孔报告按毫米读取，假定贯穿孔。");return;
  }
  bool npth=Regex.IsMatch(n,"(?i)NPTH|NONPLAT")||s.Contains("FileFunction,NonPlated");
  bool explicitP=Regex.IsMatch(n,"(?i)PTH|PLATED")||s.Contains("FileFunction,Plated");
  double scale=0,d=0,x=0,y=0;int dec=-1,whole=0;bool padEnd=false;
  var sizes=new Dictionary<int,(double d,bool plated)>();bool nextPlate=explicitP&&!npth;
  var span=Regex.Match(s,@"FileFunction,(?:Non)?Plated,(\d+),(\d+)");
  var format=Regex.Match(s,@"(?i)(?:FILE_FORMAT\s*=\s*|FORMAT=\{)(\d)[:.](\d)");
  if(format.Success){whole=int.Parse(format.Groups[1].Value);dec=int.Parse(format.Groups[2].Value);}
  bool plated=false,unmarked=false;
  var local=new List<Hole>();
  foreach(string raw in s.Split('\n')){
   string t=raw.Trim().ToUpperInvariant().Replace(" ","");
   if(t.StartsWith(";")){
    if(t.Contains("APERFUNCTION,NONPLATED"))nextPlate=false;
    else if(t.Contains("APERFUNCTION,PLATED"))nextPlate=true;
    continue;
   }
   if(t.StartsWith("METRIC")||t.StartsWith("INCH")||t=="M71"||t=="M72"){
    scale=t.StartsWith("METRIC")||t=="M71"?1:25.4;padEnd=t.Contains(",LZ");
    var m=Regex.Match(t,@"(0+)\.(0+)");if(m.Success){whole=m.Groups[1].Length;dec=m.Groups[2].Length;}continue;
   }
   if(t.Contains("G85")||t.StartsWith("G00")||t.StartsWith("G01")||t.StartsWith("G02")||t.StartsWith("G03")||t.StartsWith("G91")||t.StartsWith("R")||t.StartsWith("ICI,ON")){b.Note(n+" 有槽孔、铣削或增量指令，已忽略该钻孔文件。");return;}
   var tool=Regex.Match(t,@"^T(\d+)(?:[^C]*C(\d*\.?\d+))?");
   if(tool.Success){
    int id=int.Parse(tool.Groups[1].Value);
    if(tool.Groups[2].Success)sizes[id]=(Num(tool.Groups[2].Value)*scale,nextPlate);
    (d,plated)=sizes.GetValueOrDefault(id);continue;
   }
   if(!t.StartsWith("X")&&!t.StartsWith("Y"))continue;
   if(d<=0||scale==0){b.Note(n+" 缺少刀具或单位定义，未导入。");return;}
   foreach(Match m in xy.Matches(t)){
    string z=m.Groups[2].Value;double v;
    if(z.Contains('.'))v=Must(z)*scale;
    else{
     if(dec<0){b.Note(n+" 无小数点且缺少明确位数，请导出十进制 Excellon。");return;}
     string val=z.TrimStart('+','-');if(padEnd)val=val.PadRight(whole+dec,'0');
     v=Must(val)*scale/Math.Pow(10,dec)*(z.StartsWith('-')?-1:1);
    }
    if(m.Groups[1].Value=="X")x=v;else if(m.Groups[1].Value=="Y")y=v;
   }
   if(!plated&&!npth&&!s.Contains("AperFunction,NonPlated"))unmarked=true;
   local.Add(new(x,y,d,plated,span.Success?"L"+span.Groups[1].Value:"",span.Success?"L"+span.Groups[2].Value:""));
  }
  b.holes.AddRange(local);if(unmarked)b.Note(n+" 未注明 PTH，按非金属化孔处理。请分开导出 PTH 与 NPTH。");
 }
}
