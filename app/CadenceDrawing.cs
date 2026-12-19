using static BoardScope.Files;
namespace BoardScope;

static partial class Cadence {
 internal record BoardLayer(string name,int index,string side,string thickness,bool positive);
 static readonly string drilling="COMPOSITE_PAD DRILL_HOLE_TYPE DRILL_HOLE_NAME DRILL_HOLE_PLATING DRILL_HOLE_X DRILL_HOLE_Y START_LAYER_NAME END_LAYER_NAME START_LAYER_NUMBER END_LAYER_NUMBER REFDES PIN_NUMBER DRILL_ARRAY_LOCATIONS DRILL_HOLE_NONSTANDARD BACKDRILL_SIZE";
 static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
 static string Reason(Exception e){
  var s=e.Message.Replace('\n',' ').Replace('\r',' ').Trim();
  if(s.Contains(Program.work??"~",StringComparison.OrdinalIgnoreCase))return "本机 Cadence 转换工具没有提供完整的图形";
  return s[..Math.Min(160,s.Length)];
 }
 static BoardLayer[] Stack(string[][] rows){
  var selected=rows.Where(t=>t.Length>6&&t[5]=="YES").OrderBy(t=>int.Parse(t[1])).ToArray();
  Check(selected.Length is >0 and <=64&&selected.All(t=>t.Length>7&&t[2]!=""&&t[3] is "CONDUCTOR" or "PLANE"),"无法确定完整的导电层顺序");
  Check(selected.Select(t=>t[2]).Distinct(StringComparer.OrdinalIgnoreCase).Count()==selected.Length,"存在多个叠层或重复层名");
  return selected.Select((r,i)=>new BoardLayer(r[2],i+1,i==0?"top":i==selected.Length-1?"bottom":"inner",r[7],r[6]=="POSITIVE")).ToArray();
 }
 static List<Hole> ReadDrill(string[][] rows,double scale,BoardLayer[] stack){
  var holes=new List<Hole>();
  foreach(var row in rows){
   if(row.Length<2||row[1]=="")continue;
   Check(row.Length>=12&&row[1]=="CIRCLE_DRILL"&&row[3] is "PLATED" or "NON_PLATED","有槽孔、方孔或未知孔型");
   Check(row.Length<15||row[12]==""&&row[13]==""&&Num(row[14])==0,"有阵列孔、非标准孔或背钻");
   var d=Must(row[2])*scale;Check(d>0&&d<100,"无法确认孔径");
   bool plated=row[3]=="PLATED";string a="",z="";
   if(plated){
    int l1=Array.FindIndex(stack,l=>l.name==row[6]),l2=Array.FindIndex(stack,l=>l.name==row[7]);
    Check(l1>=0&&l2>=l1&&row[8]==l1.ToString()&&row[9]==l2.ToString(),"钻孔层对与叠层不符");
    a=stack[l1].name;z=stack[l2].name;
   }
   holes.Add(new Hole(Must(row[4])*scale,Must(row[5])*scale,d,plated,a,z));
  }
  return holes;
 }
 static readonly Regex LayerHeader=new(@"(?im)^G04\s+Layer:\s*([^\r\n*]+)\*",RegexOptions.CultureInvariant);
 static bool Aligned(string s)=>Regex.IsMatch(s,@"(?im)^G04\s+Mirror:\s*No\s*\*")
   &&Regex.IsMatch(s,@"(?im)^G04\s+Mode:\s*Positive\s*\*")
   &&Regex.IsMatch(s,@"(?im)^G04\s+Rotation:\s*0(?:\.0+)?\s*\*")
   &&Regex.IsMatch(s,@"(?im)^G04\s+Offset:\s*\(\s*[-+]?0(?:\.0+)?\s+[-+]?0(?:\.0+)?\s*\)\s*\*");
 static string[] FilmMembers(string s)=>LayerHeader.Matches(s).Select(m=>m.Groups[1].Value.Trim()).ToArray();
 internal static bool CopperFilm(string header,string layer){
  if(!Aligned(header))return false;
  var members=FilmMembers(header);
  var expected=new[]{"ETCH/"+layer,"PIN/"+layer,"VIA CLASS/"+layer};
  return members.Length==expected.Length&&expected.All(m=>members.Contains(m,StringComparer.OrdinalIgnoreCase));
 }
 static List<Film> Artwork(string tmp,string selected,string tool,BoardLayer[] stack){
  Check(File.Exists(tool),"未找到 Cadence Artwork");
  Check(stack.All(s=>s.positive),"存在非正片铜层");
  var films=Run(tool,tmp,"-l",selected).Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
    .Where(name=>Regex.IsMatch(name,@"^[A-Za-z0-9_][A-Za-z0-9_. ()+\-]{0,83}$")&&!name.EndsWith('.')&&!name.Contains("..")&&!Regex.IsMatch(name,@"(?i)^(NUL|AUX|CON|PRN|COM\d|LPT\d)(?:\.|$)"))
    .Where(name=>!Regex.IsMatch(name,@"(?i)mask|paste|legend|silk|solder|assy|assembly|stencil|pads?[_\-]|drawing|fabrication|drill"))
    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  Check(films.Length>=stack.Length&&films.Length<=100,"板内没有足够的可用 Artwork 出图配置");
  var args=new List<string>();
  foreach(string s in films){args.Add("-f");args.Add(s);}
  args.Add(selected);
  File.WriteAllText(Path.Combine(tmp,"art_param.txt"),"DEVICE-TYPE GERBER_RS274X\r\nOUTPUT-UNITS METRIC\r\nFORMAT 4.5\r\n",Encoding.ASCII);
  Run(tool,tmp,args.ToArray());
  var actual=Directory.EnumerateFiles(tmp,"*.art",SearchOption.TopDirectoryOnly).Where(p=>films.Contains(Stem(p),StringComparer.OrdinalIgnoreCase))
    .Select(p=>(path:p,header:string.Join("\n",File.ReadLines(p).Take(45)))).ToArray();
  var layers=new List<Film>();
  Film ReadFilm(string file,string key,int order,string side,string role){
   var scratch=new Board();Gerber.Read(scratch,file,false,true);
   var g=scratch.layers.Single();
   Check(g.trusted&&g.shapes.Count>0,"光绘存在缺失或未支持指令 "+key);
   g.name=key;g.side=side;g.role=role;g.order=order;return g;
  }
  foreach(var spec in stack){
   var match=actual.Where(p=>CopperFilm(p.header,spec.name)).ToArray();
   Check(match.Length==1,spec.name+" 没有唯一、同原点、无镜像且含走线、焊盘和过孔的正片");
   var f=ReadFilm(match[0].path,spec.name,spec.index,spec.side,"copper");
   layers.Add(f);
  }
  var outlines=actual.Where(x=>Aligned(x.header)&&FilmMembers(x.header).Any(n=>n is "BOARD GEOMETRY/DESIGN_OUTLINE" or "BOARD GEOMETRY/OUTLINE")&&FilmMembers(x.header).All(n=>n.StartsWith("BOARD GEOMETRY/"))).ToArray();
  if(outlines.Length==1){
   try{layers.Add(ReadFilm(outlines[0].path,"板框",1000,"","outline"));}catch(InvalidDataException){}
  }
  return layers;
 }
 static void LoadDrawing(Board b,string tmp,string selected,string toolDir,Func<string,string,string[][]> view,Func<double> units,bool explicitCopper,bool explicitDrill,int totalLayers){
  BoardLayer[] stack=[];List<Hole> holes=new();
  var attempts=new List<string>();
  try{
   stack=Stack(view("stack","LAYER LAYER_SORT LAYER_SUBCLASS LAYER_TYPE LAYER_MATERIAL LAYER_CONDUCTOR LAYER_ARTWORK LAYER_THICKNESS LAYER_USE"));
   Check(totalLayers==0||totalLayers==stack.Length,"活动层与导电层数不符");
   var dr=view("drill",drilling);
   holes=ReadDrill(dr,units(),stack);
   var detail=string.Join("，",stack.Select(s=>s.name+" "+s.thickness));
   b.Note("BRD 层序与标注铜厚（请与生产叠层核对）  "+detail+"。");
   if(explicitCopper){
    if(!explicitDrill){
     b.holes.AddRange(holes.Select(h=>h with{first=h.first==""?"":"L"+stack.Single(s=>s.name==h.first).index,last=h.last==""?"":"L"+stack.Single(s=>s.name==h.last).index}));
     b.Note("外部光绘搭配 BRD 内置钻孔。请确认层序、坐标与孔位。");
    }else b.referenceHoles=holes;
    b.Note("使用选定的外部光绘，未混入自动出图。");return;
   }
   List<Film> layers;
   string source="Artwork";
   bool onlyPreview=false;
   try{
    layers=Artwork(tmp,selected,Path.Combine(toolDir,"artwork.exe"),stack);
   }catch(Exception e){
    attempts.Add("Artwork  "+Reason(e));
    source="IPC-2581";
    layers=IpcLayers(tmp,selected,Path.Combine(toolDir,"ipc2581_out.exe"),stack,holes,b);
    onlyPreview=true;
   }
   if(explicitDrill)b.referenceHoles=holes;
   else b.holes.AddRange(holes);
   b.layers.AddRange(layers);
   b.info=$"BRD · {source}"+(onlyPreview?" · 预览":"");
   if(!onlyPreview){
    ReadThickness(b,stack);
    try{var geo=view("netgeom",FullGeometry);MatchArtwork(b,geo,units());}
    catch(Exception ex){b.Note("部分铜箔缺少网络标注。可从器件引脚查看网名。"+Reason(ex));}
   }
   var msg=onlyPreview?"完整光绘待核对。当前显示 IPC-2581 预览，追加同版光绘后再求解。":$"已从 BRD 副本生成 {stack.Length} 层铜箔，读取 {holes.Count} 个圆孔。可切换左上角图层。";
   b.notes.Insert(0,msg);
   foreach(string reason in attempts)b.Note(reason);
   return;
  }catch(Exception e){attempts.Add(Reason(e));}
  foreach(string reason in attempts)b.Note(reason);
  if(explicitCopper){b.Note("请确认外部光绘、钻孔、坐标和板层顺序。");return;}
  if(!explicitDrill)b.holes.AddRange(holes);
  try{
   var geo=view("geometry",FullGeometry);
   AddSketch(b,stack,geo,units());
  }catch(Exception e){b.Note("简图读取未完成。"+Reason(e));}
  b.notes.Insert(0,"BRD 布局预览。尚缺完整正片铜层，请追加同版光绘后计算。");
 }
 internal static void ReadThickness(Board b,BoardLayer[] stack){
  foreach(var item in stack){
   var value=Regex.Match(item.thickness,@"(?i)^([\d.]+)\s*(mil|mm|um|µm|μm|micron|microns)$");
   if(!value.Success)continue;
   double um=Num(value.Groups[1].Value)*(value.Groups[2].Value.ToLowerInvariant() switch{"mil"=>25.4,"mm"=>1000,_=>1});
   if(um>=1&&um<=1000)b.designCopper[item.name]=Math.Round(um,3);
  }
  if(b.designCopper.Count!=stack.Length)b.designCopper.Clear();
  if(b.designCopper.Count>0)b.Note("已带入设计铜厚。实物孔壁铜厚和层间距需另行核对。");
 }
 internal static void CompareDrill(Board b){
  if(b.referenceHoles==null||b.referenceHoles.Count==0)return;
  var byRow=b.holes.ToLookup(h=>(int)Math.Floor(h.x*50));
  int moved=0,size=0;
  foreach(var h in b.referenceHoles){
   int k=(int)Math.Floor(h.x*50);
   var at=byRow[k-1].Concat(byRow[k]).Concat(byRow[k+1]).Where(t=>Math.Abs(h.x-t.x)<.011&&Math.Abs(h.y-t.y)<.011&&h.plated==t.plated).ToArray();
   if(at.Length==0)moved++;
   else if(at.All(t=>Math.Abs(t.d-h.d)>.012))size++;
  }
  if(moved>0||size>0||b.holes.Count!=b.referenceHoles.Count){
   b.mismatchedDrill=true;
   b.notes.Insert(0,$"钻孔与 BRD 不一致。位置或镀孔状态不符 {moved} 个，孔径不符 {size} 个。仅供预览，请单独打开 BRD 或更换同版文件。");
   foreach(var layer in b.layers.Where(l=>l.role is "copper" or "unknown")){layer.role="preview";layer.trusted=false;}
  }else b.Note("附加钻孔与 BRD 的圆孔数量、坐标和孔径在比较容差内。");
 }
 static void AddSketch(Board b,BoardLayer[] stack,string[][] data,double scale){
  var lookup=stack.ToDictionary(s=>s.name,s=>new Film{name=s.name,order=s.index,role="preview",side=s.side},StringComparer.OrdinalIgnoreCase);
  if(lookup.Count==0){
   lookup.Add("TOP",new Film{name="TOP",side="top",role="preview",order=1});
   lookup.Add("BOTTOM",new Film{name="BOTTOM",side="bottom",role="preview",order=90});
  }
  var frame=new Film{name="板框",role="outline"};
  foreach(var row in data){
   if(row.Length<17)continue;
   if(!lookup.TryGetValue(row[2],out var layer)){
    if(row[1]!="BOARD GEOMETRY"||row[2] is not ("DESIGN_OUTLINE" or "OUTLINE" or "CUTOUT"))continue;
    layer=frame;
   }else if(row[1] is not ("ETCH" or "PIN" or "VIA CLASS"))continue;
   string pin=row[1]=="PIN"?row[14]+"."+row[15]:"",net=row[16];
   double n(int k)=>Num(row[k])*scale;
   double x=n(4),y=n(5),x2=n(6),y2=n(7);
   void Line(double x,double y,double x2,double y2,double w)=>layer.Add("l",[x,y,x2,y2,Math.Max(.032,w)],false,net,pin);
   switch(row[3]){
    case "LINE":Line(x,y,x2,y2,n(8));break;
    case "ARC":{
     double cx=n(8),cy=n(9),r=n(10);
     if(r<=0)break;
     double a=Math.Atan2(y-cy,x-cx),sweep=Math.Atan2(y2-cy,x2-cx)-a;
     if(row[12]=="CLOCKWISE"){if(sweep>=0)sweep-=2*Math.PI;}else if(sweep<=0)sweep+=2*Math.PI;
     int points=Math.Clamp((int)Math.Ceiling(Math.Abs(sweep)*Math.Sqrt(r/.05)),2,128);
     for(int i=1;i<=points;i++){
      double t=a+sweep*i/points,u=i==points?x2:cx+r*Math.Cos(t),v=i==points?y2:cy+r*Math.Sin(t);
      Line(x,y,u,v,n(11));x=u;y=v;
     }
     break;
    }
    case "CIRCLE":if(x2>0)layer.Add("c",[x,y,x2],false,net,pin);break;
    case "SQUARE":case "FIG_RECTANGLE":if(x2>0&&y2>0)layer.Add("r",[x,y,x2,y2],false,net,pin);break;
    case "RECTANGLE":
     Line(x,y,x2,y,n(8));Line(x2,y,x2,y2,n(8));Line(x2,y2,x,y2,n(8));Line(x,y2,x,y,n(8));break;
   }
  }
  b.layers.AddRange(lookup.Values.Where(l=>l.shapes.Count>0));
  if(frame.shapes.Count!=0)b.layers.Add(frame);
  b.Note("从 FULL_GEOMETRY 显示走线和轮廓。简图含近似图形，不能用于铜阻求解。");
 }
}
