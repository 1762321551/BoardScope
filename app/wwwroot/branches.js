function editBranches(){
 if(!cfg.b||!cfg.a||cfg.loop&&(!cfg.c||!cfg.d))return toast('请先选择主负载和公共电源端。');
 if(cfg.mode!=='current')return toast('多负载需使用恒流模型。');
 let plus=pinList.filter(t=>t.x!=null&&layers.includes(t.layer)&&!t.skip&&!floating(t.net)&&t.net===cfg.b.net&&![cfg.a.label,cfg.b.label].includes(t.label));
 let minus=pinList.filter(t=>t.x!=null&&layers.includes(t.layer)&&!t.skip&&!floating(t.net)&&t.net===cfg.c?.net&&![cfg.c?.label,cfg.d?.label].includes(t.label));
 for(let arr of [plus,minus])arr.sort((a,b)=>Number(/^U|^IC/.test(b.part))-Number(/^U|^IC/.test(a.part)));
 let list=structuredClone(cfg.branches||[]);
 dialog('同一电源的多个负载','<p>公共电源 A，'+(cfg.loop?'公共地 D。':'采用理想回流。')+'主负载 '+E(cfg.b.label)+' 取 '+cfg.amps+' A。其余负载需指定独立焊盘和恒流值。附加串阻放在公共路径。</p><div id="branchRows"></div><button id="newBranch" class="link">＋ 添加负载</button><p id="branchInfo"></p><p id="branchError" style="color:#a43"></p><button id="applyBranches" class="primary wide">应用负载</button>');
 function render(){
  function selector(arr,t){return arr.map((p,i)=>'<option value="'+i+'" '+(t?.label===p.label&&t.x===p.x&&t.y===p.y?'selected':'')+'>'+E(p.label+' '+p.name)+'</option>').join('')}
  html('branchRows',list.map((t,i)=>'<div class="branch"><div class="row"><b>负载 '+(i+2)+'</b><span class="spacer"></span><button class="link" data-remove="'+i+'">移除</button></div><div class="two"><label>正端<select class="bp">'+selector(plus,t.plus)+'</select></label>'+(cfg.loop?'<label>地端<select class="bm">'+selector(minus,t.minus)+'</select></label>':'')+'</div><div class="three">'+field('bi'+i,'恒流 A',t.amps)+field('bl'+i,'工作下限 V',t.min)+field('bh'+i,'工作上限 V',t.max)+'</div><hr></div>').join(''));
  const collect=()=>$all().map((el,i)=>{
   const pos=plus[el.querySelector('.bp').value],neg=cfg.loop?minus[el.querySelector('.bm').value]:null;
   return {plus:pos?pinToPoint(pos):null,minus:neg?pinToPoint(neg):null,amps:+val('bi'+i),min:val('bl'+i)===''?null:+val('bl'+i),max:val('bh'+i)===''?null:+val('bh'+i)}
  });
  const $all=()=>$$('.branch');
  $all().forEach((el,i)=>{
   el.querySelector('[data-remove]').onclick=()=>{list=collect();list.splice(i,1);render()};
   el.querySelector('.bp').onchange=()=>{let p=plus[el.querySelector('.bp').value],k=minus.findIndex(t=>t.part===p.part);if(cfg.loop&&k!==-1)el.querySelector('.bm').value=k;set('bl'+i,'');set('bh'+i,'')}
  });
  txt('branchInfo',plus.length&&(!cfg.loop||minus.length)?'每个附加负载的工作范围可留空。设置前请核对相应手册。':'没有可用的同网附加焊盘。请检查网络与坐标。');
  id('newBranch').disabled=!plus.length||cfg.loop&&!minus.length||list.length>=23;
  on('newBranch',()=>{
   list=collect();let pos=plus.find(p=>!list.some(t=>t.plus?.label===p.label));
   if(!pos)return txt('branchError','没有更多正端焊盘。');
   let neg=minus.find(t=>t.part===pos.part)||minus.find(p=>!list.some(t=>t.minus?.label===p.label));
   list.push({plus:pos,minus:neg,amps:.1});render();id('inside').scrollTop=id('inside').scrollHeight
  });
  on('applyBranches',()=>{
   list=collect();
   if(list.some(t=>!t.plus||cfg.loop&&!t.minus||!(t.amps>0)||(t.min==null)!==(t.max==null)||t.min!=null&&t.min>=t.max))return txt('branchError','请核对端点、正电流和工作范围。');
   if(new Set(list.map(t=>t.plus.label)).size!==list.length||cfg.loop&&new Set(list.map(t=>t.minus.label)).size!==list.length)return txt('branchError','请为每路负载选择独立的接触焊盘。');
   cfg.branches=list;close();invalidate()
  })
 }
 render()
}
actions.branches=editBranches;
function branchTable(r){
 if(!r.readings?.length)return '';
 return '<h3>多负载联立结果</h3><p>总取电 '+fmt(r.amps,5)+' A。上方为主负载电压和压降。下表按各自的地端计算，已计入公共附加串阻。各段等效电阻按总损耗除以总电流平方计算。</p><div class="scroll"><table><tr><th>负载与地<th>电流 A<th>供电 mV<th>地抬升 mV<th>到达 V<th>窗口</tr>'+r.readings.map((t,k)=>{
  let lo=k?t.min:range.confirmed?range.min:null,hi=k?t.max:range.max;
  let state=lo==null?'未设置':(t.delivered>=lo&&t.delivered<=hi?'范围内':'超限')+' ('+lo+' – '+hi+' V)';
  return '<tr><td>'+E(t.plus+' / '+t.minus)+'<td>'+fmt(t.amps,6)+'<td>'+fmt(t.plusMv,4)+'<td>'+fmt(t.minusMv,4)+'<td>'+fmt(t.delivered,6)+'<td>'+E(state)+'</tr>'
 }).join('')+'</table></div>'
}

