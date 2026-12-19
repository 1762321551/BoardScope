using static BoardScope.Files;
using System.Xml;
using System.Xml.Linq;
namespace BoardScope;
// Preview only. Keep IPC-2581 geometry out of the resistance solver.
static partial class Cadence {
 static List<Film> IpcLayers(string tmp,string selected,string tool,BoardLayer[] stack,List<Hole> holes,Board b){
  Check(File.Exists(tool),"未找到 IPC-2581 输出工具");
  Run(tool,tmp,"-u","MILLIMETER","-f","1.04","-l","-R","-O","-I","-U","-o","layout.xml",selected);
  string path=Path.Combine(tmp,"layout.xml");
  using var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=70_000_000});
  var doc=XDocument.Load(reader);
  foreach(var elem in doc.Descendants())elem.Name=elem.Name.LocalName;
  string Attr(XElement e,string name)=>(string)e?.Attribute(name)??"";
  double Number(XElement e,string name)=>Must(Attr(e,name));
  Check(doc.Descendants("DictionaryStandard").All(e=>Attr(e,"units")=="MILLIMETER"),"中间文件的单位不符");
  var shapes=doc.Descendants("EntryStandard").ToDictionary(e=>Attr(e,"id"),e=>e.Elements().First());
  var lines=doc.Descendants("EntryLineDesc").ToDictionary(e=>Attr(e,"id"),e=>Number(e.Element("LineDesc"),"lineWidth"));
  var result=new List<Film>();
  List<double> PathOf(XElement poly){
   var pts=new List<double>();
   foreach(var node in poly.Elements().Where(p=>p.Name.LocalName is "PolyBegin" or "PolyStepCurve" or "PolyStepSegment")){
    double x=Number(node,"x"),y=Number(node,"y");
    if(node.Name=="PolyStepCurve"&&pts.Count>1){
     double h=Number(node,"centerX"),k=Number(node,"centerY"),r=Math.Sqrt(Math.Pow(x-h,2)+Math.Pow(y-k,2));
     double a=Math.Atan2(pts[^1]-k,pts[^2]-h),sweep=Math.Atan2(y-k,x-h)-a;
     if(Attr(node,"clockwise")=="true"){if(sweep>=0)sweep-=2*Math.PI;}else if(sweep<=0)sweep+=2*Math.PI;
     int steps=Math.Clamp((int)Math.Ceiling(Math.Abs(sweep)*Math.Sqrt(r/.018)),2,160);
     for(int i=1;i<steps;i++){double t=a+sweep*i/steps;pts.Add(h+r*Math.Cos(t));pts.Add(k+r*Math.Sin(t));}
    }
    pts.Add(x);pts.Add(y);Check(pts.Count<4000000,"图形顶点过多");
   }
   return pts;
  }
  void DrawLine(Film g,List<double> pts,double width,string net){
   for(int i=0;i+3<pts.Count;i+=2)g.Add("l",[pts[i],pts[i+1],pts[i+2],pts[i+3],width],false,net);
  }
  var edge=new Film{name="板框",role="outline"};
  foreach(var poly in doc.Descendants("Profile").Elements().Where(t=>t.Name=="Polygon"||t.Name=="Cutout"))DrawLine(edge,PathOf(poly),.05,"");
  int displayed=0;
  foreach(var spec in stack){
   var layer=doc.Descendants("LayerFeature").FirstOrDefault(e=>Attr(e,"layerRef")==spec.name);
   if(layer==null)continue;
   var film=new Film{name=spec.name,side=spec.side,order=spec.index,role="preview"};
   foreach(var elem in layer.Descendants().Where(e=>e.Name=="Features"||e.Name=="Pad").OrderBy(e=>e.Element("Contour")!=null?0:1)){
    var loc=elem.Element("Location");
    double h=loc==null?0:Number(loc,"x"),k=loc==null?0:Number(loc,"y");
    var transform=elem.Element("Xform");
    double angle=Num(Attr(transform,"rotation"))*Math.PI/180,c=Math.Cos(angle),s=Math.Sin(angle);
    int flip=Attr(transform,"mirror")=="true"?-1:1;
    var net=Attr(elem.Parent,"net");
    List<double> Move(List<double> data){
     for(int j=0;j+1<data.Count;j+=2){
      double u=flip*data[j],v=data[j+1];data[j]=h+u*c-v*s;data[j+1]=k+u*s+v*c;
     }
     return data;
    }
    var pin=elem.Element("PinRef");var id=pin==null?"":Attr(pin,"componentRef")+"."+Attr(pin,"pin");
    foreach(var sub in elem.Elements()){
     XElement draw=sub;
     if(sub.Name=="StandardPrimitiveRef"&&!shapes.TryGetValue(Attr(sub,"id"),out draw))continue;
     switch(draw.Name.LocalName){
      case "Polyline":
       if(lines.TryGetValue(Attr(draw.Element("LineDescRef"),"id"),out var width))DrawLine(film,Move(PathOf(draw)),width,net);
       break;
      case "Contour":
       foreach(var ring in draw.Elements().Where(x=>x.Name=="Polygon"||x.Name=="Cutout")){
        var vertices=Move(PathOf(ring));if(vertices.Count>=6)film.Add("p",vertices.ToArray(),ring.Name=="Cutout",net,id);
       }
       break;
      case "RectCenter":case "RectRound":case "Oval":{
       var u=Number(draw,"width")/2;var v=Number(draw,"height")/2;
       film.Add("p",Move([-u,-v,u,-v,u,v,-u,v]).ToArray(),false,net,id);
       break;
      }
      case "Circle":film.Add("c",[h,k,Number(draw,"diameter")],false,net,id);break;
     }
    }
   }
   if(film.shapes.Count>0){result.Add(film);displayed+=film.shapes.Count;}
  }
  Check(displayed>0&&result.Any(t=>t.side is "top" or "bottom"),"IPC 文件无可见的外层图形");
  if(edge.shapes.Count>0)result.Add(edge);
  b.Note("IPC-2581 仅预览常见走线、面铜和焊盘，圆角以矩形示意。请在导入信息中检查可见层数。");
  return result;
 }
}
