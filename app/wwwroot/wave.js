let wave=null,lastInput=null,origin='',capList=[];
const fields=[['vin','输入电压 V',5],['series','路径总阻 mΩ',19],['ind','路径电感 nH',10],['cap','等效电容 μF',22],['esr','电容 ESR mΩ',20],['rise','上电时间 μs',100],['idle','初始电流 A',.1],['load','最终电流 A',2],['step','跳变时刻 μs',500],['slew','跳变时间 μs',5],['end','结束时刻 μs',1200]];
function micro(v){
 const m=/^\s*(\d+(?:\.\d+)?|\.\d+)\s*([pnuμµm])(?:f)?(?=$|[\s,/±])/i.exec(v);
 if(!m)return null;
 return Number(m[1])*({p:1e-6,n:1e-3,u:1,'μ':1,'µ':1,m:1e3})[m[2].toLowerCase()]
}
function setupTransient(){
 html('inputs',fields.map(([n,t,v])=>field('w_'+n,t,v)).join(''));
 set('sub','');set('ports','');origin='独立示例参数，请先确认实际电源、等效寄生和电流。';
 caps();resetWave()
}
function caps(){
 let g=cfg.loop?cfg.c?.net:'GND',n=cfg.b?.net;
 capList=board.items.filter(p=>p.kind==='电容'&&!p.dnp&&p.pins.length===2&&!floating(n)&&!floating(g)&&p.pins.some(t=>t.net===g)&&p.pins.some(t=>t.net===n)&&micro(p.value)>0);
 html('caps',capList.length?'<p>'+E(n+' / '+g)+' · 按标称值并联，忽略位置和偏压降容。</p>'+capList.map((p,i)=>'<label class="row"><input type="checkbox" data-cap="'+i+'" checked>'+E(p.id+'　'+p.value)+'</label>').join('')+btn('useCaps','将勾选电容求和带入','link'):'<p>未匹配到电容。请先选择电源和地端点，或手动填写等效值。</p>')
}
function resetWave(){
 wave=null;id('waveExport').disabled=true;txt('origin',origin);
 html('plots','<div class="empty">'+icon('wave',58)+'<h2>查看供电跌落与浪涌</h2><p>右侧可直接试跑独立示例，也可先求解铜箔回路，再带入电压、电流和路径电阻。</p>'+(tools.spice?'<span class="badge">已找到本机 ngspice</span>':notice('需要本机 KiCad 的 ngspice.dll，或设置 BOARDSCOPE_NGSPICE。','warn'))+'</div>');
 html('waveResult',notice('所有参数均可编辑。路径电感、ESR 和电容默认值为假设值，电流采用线性阶跃。没有子电路时，负载直接接在输入端。'))
}
id('transient').addEventListener('input',e=>{
 if(e.target.dataset.cap!=null)return;
 if(['w_vin','w_series','w_load'].includes(e.target.id))origin='已手工设置电源或负载，请核对是否与当前板图相符。';
 resetWave()
});
on('simulate',()=>{
 let input={sub:val('sub'),ports:val('ports')};
 for(let [k] of fields){if(val('w_'+k)==='')return toast('请补全电源和时序参数。');input[k]=+val('w_'+k)}
 lastInput=input;resetWave();send('transient',{input})
});
function waveDisplay(r){
 wave=r;id('waveExport').disabled=false;
 const inp=lastInput,N=r.us.length,output=r.outV.length>0;
 let select=r.us.findIndex(t=>t>=inp.step),plots=[['输入端电压','V',r.v,'#02816f'],['电源电流','A',r.amps,'#2067b2']];
 if(output)plots.push(['输出端电压','V',r.outV,'#ad5719']);
 let summary='',chart='',all=Array.from({length:N},(_,i)=>i),zoomStart=Math.max(0,inp.step-Math.max(inp.slew*2,inp.end*.02)),zoomEnd=Math.min(inp.end,inp.step+Math.max(inp.slew*3,inp.end*.04));
 const extent=(v,start=0)=>{let lo=Infinity,hi=-Infinity;for(let i=start;i<v.length;i++){lo=Math.min(lo,v[i]);hi=Math.max(hi,v[i])}return [lo,hi]};
 for(let [j,[name,unit,values,col]] of plots.entries()){
  let [lo,hi]=extent(values),[low,high]=extent(values,select);
  summary+='<tr><td>'+name+' ('+unit+')<td>'+fmt(hi,5)+'<td>'+fmt(low,5)+'<td>'+fmt(high,5)+'<td>'+fmt(values[N-1],5)+'</tr>';
 }
 function refresh(local){
  let a=local?zoomStart:0,b=local?zoomEnd:inp.end;
  let indices=all.filter(i=>r.us[i]>=a&&r.us[i]<=b);if(indices.length<2)return;
  chart='<div class="row"><button class="'+(!local?'on':'')+'" id="full">全程</button><button class="'+(local?'on':'')+'" id="jump">阶跃附近</button><span class="spacer"></span><small id="sample">移动鼠标读取采样点</small></div>';
  const x=t=>70+710*(t-a)/(b-a);
  for(let [j,[name,unit,vs,col]] of plots.entries()){
   let [lo,hi]=extent(indices.map(i=>vs[i])),pad=(hi-lo)*.09||.01;
   lo-=pad;hi+=pad;
   const y=v=>14+151*(hi-v)/(hi-lo);
   chart+='<div class="wavelegend"><b style="color:'+col+'">'+name+' · '+unit+'</b><span id="read'+j+'"></span></div><svg viewBox="0 0 800 202" role="img" aria-label="'+name+'"><rect x="70" width="710" y="14" height="151" fill="#f7f9fa"/>';
   for(let k=0;k<=4;k++){
    let u=70+k*710/4,v=14+151*k/4;
    chart+='<path stroke="#dfe6eb" d="M70 '+v+'h710M'+u+' 14V165"/><text x="62" y="'+(v+5)+'" font-size="13" text-anchor="end" fill="#627484">'+fmt(hi-(hi-lo)*k/4,4)+'</text><text x="'+u+'" y="188" font-size="13" text-anchor="'+(k===4?'end':'middle')+'" fill="#627484">'+fmt(a+(b-a)*k/4,2)+' μs</text>'
   }
   chart+='<path stroke="#e09c52" stroke-dasharray="5 4" d="M'+x(inp.step)+' 14V165"/><path stroke="'+col+'" fill="none" stroke-width="2" d="M'+indices.map(i=>x(r.us[i]).toFixed(3)+' '+y(vs[i]).toFixed(3)).join('L')+'"/><line class="crosshair" stroke="#698495" y1="14" y2="165" visibility="hidden"/></svg>'
  }
  html('plots',chart);on('full',()=>refresh(false));on('jump',()=>refresh(true));
  for(let svg of $$('#plots svg'))svg.onmousemove=e=>{
   let u=(e.clientX-svg.getBoundingClientRect().left)*800/svg.getBoundingClientRect().width;
   let time=a+(u-70)/710*(b-a),idx=indices[0];
   for(let i of indices)if(Math.abs(r.us[i]-time)<Math.abs(r.us[idx]-time))idx=i;
   txt('sample','t = '+fmt(r.us[idx],4)+' μs');
   plots.forEach(([n,unit,v],j)=>txt('read'+j,fmt(v[idx],6)+' '+unit));
   for(let line of $$('.crosshair')){line.setAttribute('visibility','visible');line.setAttribute('x1',x(r.us[idx]));line.setAttribute('x2',x(r.us[idx]))}
  }
 }
 refresh(false);let [low,high]=extent(r.v,select);
 let check=range.confirmed&&origin.startsWith('来自')?notice('阶跃后 VIN 与 '+range.target+' 的设定工作范围比较　'+(low>=range.min&&high<=range.max?'采样点均在窗口内':'存在窗口外采样点')+'。不判断启动时序和瞬态耐压。',low>=range.min&&high<=range.max?'good':'warn'):'';
 html('waveResult','<table><tr><th>信号<th>全程峰值<th>阶跃后最低<th>阶跃后最高<th>末值</tr>'+summary+'</table>'+check+'<p>橙色虚线表示阶跃起点。统计取自 '+N+' 个自适应时间采样点。输入为集中参数模型，输出由所填子电路和负载决定。</p><details><summary>查看实际求解网表</summary><pre>'+E(r.deck)+'</pre></details>');
 id('wavepanel').scrollTop=0
}
actions.useDC=()=>{
 if(!answer)return toast('请先完成电源分析。');
 if(answer.readings?.length)return toast('瞬态为单负载模型。请先切换为单路，或手动输入等效参数。');
 set('w_vin',cfg.voltage);set('w_series',+(answer.totalR*1000).toPrecision(12));set('w_load',+answer.amps.toPrecision(12));
 origin='来自 '+board.title+' · '+cfg.a.label+' → '+cfg.b.label+' · '+answer.status+'。最终电流取直流工作点，瞬态按电流源驱动。';caps();resetWave()
};
actions.useCaps=()=>{
 let sum=$$('[data-cap]:checked').reduce((a,t)=>a+micro(capList[t.dataset.cap].value),0);
 if(!sum)return toast('请勾选电容。');set('w_cap',+sum.toPrecision(10));resetWave();toast('已带入 '+fmt(sum,6)+' μF')
};
actions.subExample=()=>{set('sub','.SUBCKT PASS in ref out\nRpass in out 0.05\nRleak out ref 1e10\n.ENDS PASS');set('ports','vin 0 out');resetWave()};
actions.subClear=()=>{set('sub','');set('ports','');resetWave()};
actions.waveExport=()=>{if(wave)send('waveExport')};


