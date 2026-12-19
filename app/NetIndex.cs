using static BoardScope.Files;
namespace BoardScope;

// Board coordinates are in mm. This index belongs to the viewer only.
internal sealed class NetIndex {
 internal readonly record struct Bounds(double left,double bottom,double right,double top){
  public double width=>right-left;
  public double height=>top-bottom;
  public double x=>(left+right)/2;
  public double y=>(bottom+top)/2;
  public bool Includes(double x,double y)=>x>=left&&x<=right&&y>=bottom&&y<=top;
  public Bounds Union(Bounds r)=>new(Math.Min(left,r.left),Math.Min(bottom,r.bottom),Math.Max(right,r.right),Math.Max(top,r.top));
 }
 internal static Bounds Box(Figure f){
  var a=f.data;
  if(f.kind=="l"){
   double r=a[4]/2;
   return new(Math.Min(a[0],a[2])-r,Math.Min(a[1],a[3])-r,Math.Max(a[0],a[2])+r,Math.Max(a[1],a[3])+r);
  }
  if(f.kind=="p"){
   double l=a[0],r=l,d=a[1],u=d;
   for(int i=2;i<a.Length;i+=2){l=Math.Min(l,a[i]);r=Math.Max(r,a[i]);d=Math.Min(d,a[i+1]);u=Math.Max(u,a[i+1]);}
   return new(l,d,r,u);
  }
  double w=a[2]/2,h=f.kind=="c"?w:a[3]/2;
  return new(a[0]-w,a[1]-h,a[0]+w,a[1]+h);
 }
 internal static bool Inside(Figure f,double x,double y){
  var a=f.data;
  if(f.kind=="p"){
   bool on=false;
   for(int i=0,j=a.Length-2;i<a.Length;j=i,i+=2){
    if((a[i+1]>y)!=(a[j+1]>y)&&x<a[i]+(y-a[i+1])*(a[j]-a[i])/(a[j+1]-a[i+1]))on=!on;
   }
   return on;
  }
  double dx=x-a[0],dy=y-a[1],r=a[2]*.5;
  if(f.kind=="l"){
   double u=a[2]-a[0],v=a[3]-a[1],den=u*u+v*v;
   double t=den==0?0:Math.Clamp((dx*u+dy*v)/den,0,1);
   dx-=u*t;dy-=v*t;r=a[4]/2;
  }else if(f.kind=="r")return Math.Abs(dx)<=r&&Math.Abs(dy)<=a[3]/2;
  else if(f.kind=="o"){
   double h=a[3]/2,m=Math.Min(h,r);
   dx=Math.Max(0,Math.Abs(dx)-r+m);dy=Math.Max(0,Math.Abs(dy)-h+m);r=m;
  }
  return dx*dx+dy*dy<=r*r+1e-14;
 }
 internal sealed record Node(Part part,Terminal t){
  public string label=>part.id+"."+t.no;
 }
 internal readonly record struct Site(string name,double x,double y,double weight,string reference="");
 internal sealed class Net(string id){
  public readonly string name=id;
  public readonly List<Node> pins=new();
  public readonly Dictionary<string,Bounds> areas=new();
  public int shapes;
  public bool ground{get;}=Regex.IsMatch(id,@"(?i)GND|VSS|^0$");
  public bool power{get;}=Regex.IsMatch(id,@"(?i)(^|[/_+\-])(VB|VSYS|VIN|VCC|VDD|VOUT|VREF|VPR[A-Z]*|BAT|KL[0-9]{2}|PWR|POWER|AVDD|DVDD|VDC|V[0-9]+V|[0-9]+[.0-9]*V)|PWR");
  public bool signal{get;}=Regex.IsMatch(id,@"(?i)CAN|I2C|SDA|SCL|USB|SPI|MOS[IO]|MISO|RX|TX|CLK|RST|EN$");
  public bool generic{get;}=Regex.IsMatch(id,@"(?i)^(N\d+|Net-\(|unnamed|Net[UCQR]\d)");
  public int Rank=>ground?1:power?0:signal?2:generic?4:3;
  public void Include(string layer,Bounds box)=>areas[layer]=areas.TryGetValue(layer,out var old)?old.Union(box):box;
 }
 internal sealed class Sheet(Film film){
  public readonly Film layer=film;
  public readonly bool hasNames=film.shapes.Any(f=>!f.clear&&!Floating(f.Name));
  public readonly List<Node> pins=new();
  public readonly Dictionary<string,List<Site>> sites=new();
  public readonly Bounds[] bounds=new Bounds[film.shapes.Count];
  // Spatial index retains the order of dark and clear draws. Large regions
  // live in a separate list to keep memory bounded for big pours.
  readonly Dictionary<(int,int),List<int>> buckets=new();
  readonly List<int> large=new();
  static int Cell(double v)=>(int)Math.Floor(v/2.5);
  public void AddSite(Site s){
   if(!sites.TryGetValue(s.name,out var list))sites[s.name]=list=new();
   list.Add(s);
  }
  public void Add(int i,Bounds b){
   bounds[i]=b;
   int a=Cell(b.left),z=Cell(b.right),d=Cell(b.bottom),u=Cell(b.top);
   if((long)(z-a+1)*(u-d+1)>24){large.Add(i);return;}
   for(int x=a;x<=z;x++)for(int y=d;y<=u;y++){
    if(!buckets.TryGetValue((x,y),out var row))buckets[(x,y)]=row=new();
    row.Add(i);
   }
  }
  public Figure Hit(double x,double y){
   buckets.TryGetValue((Cell(x),Cell(y)),out var local);
   int k=(local?.Count??0)-1,m=large.Count-1;
   while(k>=0||m>=0){
    int i=m<0||k>=0&&local[k]>large[m]?local[k--]:large[m--];
    if(!bounds[i].Includes(x,y))continue;
    var f=layer.shapes[i];
    if(Inside(f,x,y))return f;
   }
   return null;
  }
  public string At(double x,double y){
   var f=Hit(x,y);return f==null||f.clear||Floating(f.Name)?"":f.Name;
  }
 }
 public readonly Dictionary<string,Net> nets=new(StringComparer.Ordinal);
 public readonly Dictionary<string,Sheet> sheets=new();
 public readonly string[] order;
 public readonly bool containsNames;
 public readonly Net[] ranked,labels;
 public NetIndex(Board b){
  Net Get(string name){
   if(!nets.TryGetValue(name,out var net))nets.Add(name,net=new(name));
   return net;
  }
  foreach(var l in b.layers.Where(f=>f.role is "preview" or "copper" or "unknown")){
   var sheet=sheets[l.name]=new Sheet(l);
   for(int i=0;i<l.shapes.Count;i++){
    var f=l.shapes[i];var box=Box(f);sheet.Add(i,box);
    if(f.clear||Floating(f.Name))continue;
    var n=Get(f.Name);n.shapes++;n.Include(l.name,box);
    double len=f.kind=="l"?Math.Sqrt(Math.Pow(f.data[2]-f.data[0],2)+Math.Pow(f.data[3]-f.data[1],2)):0;
    sheet.AddSite(new(n.name,box.x,box.y,f.kind=="l"?Math.Min(len*2,30)+3:f.kind=="p"?2:1));
   }
  }
  order=sheets.Keys.ToArray();
  foreach(var p in b.items)foreach(var t in p.pins){
   if(Floating(t.net))continue;
   var n=Get(t.net);var v=new Node(p,t);n.pins.Add(v);
   if(b.mismatchedDrill||!t.x.HasValue||!t.y.HasValue||t.layer==null||!sheets.TryGetValue(t.layer,out var s))continue;
   var x=t.x.Value;var y=t.y.Value;
   n.Include(t.layer,new(x,y,x,y));s.pins.Add(v);
   s.AddSite(new(n.name,x,y,p.kind switch{"芯片" or "稳压器"=>17,"连接器" or "测试点"=>13,_=>8},v.label));
  }
  foreach(var s in sheets.Values)foreach(var list in s.sites.Values)list.Sort((a,b)=>b.weight.CompareTo(a.weight));
  ranked=nets.Values.OrderBy(n=>n.Rank).ThenByDescending(n=>n.pins.Count).ThenBy(n=>PartName(n.name)).ToArray();
  var supplies=ranked.Where(n=>n.Rank==0).ToArray();
  labels=ranked.Where(n=>n.ground).Take(1).Concat(supplies.Take(4))
   .Concat(ranked.Where(n=>n.Rank==2).Take(2)).Concat(supplies.Skip(4).Take(4))
   .Concat(ranked.Where(n=>n.Rank==2).Skip(2).Take(2)).Concat(ranked).Distinct().ToArray();
  containsNames=ranked.Any(n=>n.areas.Count>0);
 }
 static string PartName(string s)=>Board.Natural(s);
 public IEnumerable<Net> Search(string q){
  q=q.Trim();
  if(q=="")return ranked;
  return ranked.Where(n=>n.name.Contains(q,StringComparison.OrdinalIgnoreCase)||n.pins.Any(p=>p.label.Contains(q,StringComparison.OrdinalIgnoreCase)))
   .OrderBy(n=>n.name==q?0:n.name.Equals(q,StringComparison.OrdinalIgnoreCase)?1:n.pins.Any(p=>p.label.Equals(q,StringComparison.OrdinalIgnoreCase))?2:n.name.StartsWith(q,StringComparison.OrdinalIgnoreCase)?3:n.name.Contains(q,StringComparison.OrdinalIgnoreCase)?4:5);
 }
}
