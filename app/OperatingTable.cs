using static BoardScope.Files;

namespace BoardScope;

// Only handle clear single-row tables. Different datasheet layouts are left for human review.
internal static class OperatingTable {
 const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
 const string Decimal=@"[+\-−]?(?:\d+(?:\.\d+)?|\.\d+)";
 const string Bad=@"(?i)absolute|stress|transient|maximum ratings|surge|breakdown|threshold|hysteresis|UVLO|latch|power.up|logic|shut.?down|ripple|ESD\b|pulse|UV[DL]|OV[DL]|clamp|short.?circuit|保护|绝对|极限|浪涌|瞬态|欠压|过压|锁定|脉冲|阈值|逻辑|耐压|钳位|迟滞";
 static readonly Regex Operating=new(@"^(?:(?:table|表)\s*)?[\d.\-\s:：]*(?:(?:recommended |normal |pin |supply )*operating (?:voltage )?(?:conditions|range|ratings)|(?:推荐|建议|正常|引脚)?工作(?:条件|范围|电压范围))(?:\s*\(.*\))?[\s.]*$",I);
 static readonly Regex Columns=new(@"(?:^|\s)(?:min(?:imum)?\.?|最小值?)\s+(?:(?<typ>typ(?:ical)?\.?|典型值?)\s+)?(?:max(?:imum)?\.?|最大值?)\s+(?:units?|单位)\.?$",I);
 static readonly Regex Voltage=new(@"^(?<names>[A-Za-z][A-Za-z0-9_]*(?:\s*[,，/]\s*[A-Za-z][A-Za-z0-9_]*)*)\s+(?:(?<detail>[^0-9\r\n]*?)\s+)?(?<min>"+Decimal+@")\s+(?:(?<typ>"+Decimal+@"|[—−-])\s+)?(?<max>"+Decimal+@")\s*V$",I);
 static readonly Regex Pin=new(@"^(?:\d+\s*[:：.]?\s*)?([A-Za-z][A-Za-z0-9_]*)$",I);
 public static string Symbol(string requested){
  var m=Pin.Match((requested??"").Trim());
  return m.Success?m.Groups[1].Value:"";
 }
 static double Number(string field)=>Must(field.Replace('−','-'));
 public static bool Hazard(string text)=>Regex.IsMatch(text,Bad,I);
 public static string Identify(Manual m,string component){
  string head=string.Join("\n",m.text.Take(2));
  var names=Regex.Split(component.Trim(),@"\s+")
   .Where(v=>v.Length>=4&&v.Length<=85&&v.Any(char.IsLetter)&&v.Any(char.IsDigit))
   .Where(v=>!Regex.IsMatch(v,@"^(?:U|IC|REG|DA|Q|D)\d+(?:\.\w+)?$",I))
   .Where(v=>Regex.IsMatch(head,@"(?<![A-Za-z0-9_-])"+Regex.Escape(v)+@"(?![A-Za-z0-9_-])",I))
   .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  return names.Length==1?names[0]:"";
 }
 public static Limits Read(Manual m,string component,string terminal,int page){
  if(m==null||page<1||page>m.pages)throw new Exception("请先打开手册中的工作条件表。");
  var model=Identify(m,component);
  if(model=="")throw new Exception("手册前两页未能匹配唯一完整型号。请核实型号和后缀，必要时手工填写。");
  string pin=Symbol(terminal);
  if(pin=="")throw new Exception("请填写单个引脚符号，例如 VIN 或 VB。");
  string title="",columns="";
  int age=0;
  var candidates=new List<Limits>();
  foreach(var raw in m.text[page-1].Split('\n')){
   var line=Regex.Replace(raw,@"\s+"," ").Trim();
   if(line.Length==0)continue;
   if(line.Length>350||Hazard(line)){title=columns="";continue;}
   if(Operating.IsMatch(line)){title=line;columns="";age=0;continue;}
   if(title=="")continue;
   if(++age>42||Regex.IsMatch(line,@"^(?:table\s+\d|表\s*\d|electrical characteristics|notes?\s*[:：]|备注|电气特性)",I)){title=columns="";continue;}
   var header=Columns.Match(line);
   if(header.Success){
    if(columns!=""||age>12){title=columns="";continue;}
    columns=line;continue;
   }
   if(columns=="")continue;
   if(!Regex.IsMatch(line,@"(?<![A-Za-z0-9_])"+Regex.Escape(pin)+@"(?![A-Za-z0-9_])",I))continue;
   var row=Voltage.Match(line);
   if(!row.Success||!Regex.Split(row.Groups["names"].Value,@"\s*[,，/]\s*").Contains(pin,StringComparer.OrdinalIgnoreCase))
    throw new Exception("引脚行有换行、单位不符或符号不明确，请核对原表并手填。");
   var detail=row.Groups["detail"].Value;
   if(Regex.IsMatch(detail,@"\d|[=~<>±]|typical|典型",I)||detail.Length>100||Columns.Match(columns).Groups["typ"].Success!=row.Groups["typ"].Success)
    throw new Exception("工作条件或列数有歧义，请逐项核对原表并手填。");
   double min=Number(row.Groups["min"].Value),max=Number(row.Groups["max"].Value);
   if(min>=max||Math.Abs(min)>2000||Math.Abs(max)>2000)throw new Exception("上下限不合理，请核对单位和符号。");
   string typical=row.Groups["typ"].Value;
   if(typical.Any(char.IsDigit)&&(Number(typical)<min||Number(typical)>max))throw new Exception("典型值与范围不一致。");
   string extra=Regex.IsMatch(title,"pin operating|引脚",I)?"引脚范围。各功能另有供电和温度要求。":"需另查使能、温度与负载条件。";
   candidates.Add(new Limits{part=component,pin=pin,model=model,min=min,max=max,category="operating",unit="V",page=page,
    condition=title+" · "+extra,quote=line,verifiedText=true,note="本地表格候选。请核对原页、引脚、单位及适用条件。"});
  }
  if(candidates.Count==0)throw new Exception("当前页没有找到满足条件的电压行。请核对工作条件表、Min / Max 列和供电脚名。扫描件或多行表格请手填。");
  if(candidates.Count!=1)throw new Exception("同一引脚在当前页有多个工作范围，请按应用条件手工选择。");
  return candidates[0];
 }
}
