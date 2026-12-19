using static BoardScope.Files;
namespace BoardScope;
static partial class Cadence {
 static readonly string FullGeometry="FULL_GEOMETRY CLASS SUBCLASS GRAPHIC_DATA_NAME "+string.Join(" ",Enumerable.Range(1,10).Select(n=>"GRAPHIC_DATA_"+n))+" REFDES PIN_NUMBER NET_NAME";
 // The geometry remains that of the actual photoplot. Display associations never
 // change copper polarity, add polygons or turn on the X2 solver filter.
 internal static void MatchArtwork(Board b,string[][] source,double unit){
  if(b.mismatchedDrill||!(unit>0))return;
  var rows=source.Where(r=>r.Length>16&&r[1] is "ETCH" or "VIA CLASS" or "PIN").ToLookup(r=>r[2]);
  int matched=0,total=0,segments=0,tracks=0;
  var coverage=new HashSet<string>();
  foreach(var film in b.layers.Where(l=>l.role=="copper")){
   var map=new Dictionary<(string,int,int,int,int,int),string>();
   var vertices=new Dictionary<(int,int),string>();
   // One tenth of a micron in design coordinates. Require a unique net.
   int Q(double v)=>checked((int)Math.Round(v*10000,MidpointRounding.AwayFromZero));
   (string,int,int,int,int,int) Key(string kind,double x,double y,double u,double v,double w=0){
    int a=Q(x),c=Q(y),d=Q(u),e=Q(v);
    if(kind=="l"&&(a>d||a==d&&c>e))return(kind,d,e,a,c,Q(w));
    return(kind,a,c,d,e,Q(w));
   }
   static void Put<T>(Dictionary<T,string> table,T key,string net){
    if(!table.TryAdd(key,net)&&table[key]!=net)table[key]="";
   }
   foreach(var r in rows[film.name]){
    if(r[3] is not ("LINE" or "ARC" or "SQUARE" or "FIG_RECTANGLE" or "CIRCLE"))continue;
    if(r[13]=="VOID")continue;
    var n=r[16].Trim();
    double Val(int i)=>Must(r[i])*unit;
    double x=Val(4),y=Val(5),u=Val(6),v=Val(7);
    if(r[1]=="ETCH"&&r[13]=="CONNECT"&&r[3]=="LINE")Put(map,Key("l",x,y,u,v,Val(8)),n);
    else if(r[13] is "SHAPE" or "POLYGON"&&r[3] is "LINE" or "ARC"){
     Put(vertices,(Q(x),Q(y)),n);Put(vertices,(Q(u),Q(v)),n);
    }else if(r[1] is "PIN" or "VIA CLASS"&&r[3] is "CIRCLE" or "FIG_RECTANGLE" or "SQUARE"){
     Put(map,Key(r[3]=="CIRCLE"?"c":"r",x,y,u,v),n);
    }
   }
   string Polygon(double[] a){
    string net=null;var seen=new HashSet<(int,int)>();
    for(int i=0;i<a.Length;i+=2){
     var k=(Q(a[i]),Q(a[i+1]));
     if(!vertices.TryGetValue(k,out var value))continue;
     if(Floating(value)||net!=null&&net!=value)return null;
     seen.Add(k);net=value;
    }
    return seen.Count>=3?net:null;
   }
   for(int i=0;i<film.shapes.Count;i++){
    var f=film.shapes[i];var a=f.data;
    if(f.clear||!Floating(f.net))continue;
    total++;if(f.kind=="l")segments++;
    string net=f.kind switch{
     "l"=>map.GetValueOrDefault(Key("l",a[0],a[1],a[2],a[3],a[4])),
     "r"=>map.GetValueOrDefault(Key("r",a[0],a[1],a[2],a[3])),
     "c"=>map.GetValueOrDefault(Key("c",a[0],a[1],a[2],a[2])),
     "p"=>Polygon(a),_=>null
    };
    if(Floating(net))continue;
    film.shapes[i]=f with{displayNet=net};matched++;coverage.Add(net);
    if(f.kind=="l")tracks++;
   }
  }
  b.Note($"网名取自 BRD 同层几何匹配，已标注 {coverage.Count} 个网络、{tracks}/{segments} 段走线、共 {matched}/{total} 个正片图元。无网、无法匹配或有歧义时不标注。高亮不代表铜箔连通。");
 }
}
