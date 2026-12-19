#if TEST
using static BoardScope.Files;
using System.Net.Http;
namespace BoardScope;
static class Verification {
 static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
 class Stub:HttpMessageHandler{
  public string response;
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken stop){
   string body=await req.Content.ReadAsStringAsync(stop);
   Assert(!body.Contains("PRIVATE_TEST")&&!body.Contains("DO_NOT_SEND")&&req.Headers.Authorization.Parameter=="PRIVATE_TEST","unexpected payload");
   Assert(req.RequestUri.Scheme=="https","https");
   return new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new StringContent(response)};
  }
 }
 public static void Run(string path){
  Directory.CreateDirectory(path);
  string D(string name)=>Path.Combine(path,name);
  var log=new StringBuilder();
  void Pass(string s){log.AppendLine(s);File.WriteAllText(D("checks.txt"),log.ToString());}
  {
   var art=new Board();var top=new Film{name="TOP"};art.layers.Add(top);
   top.Add("l",[4,1,0,1,.2]);top.Add("l",[0,2,4,2,.2]);
   top.Add("c",[2,1,.8],true);top.Add("c",[2,1,.2],false,"X2_KEEP");
   string[] Track(string y,string net)=>["","ETCH","TOP","LINE","0",y,"4",y,"0.2","","","","","CONNECT","","",net];
   Cadence.MatchArtwork(art,[Track("1","VBUS"),Track("2","A"),Track("2","B")],1);
   var idx=new NetIndex(art);var s0=idx.sheets["TOP"];
   Assert(top.shapes[0].net==""&&s0.At(1,1)=="VBUS"&&s0.At(1,2)=="","display-only and ambiguous nets");
   Assert(s0.At(2.2,1)==""&&s0.At(2,1)=="X2_KEEP","clear polarity and X2");
   art.mismatchedDrill=true;
   art.Get("U7","BRD").Pin("3","TEST_PIN","",1,1,"TOP");
   var mixedIndex=new NetIndex(art);
   Assert(mixedIndex.nets["TEST_PIN"].areas.Count==0,"mixed revisions must not locate pins");
   Pass("Network labels: reversed trace, ambiguity, polarity, X2 and mixed revision OK");
  }
  // An imported board can have coordinates before a copper export exists.
  {
   var bare=new Board();
   var u=bare.Get("U7","BRD");u.x=2;u.y=2;u.layer="F.Cu";u.Pin("1","VCC","",2,2,"F.Cu");
   var v=bare.Get("Q2","BRD");v.x=8;v.y=4;v.layer="B.Cu";
   var state0=JsonSerializer.SerializeToElement(new UiState{layers=[]},Json);
   Reports.Save(D("bare.bscope"),"session",bare,null,state0);
   var old=Reports.Open(D("bare.bscope")).board;
   Assert(old.preview&&old.layers.Count==2&&old.layers.All(l=>l.role=="preview"&&l.shapes.Count==1),"legacy BRD placement");
   bare.Finish();
   Assert(bare.preview&&bare.items.All(p=>bare.layers.Any(l=>l.name==p.layer)),"unlayered board cannot be blank");
   var profile=new Film{name="Outline",role="outline"};
   foreach(double[] f in new double[][]{[0,0,10,0,.1],[10,0,10,5,.1],[10,5,0,5,.1],[0,5,0,0,.1]})profile.Add("l",f);
   bare.layers.Add(profile);bare.SetFrame();
   Assert(bare.viewBox.SequenceEqual(new double[]{0,0,10,5}),"outline vs artwork bounds");
   var h="G04 Mirror: No*\nG04 Mode: Positive*\nG04 Rotation: 0.0*\nG04 Offset: (0.000 -0.000)*\nG04 Layer: ETCH/TOP*\nG04 Layer: PIN/TOP*\nG04 Layer: VIA CLASS/TOP*";
   Assert(Cadence.CopperFilm(h,"TOP")&&!Cadence.CopperFilm(h,"BOTTOM")&&!Cadence.CopperFilm(h.Replace("No","Yes"),"TOP")&&!Cadence.CopperFilm(h.Replace("-0.000","1.000"),"TOP")&&!Cadence.CopperFilm(h.Replace("PIN/TOP","MASK/TOP"),"TOP")&&!Cadence.CopperFilm(h+"\nG04 Layer: PIN/BOTTOM*","TOP"),"Allegro film membership");
   var mixed=new Board{layers=[new Film{name="TOP",side="top"}],holes=[new Hole(1,2,.3,true)],referenceHoles=[new Hole(1,2,.3,true)]};
   mixed.layers[0].Add("c",[1,2,1.2]);
   Cadence.CompareDrill(mixed);Assert(!mixed.preview,"matching drill");
   mixed.holes[0]=new Hole(1,2,.55,true);Cadence.CompareDrill(mixed);
   Assert(mixed.preview&&!mixed.layers[0].trusted,"different hole size");
   Cadence.ReadThickness(mixed,[new("TOP",1,"top","0.07 mm",true),new("L2",2,"inner","35 um",true),new("BOTTOM",3,"bottom","1.2 mil",true)]);
   Assert(mixed.designCopper["TOP"]==70&&mixed.designCopper["L2"]==35&&mixed.designCopper["BOTTOM"]==30.48,"thickness units");
   Pass("BRD placement, saved snapshots, outline, film selection, drill difference and stack thickness OK");
  }
  var b=Demo.Board();
  var state=new UiState{layers=["F.Cu","B.Cu"],range=new WindowSpec{target="U1.1",source="教学假设",min=4.75,max=5.25,confirmed=true}};
  Contact Pt(string id,string no){
   var t=b.byId[id].pins.First(p=>p.no==no);
   return new Contact{label=id+"."+no,x=t.x.Value,y=t.y.Value,net=t.net,layer=t.layer};
  }
  var c=state.config;c.a=Pt("J1","1");c.b=Pt("U1","1");c.c=Pt("U1","2");c.d=Pt("J1","2");c.loop=true;
  var raw=Pack(state);var j=JsonDocument.Parse(raw[..^1]+",\"key\":\"PRIVATE_TEST\",\"pdf\":\"DO_NOT_SEND\"}").RootElement;
  Reports.Save(D("demo.bscope"),"session",b,null,j);
  var copy=Reports.Open(D("demo.bscope"));
  using(var f=new StreamReader(new GZipStream(File.OpenRead(D("demo.bscope")),CompressionMode.Decompress))){
   var snap=f.ReadToEnd();Assert(!snap.Contains("PRIVATE_TEST")&&!snap.Contains("DO_NOT_SEND"),"snapshot");
  }
  var result=Power.Solve(copy.board,copy.state.Deserialize<UiState>(Json).config,[0]);
  Assert(Math.Abs(result.totalR-.0190168)<.000001&&Math.Abs(result.totalW-result.drop*result.amps)<1e-10,"demo");
  foreach(var (kind,name) in new[]{("report","demo.html"),("bom","demo-bom.csv"),("net","demo-net.csv"),("grid","grid.zip")})Reports.Save(D(name),kind,b,result,j);
  Assert(!File.ReadAllText(D("demo.html")).Contains("PRIVATE_TEST"),"report privacy");
  foreach(var segment in new[]{result.supply,result.ground})Assert(Math.Abs(segment.faceMw.Values.Sum()+segment.viaMw-segment.mw)<.0001,"per-layer loss");
  Pass("Round-trip + exports OK. Demo R = "+result.totalR+" Ohm. U = "+result.delivered+" V");
  {
   var inputs=JsonSerializer.Deserialize<UiState>(raw,Json);
   var p=inputs.config;p.mode="device";p.load=2;
   var param=p.device=new Device{source="教学假设 · 非厂商规格",kind="switch",on=50,imax=2.5,ambient=40,theta=70,tj=125,tolerance=5,hot=85};
   var sw=Power.Solve(b,p,[0]);
   File.WriteAllText(D("switch.res.json"),Pack(sw));
   var model=sw.device;var pt=model.work;
   Assert(pt.valid&&model.corners.Count==5&&Math.Abs(pt.vout.Value-4.8619663934)<1e-8,"switch V");
   Assert(Math.Abs(pt.loss.Value-.2)<1e-10&&Math.Abs(pt.junction.Value-54)<1e-9,"switch R and T");
   var hot=model.corners.Single(x=>x.temp==85&&x.sourceV<5);
   Assert(Math.Abs(hot.vin.Value-(4.75-2*sw.totalR*(1+65*.00393)))<1e-10,"voltage tolerance");
   Assert(Devices.Description(hot,inputs.range).Contains("超出"),"low supply warning");
   var st=JsonSerializer.SerializeToElement(inputs,Json);Reports.Save(D("switch.bscope"),"session",b,null,st);
   Reports.Save(D("switch.html"),"report",b,sw,st);
   Assert(Reports.Open(D("switch.bscope")).state.Deserialize<UiState>(Json).config.device.on==50,"device snap");
   Assert(File.ReadAllText(D("switch.html")).Contains("4.86197"),"device report");
   param.imax=1;Assert(!Devices.Evaluate(p,sw.totalR).work.valid,"above max I");param.imax=3;
   param.tj=52;Assert(!Devices.Evaluate(p,sw.totalR).work.valid,"above max T");param.tj=135;
   param.kind="ldo";param.output=3.3;param.headroom=.3;param.bias=1;p.load=.5;
   var ldo=Devices.Evaluate(p,sw.totalR).work;
   Assert(ldo.valid&&Math.Abs(ldo.amps.Value-.501)<1e-9&&Math.Abs(ldo.loss.Value-(.501*(5-sw.totalR*.501)-1.65))<1e-9,"LDO");
   param.output=4.9;var failLdo=Devices.Evaluate(p,sw.totalR).work;
   Assert(!failLdo.valid&&failLdo.margin<0&&failLdo.vout==null,"dropout warning");
   param.kind="converter";param.efficiency=90;param.output=3.3;p.load=2;
   var buck=Power.Solve(b,p,[0],false);pt=buck.device.work;
   Assert(pt.valid&&pt.junction==null&&Math.Abs(pt.loss.Value-6.6/9)<1e-9&&Math.Abs(buck.amps*5-6.6/.9-buck.totalW)<1e-9,"converter power balance");
   p.load=500;bool failed=false;try{Devices.Evaluate(p,sw.totalR);}catch(Exception ex){failed=ex.Message.Contains("传输功率");}
   Assert(failed,"conversion infeasible");
   Pass("Switch 50 mOhm: 4.861966 V, 200 mW, 54 C. Six corners, limits, LDO headroom and DC/DC balance OK.");
  }
  {
   var net=Resistance.Solve([new("R1","IN","MID",2000),new("R2","MID","GND",1000),new("R3","MID","TIE",0)],"IN","GND",5,[new("TIE",.0001)]);
   Assert(Math.Abs(net.volts["MID"]-1.6)<1e-10&&Math.Abs(net.current-.0017)<1e-10,"native resistor network");
   Assert(Resistance.Ohms("4R7")==4.7&&Resistance.Ohms("10 mΩ")==.01&&Resistance.Ohms("0R DNP")==null,"native resistor units");
   Pass("Resistor network with zero-ohm link and 100 uA current sink OK.");
  }
  c.mode="resistor";c.load=2.5;c.extra=30;c.loop=false;
  var a=Power.Solve(b,c,[0],false);
  Assert(Math.Abs(a.amps-5/(2.5+result.supply.resistance+.03))<1e-9,"resistor");
  c.mode="power";c.load=9.9;
  a=Power.Solve(b,c,[0],false);
  Assert(Math.Abs(a.amps*a.delivered-9.9)<1e-8,"power");
  bool fail=false;
  try{c.load=5000;Power.Solve(b,c,[0],false);}catch(Exception e){fail=e.Message.Contains("恒功率");}
  Assert(fail,"power limit");
  fail=false;
  try{c.b.net="GND";Power.Solve(b,c,[0],false);}catch(Exception e){fail=e.Message.Contains("网络不同");}
  Assert(fail,"net mismatch");c.b.net=c.a.net;
  var straight=new Board{box=[0,0,10,1]};var layer=new Film{name="top"};layer.Add("r",[5,.5,10,1]);straight.layers.Add(layer);
  var trace=Power.Solve(straight,new Scenario{a=new Contact{x=.05,y=.5,layer="top",radius=.52},b=new Contact{x=9.95,y=.5,layer="top",radius=.52},amps=2,multi=false},[0]);
  int k=trace.supply.w*5+50;
  Assert(Math.Abs(trace.supply.density[k]-2/.035)<.005,"current density");
  Pass("Straight 1 mm x 35 um at 2 A, center "+trace.supply.density[k]+" A/mm2.");
  Pass("Constant current, resistance, power, excessive power and different nets OK.");
  var strip=new Board{box=[0,0,10.1,.1]};var f1=new Film{name="top"};f1.Add("r",[5.05,.05,10.1,.1]);strip.layers.Add(f1);
  Contact Tap(double x)=>new Contact{label=x.ToString(),net="P",x=x,y=.05,layer="top",radius=.04};
  var ms=new Scenario{a=Tap(.05),b=Tap(5.05),amps=1,pitch=.1,multi=false,branches=[new Branch{plus=Tap(10.05),amps=.5}]};
  var line=Power.Solve(strip,ms,[0]);
  double half=50*1.724e-8/35e-6;
  Assert(Math.Abs(line.readings[0].plusMv-half*1500)<1e-6&&Math.Abs(line.readings[1].plusMv-half*2000)<1e-6,"shared current");
  Assert(Math.Abs(line.totalW-half*2.5)<1e-8,"shared trace loss");
  Pass("Two current sinks on a straight trace: tap voltages and total I2R match closed form.");
  c.mode="current";c.amps=1;c.loop=true;c.extra=0;
  c.branches=[new Branch{plus=Pt("C2","1"),minus=Pt("C2","2"),amps=.5},new Branch{plus=Pt("C4","1"),minus=Pt("C4","2"),amps=.5}];
  var multi=Power.Solve(b,c,[0]);
  Assert(multi.readings.Count==3&&Math.Abs(multi.totalW+multi.loadW-10)<1e-9,"multi energy");
  var multiState=JsonSerializer.SerializeToElement(state,Json);
  Reports.Save(D("multi.html"),"report",b,multi,multiState);Reports.Save(D("multi.bscope"),"session",b,multi,multiState);
  Pass("Three load paths and return currents OK. Joule loss "+multi.totalW+" W.");
  var man=new Manual{id="1",pages=2,text=["DO_NOT_SEND","Table 3. Absolute maximum ratings\nVB -1 35 V\nTable 4. Operating range\nVB - 4.5 16 V"]};
  Manuals.library.Add(man.id,man);
  var req=new Ask{doc=man.id,pages=[2],component="U1 EXAMPLE",pin="1 VB",key="PRIVATE_TEST",model="test-model"};
  var stub=new Stub();
  string Reply(string quote="VB - 4.5 16 V",string category="operating",double min=4.5,double max=16,int page=2,string model="EXAMPLE"){
   string record=Pack(new{quote,category,min,max,page,unit="V",pin="VB",model});
   return req.provider=="chat"?Pack(new{choices=new[]{new{message=new{content=record}}}}):Pack(new{status="completed",output=new[]{new{content=new[]{new{type="output_text",text=record}}}}});
  }
  foreach(string provider in new[]{"openai","chat"}){
   req.provider=provider;req.url="https://example.invalid/v1/chat/completions";req.key="PRIVATE_TEST";stub.response=Reply();
   var answer=Manuals.Request(req,CancellationToken.None,stub).GetAwaiter().GetResult();
   Assert(answer.verifiedText&&answer.min==4.5&&answer.max==16&&req.key=="","mock accepted");
   foreach(string fake in new[]{Reply("VB -1 35 V","operating",-1,35),Reply(category:"absolute"),Reply(min:4),Reply(page:1),Reply("VB 1 to 18 V"),Reply(model:"WRONG_MODEL")}){
    Assert(Manuals.Parse(req,fake).min==null,"unverified accepted");
   }
  }
  Pass("Offline API mock: 2 formats accepted, 12 false ranges blocked. No remote request.");
  if(Spice.Library()!=""){
   var e=new Excitation{series=result.totalR*1000,cap=23.2,sub=".SUBCKT PASS in ref out\nRpass in out 0.05\nRleak out ref 1e10\n.ENDS PASS",ports="vin 0 out"};
   var w=Spice.Run(e,CancellationToken.None).GetAwaiter().GetResult();
   Assert(Math.Abs(w.v[^1]-result.delivered)<1e-6&&Math.Abs(w.outV[^1]-result.delivered+.1)<1e-6,"SPICE");
   Spice.Save(w,D("wave.zip"));
   Pass($"ngspice: {w.us.Length} samples, final VIN {w.v[^1]}, VOUT {w.outV[^1]}.");
  }
  Pass("PASS");
 }
}
#endif
