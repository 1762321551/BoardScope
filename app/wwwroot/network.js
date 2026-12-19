// Linear resistive operating point with a single ideal supply and user-defined current sinks.
function ohms(value){
 const s=value.trim().replace(/Ω|ohms?/gi,'R').replace(/(\d)\s+([RkKmMgG])(?=$|\s|R)/,'$1$2');
 if(/\b(?:NC|DNP|DNI|N\/A|NM)\b|不贴/i.test(s))return null;
 const m=/^(\d+(?:\.\d+)?|\.\d+)([rRkKmMgG]?)(\d*)R?(?=$|[\s,/±%])/i.exec(s);
 if(!m||m[3]&&m[1].includes('.'))return null;
 const valueOhm=Number(m[1]+(m[3]?'.'+m[3]:''))*({'':1,R:1,r:1,k:1e3,K:1e3,m:1e-3,M:1e6,G:1e9,g:1e9})[m[2]];
 return valueOhm>=0&&valueOhm<1e13?valueOhm:null
}
function networkSolve(resistors,src,gnd,voltage,sinks){
 if(!src||!gnd||src===gnd||!(voltage>0&&voltage<=2000))throw Error('请指定两个不同的网络和有效电压。');
 if(resistors.length>3000)throw Error('最多支持 3000 条支路，请减少选择。');
 let alias=new Map(),root=x=>{while(alias.has(x))x=alias.get(x);return x};
 for(let r of resistors){
  if(!Number.isFinite(r.r)||r.r<0||r.r>1e12||r.r>0&&r.r<1e-7)throw Error(r.id+' 阻值无效。');
  let a=root(r.a),b=root(r.b);if(r.r===0&&a!==b)alias.set(a,b)
 }
 src=root(src);gnd=root(gnd);if(src===gnd)throw Error('电源和地通过零欧电阻短接，请核对装配。');
 const inUse=new Set([src,gnd]);let changed;
 do{changed=false;for(let r of resistors){
  let a=root(r.a),b=root(r.b);
  if(inUse.has(a)!==inUse.has(b)){inUse.add(a);inUse.add(b);changed=true}
 }}while(changed);
 const nodes=[...inUse].slice(2),n=nodes.length;
 if(n>450)throw Error('超过 450 个未知网络，请仅选择关注的局部电路。');
 let fixed=new Map([[src,voltage],[gnd,0]]),index=new Map(nodes.map((x,i)=>[x,i])),M=nodes.map(()=>new Float64Array(n+1));
 const selected=resistors.filter(r=>inUse.has(root(r.a)));
 function stamp(a,b,g){
  if(fixed.has(a))return;
  let i=index.get(a);M[i][i]+=g;
  if(fixed.has(b))M[i][n]+=g*fixed.get(b);else M[i][index.get(b)]-=g
 }
 for(let r of selected){
  let a=root(r.a),b=root(r.b);if(a===b)continue;
  stamp(a,b,1/r.r);stamp(b,a,1/r.r)
 }
 for(let s of sinks){
  let a=root(s.n);
  if(!inUse.has(a)||a===gnd||!Number.isFinite(s.i)||s.i<0)throw Error('负载节点未接入电路或电流无效。');
  if(a!==src)M[index.get(a)][n]-=s.i
 }
 for(let col=0;col<n;col++){
  let pivot=col;
  for(let j=col+1;j<n;j++)if(Math.abs(M[j][col])>Math.abs(M[pivot][col]))pivot=j;
  [M[pivot],M[col]]=[M[col],M[pivot]];
  if(Math.abs(M[col][col])<1e-16)throw Error('方程奇异，请检查浮空网络和电阻数量级。');
  for(let i=col+1;i<n;i++){
   let f=M[i][col]/M[col][col];if(!f)continue;
   for(let j=col;j<=n;j++)M[i][j]-=M[col][j]*f
  }
 }
 for(let i=n-1;i>=0;i--){
  let v=M[i][n];for(let j=i+1;j<n;j++)v-=M[i][j]*fixed.get(nodes[j]);
  fixed.set(nodes[i],v/M[i][i])
 }
 const V=a=>fixed.get(root(a)),kcl=new Map([...inUse].map(x=>[x,0])),inject=(a,i)=>kcl.set(root(a),kcl.get(root(a))+i);
 let loss=0,demand=0;
 let branches=selected.map(r=>{
  let v=V(r.a)-V(r.b),i=r.r>0?v/r.r:0;
  loss+=v*i;inject(r.a,i);inject(r.b,-i);
  return {...r,v,i:r.r?i:null,w:v*i}
 });
 for(let s of sinks){demand+=s.i*V(s.n);inject(s.n,s.i)}
 let current=kcl.get(src),err=Math.abs(current*voltage-loss-demand);
 if(!Number.isFinite(err)||err>Math.max(1e-10,Math.abs(current*voltage)*1e-6)||nodes.some(x=>Math.abs(kcl.get(x))>Math.max(1e-10,Math.abs(current)*1e-6)))throw Error('数值误差过大，未输出结果。请检查阻值跨度。');
 if(sinks.some(s=>s.i>0&&V(s.n)<=0))throw Error('所需负载令节点电压不大于零。请检查电阻或减小负载。');
 let values=uniq([...selected.flatMap(r=>[r.a,r.b]),...sinks.map(s=>s.n),src,gnd]).map(name=>[name,V(name)]);
 return {values,branches,loss,demand,current,excluded:resistors.length-selected.length}
}
function network(){
 const all=board.items.filter(p=>p.kind==='电阻'&&p.pins.length===2&&p.pins.every(t=>!floating(t.net))&&p.pins[0].net!==p.pins[1].net).map(p=>({id:p.id,a:p.pins[0].net,b:p.pins[1].net,r:ohms(p.value),p}));
 const nets=uniq([...all.flatMap(r=>[r.a,r.b]),...pinList.map(t=>t.net).filter(n=>!floating(n))]),options=nets.map(n=>opt(n)).join('');
 const g=nets.find(n=>/^GND$|^0$/i.test(n))||nets.find(n=>/GND/i.test(n))||nets[1],src=val('net')||cfg.b?.net||nets.find(n=>n!==g&&/VCC|VBAT|VIN|3V3|5V|KL[0-9]{2}|VBUS/i.test(n))||nets[0];
 dialog('电阻网络 · 直流工作点','<p>从引脚网络提取双端电阻，按一组理想电源和多路恒流负载求解。请核实实际阻值和装配。未包含芯片内部、铜阻、电感或其他器件。</p><div class="three"><label>电源网络<select id="ns">'+options+'</select></label><label>参考地<select id="ng">'+options+'</select></label>'+field('nv','电压 V',cfg.voltage)+'</div><div id="sinks"></div><button class="link" id="addSink">＋ 添加恒流负载</button><details><summary>选择电阻与修正阻值 · '+all.length+'</summary><p>0 Ω 合并两端，支路电流不单列。无法识别、DNP 项默认不勾选。M 为兆，m 为毫。勾选后可手动修改。</p><div class="scroll" style="max-height:28vh"><table class="stack"><tr><th>用<th>位号 / 原值<th>网络 1 → 2<th>Ω</tr>'+all.map((r,i)=>'<tr data-r="'+i+'"><td><input type="checkbox" '+(!r.p.dnp&&r.r!=null?'checked':'')+'><td>'+E(r.id+' '+r.p.value+(r.p.dnp?' DNP':''))+'<td>'+E(r.a+' → '+r.b)+'<td><input type="number" step="any" value="'+(r.r??'')+'"></tr>').join('')+'</table></div></details><button class="primary wide" id="dcnet">计算电压、电流与损耗</button><div id="netAnswer"></div>');
 set('ns',src);set('ng',g);
 const clear=()=>{if(id('netAnswer'))html('netAnswer','')};
 id('inside').oninput=clear;
 on('addSink',()=>{clear();let row=document.createElement('div');row.className='row';row.innerHTML='<select>'+options+'</select><input type="number" step="any" placeholder="电流 mA">mA<button>移除</button>';row.querySelector('button').onclick=()=>{row.remove();clear()};id('sinks').append(row)});
 on('dcnet',()=>{
 try{
 let rs=$$('[data-r]').filter(e=>e.querySelector('input').checked).map(e=>({...all[e.dataset.r],r:parseFloat(e.querySelector('input[type=number]').value)})),sinks=$$('#sinks .row').map(e=>({n:e.querySelector('select').value,i:parseFloat(e.querySelector('input').value)*.001}));
 if(!rs.length)throw Error('请选择至少一个带网络和明确阻值的电阻。');
 let result=networkSolve(rs,val('ns'),val('ng'),+val('nv'),sinks);
 if(!result.branches.length)throw Error('没有与电源或地相连的有效支路。');
 const num=v=>v==null?'—':Number(v.toPrecision(7));
 html('netAnswer',notice('电源电流 '+num(result.current*1000)+' mA　电阻损耗 '+num(result.loss*1000)+' mW　负载 '+num(result.demand*1000)+' mW','good')+'<p>已纳入 '+result.branches.length+' 条支路，未选择 '+(all.length-rs.length)+' 条，浮空跳过 '+result.excluded+' 条。仅接地或仅接电源且没有负载的支路电流为零。</p><table><tr><th>网络<th>电压 V</tr>'+result.values.map(([k,v])=>line(k,String(num(v)))).join('')+'</table><h3>电流正方向为网络 1 → 2</h3><table><tr><th>位号<th>压差 V<th>电流 mA<th>损耗 mW</tr>'+result.branches.sort((a,b)=>b.w-a.w).map(r=>'<tr><td>'+E(r.id)+'<td>'+num(r.v)+'<td>'+num(r.i==null?null:r.i*1000)+'<td>'+num(r.w*1000)+'</tr>').join('')+'</table>');
 }catch(e){html('netAnswer',notice(e.message,'warn'))}
 id('netAnswer').scrollIntoView({block:'start'})
 })
}
actions.network=network;
