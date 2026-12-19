'use strict';
const $=s=>document.querySelector(s), $$=s=>[...document.querySelectorAll(s)], id=s=>document.getElementById(s), val=s=>id(s).value, set=(s,v)=>id(s).value=v??'', txt=(s,v)=>id(s).textContent=v, html=(s,v)=>id(s).innerHTML=v, show=(s,v)=>id(s).hidden=!v, on=(s,f)=>id(s).onclick=f;
const E=v=>String(v??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'","&#39;"), fmt=(v,n=2)=>v==null?'—':Number(v.toFixed(n)).toString(), fmtV=v=>v.toFixed(4), uniq=a=>[...new Set(a)], opt=(v,t)=>'<option value="'+E(v)+'">'+E(t??v)+'</option>', notice=(s,c='info')=>'<div class="'+c+'">'+E(s)+'</div>', line=(a,b)=>'<tr><td>'+E(a)+'</td><td>'+E(b||'—')+'</td></tr>', btn=(op,label,cls='')=>'<button class="'+cls+'" data-action="'+op+'">'+label+'</button>';
const icons={wave:"M2 12h4l4-9 4 18 4-9h4",zap:'M13 2 4 14h7l-1 8 10-13h-8z',open:'M3 18V5h6l2 3h10v3M3 19l3-8h16l-3 8Z',chip:'M5 5h14v14H5z M9 9h6v6H9z M9 2v3m6-3v3M9 19v3m6-3v3M2 9h3m-3 6h3m14-6h3m-3 6h3',book:'M12 6Q7 3 2 5v14q5-2 10 1 5-3 10-1V5q-5-2-10 1v14',chart:'M3 3v17h18 M8 15v-5m5 5V5m5 10V8',help:'M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0M9 9a3 3 0 1 1 4 3l-1 2m0 3v.1',save:'M4 3H17l4 4v14H3V3zM8 3v6h8V3M7 21v-8h10v8',layers:'M2 7l10-5 10 5-10 5zM2 12l10 5 10-5M2 17l10 5 10-5',play:'M6 4v16l14-8z',fit:'M3 9V3h6m6 0h6v6M3 15v6h6m6 0h6v-6',plus:'M12 4v16M4 12h16'};
function icon(k,w=17){return '<svg width="'+w+'" height="'+w+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" stroke-linecap="round"><path d="'+icons[k]+'"/></svg>'}
$$('[data-i]').forEach(e=>e.insertAdjacentHTML('afterbegin',icon(e.dataset.i)));
const bridge=window.chrome.webview, send=(op,o={})=>bridge.postMessage({op,...o});
let board,rev,tools={},tab='copper',cfg,layers=[],range={},answer=null,comparison='',docs=[],doc,selected,focus,probing='',pinList=[],inspection='',view='board',toastTimer,refining=false,layerOrder=[],lastPage=null,evidence=null;
const abc=['a','b','c','d'],labels=['电源正端','负载正端','负载地','电源地'],roles={copper:'铜层',preview:'预览',outline:'边框',unknown:'待确认',other:'辅助'},modal=$('dialog'),floating=n=>!n||['NC','N/C','No Net','<no net>'].includes(n)||n.startsWith('unconnected-'),model=p=>p.mpn||p.value||p.device||'',target=p=>p.id+' '+model(p).slice(0,90);
function toast(msg){txt('toast',msg);show('toast',true);clearTimeout(toastTimer);toastTimer=setTimeout(()=>show('toast',false),6500)}
on('toast',()=>show('toast',false));
window.onerror=(msg,url,line,col)=>{send('diagnostic',{message:msg+' '+line+':'+col});toast('界面出现异常，请重新打开工程。')};
function dialog(title,body){id('inside').oninput=null;txt('dialogTitle',title);html('inside',body);if(!modal.open)modal.showModal();id('inside').scrollTop=0}
const close=()=>modal.close();
function nav(t){
 tab=t;$$('main>section').forEach(e=>e.hidden=e.id!==t);$$('nav button').forEach(e=>e.classList.toggle('on',e.dataset.nav===t));
 if(t==='transient')caps();if(t==='copper')draw();if(t==='report')report();if(t==='parts')parts();
}
function pinToPoint(t){return {label:t.label,layer:t.layer,net:t.net,x:t.x,y:t.y,radius:cfg.radius||cfg.a?.radius||.18}}
function loadBoard(d){show('toast',false);
 board=d.board;rev=d.revision;docs=[];doc=null;lastPage=null;evidence=null;answer=null;comparison='';focus=null;probing='';inspection='';selected=board.items.find(p=>p.kind==='芯片')||board.items[0];view='board';
 for(let key of ['query','keyword','component','pin','picks','key'])set(key,'');
 html('evidence','');set('stage','supply');id('images').checked=false;
 layers=d.state?.layers||board.layers.filter(l=>l.role==='copper').map(l=>l.name);
 cfg=d.state?.config||{voltage:5,amps:2,temp:20,depth:1.6,thick:35,plating:20,pitch:.1,extra:0,multi:layers.length>1&&board.holes.some(h=>h.plated),loop:board.demo,mode:'current',load:0,copper:{...board.designCopper},spacing:[],isolate:false,ox:0,oy:0};
 pinList=board.items.flatMap(p=>p.pins.map(t=>({...t,label:p.id+'.'+t.no,part:p.id,skip:p.dnp})));
 netInit();
 range=d.state?.range||{};
 if(board.demo&&!d.state){['J1.1','U1.1','U1.2','J1.2'].forEach((n,i)=>cfg[abc[i]]=pinToPoint(pinList.find(t=>t.label===n)));range={target:'U1.1 VIN',min:4.75,max:5.25,source:'教学假设',condition:'示例负载',confirmed:true}}
 txt('projectName',board.title);id('projectName').title=board.title;txt('type',board.type||'本地工程');show('append',d.append);
 const nets=uniq(pinList.map(t=>t.net).filter(n=>!floating(n))).sort();
 txt('stats',board.items.length+' 个器件　'+netsIndex.size+' 个网络　'+layers.length+' 个铜层');
 txt('checks','导入信息 · '+board.notes.length);
 html('kind',opt('','全部类别')+uniq(board.items.map(p=>p.kind)).map(n=>opt(n)).join(''));
 html('net',opt('','全部网络')+nets.map(n=>opt(n)).join(''));
 html('chips',board.items.filter(p=>p.kind==='芯片'||p.kind==='稳压器').map(p=>opt(target(p))).join(''));
 html('layer',board.layers.map(l=>opt(l.name,l.name+(l.role!=='copper'?' · '+roles[l.role]:''))).join('')||opt('','焊盘位置'));
 id('refs').classList.toggle('on',board.preview||board.items.length<100);sync();manual();setupTransient();fit();nav(layers.length||board.preview||!board.items.length?'copper':'parts');
}
function sync(){
 for(const k of ['voltage','mode','extra'])set(k,cfg[k]);
 id('loop').checked=cfg.loop;loadField();connectors();metrics()
}
function loadField(){
 let m=val('mode');txt('loadTitle',m==='current'?'负载电流':m==='resistor'?'负载电阻':m==='device'?'输出电流':'负载功率');txt('unit',m==='current'||m==='device'?'A':m==='resistor'?'Ω':'W');set('load',m==='current'?cfg.amps:cfg.load)
}
function connectors(){
 txt('deviceBrief',cfg.mode==='device'?({switch:'负载开关',ldo:'LDO 线性稳压器',converter:'DC/DC 恒效率'}[cfg.device?.kind]||'待设置'):'开关 / LDO / DC-DC');
 cfg.branches??=[];show('branches',cfg.mode==='current');
 txt('branchBrief',cfg.branches.length?'共 '+(cfg.branches.length+1)+' 路 · '+fmt(cfg.branches.reduce((v,t)=>v+t.amps,cfg.amps),5)+' A':'添加同网负载');
 for(let i of [0,2])html(i?'ground':'supply',[i,i+1].map(j=>{
 let k=abc[j],t=cfg[k];
 return '<button data-connector="'+k+'" class="terminal '+(i?'ret ':'')+(probing===k?'on':'')+'" title="'+E(t?t.label+' · '+t.layer+' ('+fmt(t.x,4)+', '+fmt(t.y,4)+') mm':labels[j])+'"><b>'+k.toUpperCase()+'</b><span class="clip">'+E(t?.label||labels[j])+'</span><small class="clip">'+E(t?t.net||t.layer:'选择端点')+'</small>⌄</button>'}).join(''));
 show('ground',cfg.loop);txt('stackBrief',(cfg.multi?layers.length+' 层':'单层')+' · '+cfg.thick+' μm · '+cfg.pitch+' mm');
 txt('rangeBrief',range.confirmed?(board.demo&&range.source==='教学假设'?'示例 ':'')+range.min+' – '+range.max+' V':'待确认');
 html('reminder',!layers.length?notice('请追加同版铜层 Gerber 和钻孔。','warn'):!cfg.loop?notice('仅分析供电路径，暂按理想回流计算。'):board.demo?notice('演示板已选好四个端点。调整电流即可比较压降。'):'');
 id('solve').disabled=!layers.length;
}
function invalidate(reset=true){cache.clear();if(origin.startsWith('来自')){origin='直流参数已更改，请重新带入。';resetWave()}answer=null;if(reset)comparison='';view='board';metrics();connectors();draw()}
function changePoint(k,t){
 if((k==='b'||k==='c'&&cfg.c)&&(range.confirmed||cfg.device)&&(!cfg[k]||cfg[k].label!==t.label||cfg[k].layer!==t.layer||cfg[k].x!==t.x||cfg[k].y!==t.y)){range={};clearDevice();toast('负载端已更换，请重新确认工作范围及模型。')}
 if(k==='c'||k==='d')cfg.loop=id('loop').checked=true;
 if(cfg.branches.length){cfg.branches=[];toast('已更换端点，请重新确认其他负载。')}
 cfg[k]=pinToPoint(t);probing='';focus=null;inspection='';if(t.layer)set('layer',t.layer);invalidate();nav('copper');limitsBrief()
}
function metrics(){
 let r=answer;
 let multi=r?.readings?.length>0; txt('summaryTitle',r?.device?'芯片输入工作点':multi?'多负载 · 主负载 B':'直流工作点');
 const values=[[multi?'主负载电压':'到达负载',r?fmtV(r.delivered):null,'V'],[multi?'主负载压降':'总压降',r?fmt(r.drop*1000,3):null,'mV'],[multi?'总电流':'回路电流',r?fmt(r.amps,5):null,'A'],['路径损耗',r?fmt(r.totalW*1000,3):null,'mW']];
 html('metrics',values.map(([k,v,u],i)=>'<div><small>'+k+'</small><b '+(!i?'id="heroValue"':'')+'>'+(v?v+' <em>'+u+'</em>':'—')+'</b></div>').join(''));
 html('judgment',!r?'':r.device&&r.device.work.valid&&r.device.corners.some(p=>!p.valid||range.confirmed&&(p.vin<range.min||p.vin>range.max))?'<span class="warn">对比工况超限，见报告</span>':r.device&&!r.device.work.valid?'<span class="warn">'+E(r.device.work.issue)+'</span>':!range.confirmed?'<span class="badge">未设工作范围</span>':within()?'<span class="good">电压在设定范围内</span>':'<span class="warn">电压超出设定范围</span>');
 html('compare',r?(comparison?E(comparison):multi?r.readings.length+' 路负载 · 逐路电压与工作范围见报告':'供电 '+fmt(r.supply.mv)+' mV　'+(r.ground?'回流 '+fmt(r.ground.mv)+' mV':'理想回流')+'　总串阻 '+fmt(r.totalR*1000,3)+' mΩ')+'<span class="spacer"></span>'+btn('refine','细化复算','link'):'选择焊盘或在板上点选端点，然后运行分析。');
 for(const b of $$('[data-map]'))b.disabled=b.dataset.map!=='board'&&!r;
 show('stage',!!r?.ground);if(!r?.ground)set('stage','supply')
}
function within(){return answer.delivered>=range.min&&answer.delivered<=range.max}
for(const key of ['voltage','load','extra'])id(key).oninput=()=>{cfg[key==='load'&&cfg.mode==='current'?'amps':key]=Number(val(key));invalidate()};
id('loop').onchange=()=>{if(cfg.branches.length){cfg.branches=[];toast('回流设置已更改，请重新选择其他负载。')}cfg.loop=id('loop').checked;invalidate()};
id('mode').onchange=()=>{if(val('mode')==='device'){set('mode',cfg.mode);editDevice();return}delete cfg.device;if(cfg.branches.length){cfg.branches=[];toast('已切换为单负载。')}cfg.mode=val('mode');if(cfg.mode!=='current')cfg.load=cfg.mode==='power'?cfg.voltage*cfg.amps:+(cfg.voltage/(cfg.amps||1)).toFixed(6);loadField();invalidate()};
function solve(refine=false){
 if(board.preview)return toast('当前只有布局预览。请追加同版正片铜层和钻孔后再计算。');
 const config=structuredClone(cfg);
 if(!config.a||!config.b||config.loop&&(!config.c||!config.d))return toast('请先选择所有启用的端点。');
 if(refine)config.pitch=+(config.pitch*.8).toFixed(5);
 if(config.pitch<.005)return toast('最小步长为 0.005 mm。');
 if(!refine&&['load','voltage','extra'].some(k=>val(k)===''))return toast('请输入完整的工况参数。');
 refining=refine;send(refine?'refine':'solve',{config,layers,revision:rev})
}
on('solve',()=>solve());
function solved(d){
 if(d.revision!==rev)return;
 if(origin.startsWith('来自')){origin='直流结果已更新，请重新带入。';resetWave()}let old=answer;answer=d.result;cfg=answer.inputs;
 comparison=old&&d.refined?old.inputs.pitch+' → '+cfg.pitch+' mm，电阻变化 '+fmt(100*(answer.totalR/old.totalR-1),3)+'%'+(Math.abs(answer.totalR/old.totalR-1)>.03?'，对网格敏感':''):'';
 view='voltage';probing='';focus=null;inspection='';set('stage','supply');set('layer',cfg.a.layer);sync();nav('copper')
}
function save(kind){send('export',{kind,current:!!answer,state:{config:cfg,layers,range,comparison}})}
const canvas=$('canvas'),ctx=canvas.getContext('2d'),off=document.createElement('canvas'),brush=off.getContext('2d');
id('surface').insertAdjacentHTML('beforeend','<div id="reading"></div>');
let lastProbe=0;
let zoom=1,mx=0,my=0,W,H,S,X,Y,drag,request=0,cache=new Map(),currentLayer='';
function fit(){if(!board)return;const [a,b,c,d]=board.viewBox||board.box;mx=(a+c)/2;my=(b+d)/2;zoom=1;draw()}
function draw(){cancelAnimationFrame(request);request=requestAnimationFrame(paint)}
function toBoard(x,y){return [(x-X)/S,(Y-y)/S]}
function changeZoom(f,x=W/2,y=H/2){
 const [a,b]=toBoard(x,y),next=Math.max(.25,Math.min(180,zoom*f)),k=zoom/next;
 mx=a+(mx-a)*k;my=b+(my-b)*k;zoom=next;draw()
}
function paint(){txt('reading','');show('tip',false);
 if(!board||tab!=='copper'||!canvas.clientWidth)return;
 W=canvas.clientWidth;H=canvas.clientHeight;
 const ratio=Math.min(devicePixelRatio,2);canvas.width=off.width=Math.round(W*ratio);canvas.height=off.height=Math.round(H*ratio);ctx.scale(ratio,ratio);
 let [a,b,c,d]=board.viewBox||board.box;
 S=Math.min((W-70)/(c-a),(H-62)/(d-b))*zoom;S=Math.max(.05,S);X=W/2-mx*S;Y=H/2+my*S;
 const x=u=>X+u*S,y=v=>Y-v*S;
 currentLayer=val('layer');let active=board.layers.find(l=>l.name===currentLayer),stage=answer?.[val('stage')],heat=view!=='board'&&stage,im=heat&&stage.maps.find(m=>m.name===currentLayer);
 function fig(g,f){
  let q=f.data;g.beginPath();
  switch(f.kind){
   case 'l':g.lineWidth=Math.max(q[4],.55/S);g.moveTo(q[0],q[1]);g.lineTo(q[2],q[3]);g.stroke();return;
   case 'c':g.arc(q[0],q[1],q[2]/2,0,Math.PI*2);break;
   case 'r':g.rect(q[0]-q[2]/2,q[1]-q[3]/2,q[2],q[3]);break;
   case 'o':g.roundRect(q[0]-q[2]/2,q[1]-q[3]/2,q[2],q[3],Math.min(q[2],q[3])/2);break;
   default:g.moveTo(q[0],q[1]);for(let k=2;k<q.length;k+=2)g.lineTo(q[k],q[k+1]);g.closePath()
  }
  g.fill('evenodd')
 }
 function film(l,base,alpha){
  if(!l)return;
  let g=brush;g.resetTransform();g.clearRect(0,0,off.width,off.height);g.setTransform(S*ratio,0,0,-S*ratio,X*ratio,Y*ratio);g.lineCap='round';g.lineJoin='round';
  for(let f of l.shapes){
   g.globalCompositeOperation=f.clear?'destination-out':'source-over';
   let big=f.kind==='p'&&f.data.length>16&&!f.pin;
   let color=inspection?(netName(f)===inspection?(big?'#20aa93':'#59ffd2'):big?'#16474e':'#42646a'):f.pin&&!heat?'#ffe5a4':big&&!heat&&l.role!=='outline'?'#247b6f':base;
   g.strokeStyle=g.fillStyle=color;fig(g,f)
  }
  g.globalCompositeOperation='source-over';
  ctx.globalAlpha=alpha;ctx.drawImage(off,0,0,W,H);ctx.globalAlpha=1
 }
 if(board.demo){
  ctx.fillStyle='#0c4d47';ctx.beginPath();ctx.roundRect(x(0),y(40),64*S,40*S,2*S);ctx.fill();
  ctx.save();ctx.fillStyle='#bbebdba8';ctx.font='bold '+(S*1.2)+'px Segoe UI';ctx.fillText('BoardScope   /   DC · 02',x(8),y(5));ctx.restore()
 }
 film(active,heat?'#4c6870':active?.side==='bottom'?'#86cecd':'#e7ad60',heat ? .40 : 1);
 if(active?.role!=='outline')film(board.layers.find(l=>l.role==='outline'),'#88c2bc',.85);
 if(!active){ctx.fillStyle='#ecc589';for(const t of pinList)if(t.x!=null){ctx.beginPath();ctx.arc(x(t.x),y(t.y),Math.max(1,S*(t.diameter||.45)/2),0,7);ctx.fill()}}
 if(im){
  if(!cache.has(im)){let pair={};cache.set(im,pair);for(const k of ['voltage','watts','density']){let img=pair[k]=new Image();img.onload=draw;img.src='data:image/png;base64,'+im[k]}}
  let img=cache.get(im)[view],box=stage.box;ctx.imageSmoothingEnabled=false;
  if(img.complete&&img.naturalWidth)ctx.drawImage(img,x(box[0]),y(box[3]),(box[2]-box[0])*S,(box[3]-box[1])*S)
 }
 for(const hole of board.holes){
  ctx.beginPath();ctx.arc(x(hole.x),y(hole.y),Math.max(.5,hole.d*S/2),0,7);ctx.fillStyle='#0b202b';ctx.fill();
  if(hole.plated&&S*hole.d>2){ctx.strokeStyle='#ffdfa1';ctx.lineWidth=.7;ctx.stroke()}
 }
 if(inspection&&!board.mismatchedDrill)for(let t of pinList)if(t.x!=null&&t.net===inspection&&t.layer===currentLayer){ctx.beginPath();ctx.arc(x(t.x),y(t.y),Math.max(3,(t.diameter||.5)*S*.56),0,7);ctx.strokeStyle='#7dffb8';ctx.lineWidth=1.5;ctx.stroke()}
 const marked=abc.slice(0,cfg.loop?4:2).filter(k=>cfg[k]?.layer===currentLayer);
 let occupied=[];ctx.textAlign='center';ctx.textBaseline='middle';
 renderNetLabels(x,y,occupied,marked);
 for(let p of board.items){
  if(inspection&&focus!==p)continue;
  if(p.x==null||p.layer!==currentLayer&&active&&focus!==p)continue;
  let xx=x(p.x),yy=y(p.y);if(xx<-80||xx>W+80||yy<-80||yy>H+80)continue;
  let pins=p.pins.filter(t=>t.x!=null),left=Math.min(xx,...pins.map(t=>x(t.x))),right=Math.max(xx,...pins.map(t=>x(t.x))),top=Math.min(yy,...pins.map(t=>y(t.y))),bottom=Math.max(yy,...pins.map(t=>y(t.y)));
  if(focus===p||board.demo&&!heat&&p.kind!=='测试点'){
    ctx.strokeStyle=focus===p?'white':'#d2fff685';ctx.lineWidth=focus===p?2.2:1;let m=Math.max(4,S*(p.kind==='连接器'?2.1:1.05));
    ctx.strokeRect(left-m,top-m,right-left+2*m,bottom-top+2*m)
  }
  if(!id('refs').classList.contains('on')&&focus!==p)continue;
  let nx=xx,ny=top-12-(board.demo?(p.kind==='连接器'?2:1)*S:0);
  if(board.demo){
    if(p.kind==='电阻'||p.kind==='电容'||p.kind==='测试点')ny=bottom+S+10;
    if(p.id==='TP5')ny=top-S-10;
    if(p.id==='U1'){nx=xx+S*6.6;ny=yy-4*S}
    if(p.id==='J1')ny=top-3*S;
    if(p.id==='C4')ny=bottom+S+10;
    if(p.id==='R1'||p.id==='R2')ny=bottom+S+11
  }
  ctx.font='600 12px Segoe UI';let w=ctx.measureText(p.id).width+7;
  if(focus!==p&&occupied.some(([a,b,c])=>Math.abs(a-nx)<(w+c)/2&&Math.abs(b-ny)<19))continue;
  occupied.push([nx,ny,w]);ctx.fillStyle='#0f2b35ce';ctx.fillRect(nx-w/2,ny-7,w,15);ctx.fillStyle=p.dnp?'#b7a99c':'#ebf7ef';ctx.fillText(p.id,nx,ny)
 }
 for(const k of marked){
  let t=cfg[k],xx=x(t.x),yy=y(t.y),j=abc.indexOf(k),blue=j>1,dx=(k==='a'||k==='d'?-1:1)*21,dy=(blue?1:-1)*25;
  if(xx+dx<13||xx+dx>W-13)dx=-dx;if(yy+dy<13||yy+dy>H-13)dy=-dy;
  let color=blue?'#8ad0ff':'#ffd26c';
  ctx.lineWidth=1.7;ctx.strokeStyle=color;ctx.beginPath();ctx.moveTo(xx,yy);ctx.lineTo(xx+dx,yy+dy);ctx.stroke();
  ctx.beginPath();ctx.arc(xx,yy,Math.max(4,t.radius*S),0,7);ctx.strokeStyle='white';ctx.stroke();
  ctx.beginPath();ctx.arc(xx+dx,yy+dy,11,0,7);ctx.fillStyle=color;ctx.fill();ctx.strokeStyle='#152c36';ctx.stroke();ctx.fillStyle='#112836';ctx.font='bold 13px Segoe UI';ctx.fillText(k.toUpperCase(),xx+dx,yy+dy)
 }
 cfg.branches?.forEach((branch,i)=>{for(let t of [branch.plus,branch.minus]){
   if(!t||t.layer!==currentLayer)continue;
   const xx=x(t.x),yy=y(t.y),p=branch.plus===t;
   ctx.beginPath();ctx.arc(xx,yy,6,0,7);ctx.strokeStyle=p?'#ffd26c':'#8ad0ff';ctx.lineWidth=2;ctx.stroke();
   ctx.font='bold 11px Segoe UI';ctx.fillStyle='#172939';ctx.fillRect(xx+4,yy-10,22,15);ctx.fillStyle='white';ctx.fillText((p?'B':'C')+(i+2),xx+15,yy-3)
  }});
 $$('[data-map]').forEach(e=>e.classList.toggle('on',e.dataset.map===view));
 txt('probe',probing?'点选 '+probing.toUpperCase()+' · '+labels[abc.indexOf(probing)]+'　Esc 取消':inspection?'高亮 '+inspection+'　Esc 清除':active?.name||'仅焊盘坐标');id('probe').classList.toggle('active',!!probing);
 html('legend',heat?(im?'0 <i class="'+(view==='watts'?'power':'')+'"></i> '+(view==='density'?fmt(stage.peakJ,2)+' A/mm² · √ 色阶':view==='watts'?fmt(stage.peak,3)+' mW/mm² · √ 色阶':fmt(stage.maxMv??stage.mv,3)+' mV'):'本层无该路径结果'):fmt(c-a)+' × '+fmt(d-b)+' mm　·　'+fmt(zoom*100,0)+'%');
 html('boardHint',!layers.length?'未读到铜层，请追加同版光绘。':heat?(view==='density'?'面内电流密度 · ':view==='watts'?'面损耗密度 · ':answer.readings?.length&&val('stage')==='ground'?'地电位抬升 · ':'相对本段起点 · ')+(val('stage')==='supply'?'供电':'回流')+'　'+stage.maps.map(m=>'<button data-layer="'+E(m.name)+'" class="'+(currentLayer===m.name?'on':'')+'">'+E(m.name)+'</button>').join(''):'单击高亮网络　双击或 Shift 单击设置端点<span class="spacer"></span>'+board.holes.length+' 个钻孔')
 if(inspection&&view==='board'&&!probing){
  const n=netsIndex.get(inspection);
  if(n){
   html('boardHint','<b>'+E(inspection)+'</b> · '+n.pins.length+' 个引脚 · '+(n.perLayer.has(currentLayer)?n.perLayer.size+' 层':'本层无标注')+(n.shapes?'':' · 仅引脚')+'<span class="spacer"></span><button id="unpinNet">清除</button>'+(n.perLayer.size>1?'<button id="nextNet">下一层</button>':''));
   on('unpinNet',()=>selectNet(''));if(id('nextNet'))on('nextNet',stepNet)
  }
 }
}
new ResizeObserver(draw).observe(canvas);
id('layer').onchange=()=>{focus=null;draw()};
id('stage').onchange=()=>{set('layer',answer[val('stage')].maps[0]?.name);draw()};
// Names used for inspection never change the electrical model or terminal selection.
const netName=f=>floating(f.net)?(f.displayNet||''):f.net;
const netTone=n=>/GND|VSS|^0$/i.test(n)?'#98d9ff':/VCC|VDD|V[0-9]+V|VB|VIN|VPR[A-Z]*|PWR|KL[0-9]{2}|\dV/i.test(n)?'#ffd174':'#7fffe1';
let netsIndex=new Map(),netBoxes=[],netRegions=new Map(),netSequence=[];
function netInit(){
 netsIndex=new Map();netRegions=new Map();netBoxes=[];show('tip',false);
 function get(name){if(!netsIndex.has(name))netsIndex.set(name,{name,pins:[],perLayer:new Map(),shapes:0});return netsIndex.get(name)}
 const tracks=board.layers.filter(l=>['copper','preview','unknown'].includes(l.role));
 function put(n,k,x,y,weight,tag='',box=[x,y,x,y]){
  let a=n.perLayer.get(k);
  if(!a){a={box:[...box],items:[]};n.perLayer.set(k,a)}
  a.items.push({x,y,weight,tag});
  for(let i=0;i<4;i++)a.box[i]=(i<2?Math.min:Math.max)(a.box[i],box[i]);
 }
 for(const layer of tracks){
  const index={figs:[],named:false};netRegions.set(layer.name,index);
  for(const f of layer.shapes){
   let a=f.data,x=a[0],y=a[1],w=a[2]/2,h=f.kind==='c'?w:a[3]/2,score=1;
   if(f.kind==='p'){
    let l=x,r=x,d=y,u=y;
    for(let i=2;i<a.length;i+=2){l=Math.min(l,a[i]);d=Math.min(d,a[i+1]);r=Math.max(r,a[i]);u=Math.max(u,a[i+1])}
    x=(l+r)/2;y=(u+d)/2;w=(r-l)/2;h=(u-d)/2;score=2
   }
   if(f.kind==='l'){
    w=(Math.abs(a[2]-x)+a[4])/2;h=(Math.abs(a[3]-y)+a[4])/2;score=Math.min(30,2*Math.hypot(a[2]-x,a[3]-y))+3;x=(a[2]+x)/2;y=(a[3]+y)/2
   }
   let box=[x-w,y-h,x+w,y+h];index.figs.push({f,box});
   let name=netName(f);if(f.clear||floating(name))continue;
   let n=get(name);index.named=true;n.shapes++;put(n,layer.name,x,y,score,'',box);
  }
 }
 for(const p of pinList){
  if(floating(p.net))continue;
  let n=get(p.net);n.pins.push(p);
  if(!board.mismatchedDrill&&p.x!=null&&netRegions.has(p.layer))put(n,p.layer,p.x,p.y,/^(U|IC)/i.test(p.part)?17:9,p.label);
 }
 const rank=n=>/^(N\d+|Net-\(|unnamed)/i.test(n.name)?4:netTone(n.name)==='#ffd174'?0:netTone(n.name)==='#98d9ff'?1:/CAN|SPI|SCL|SDA|CLK|MISO|MOSI|USB|TX|RX/i.test(n.name)?2:3;
 const list=[...netsIndex.values()].sort((a,b)=>rank(a)-rank(b)||b.pins.length-a.pins.length||a.name.localeCompare(b.name));
 netSequence=uniq([...list.filter(n=>rank(n)===1).slice(0,1),...list.filter(n=>rank(n)===0).slice(0,4),...list.filter(n=>rank(n)===2).slice(0,2),...list]);
 for(const n of list)for(const a of n.perLayer.values())a.items.sort((a,b)=>b.weight-a.weight);
 id('netFind').disabled=!list.length;id('netNames').disabled=!list.some(n=>n.perLayer.size);
}
function netAt(x,y){
 const idx=netRegions.get(currentLayer);
 if(!idx)return '';
 for(let i=idx.figs.length-1;i>=0;i--){
  const {f,box:b}=idx.figs[i];if(x<b[0]||x>b[2]||y<b[1]||y>b[3])continue;
  const a=f.data,dx=x-a[0],dy=y-a[1];let yes=false;
  if(f.kind==='p'){
   for(let k=0,j=a.length-2;k<a.length;j=k,k+=2)if((a[k+1]>y)!==(a[j+1]>y)&&x<a[k]+(y-a[k+1])*(a[j]-a[k])/(a[j+1]-a[k+1]))yes=!yes
  }else if(f.kind==='l'){
   const u=a[2]-a[0],v=a[3]-a[1],t=Math.max(0,Math.min(1,(dx*u+dy*v)/(u*u+v*v||1)));
   yes=Math.hypot(dx-t*u,dy-t*v)<=a[4]/2
  }else if(f.kind==='o'){
   const r=Math.min(a[2],a[3])/2;
   yes=Math.hypot(Math.max(0,Math.abs(dx)-a[2]/2+r),Math.max(0,Math.abs(dy)-a[3]/2+r))<=r
  }else yes=f.kind==='r'||Math.hypot(dx,dy)<=a[2]/2;
  if(yes)return f.clear||floating(netName(f))?'':netName(f)
 }
 return ''
}
function netPick(px,py){
 if(probing||view!=='board')return null;
 const badge=netBoxes.find(b=>Math.abs(b.x-px)<b.w/2&&Math.abs(b.y-py)<10);
 if(badge)return {name:badge.name,tag:''};
 const [x,y]=toBoard(px,py),n=netAt(x,y),pin=nearest(x,y);
 if(n)return {name:n,tag:pin?.net===n?pin.label:''};
 if(pin&&!floating(pin.net)&&!netRegions.get(currentLayer)?.named&&!board.mismatchedDrill&&Math.hypot(pin.x-x,pin.y-y)<=Math.min(.29,4/S))return {name:pin.net,tag:pin.label};
 return null
}
function selectNet(name,adjust=false,pin=null){
 const data=netsIndex.get(name);if(name&&!data?.perLayer.size)return toast('该网络未提供板上坐标。');
 inspection=name;focus=null;show('tip',false);
 if(!data){draw();return}
 view='board';probing='';connectors();
 if(pin){set('layer',pin.layer);mx=pin.x;my=pin.y;zoom=4}
 else{
  if(!data.perLayer.has(val('layer')))set('layer',[...data.perLayer.keys()][0]);
  if(adjust){
   const [a,b,c,d]=board.viewBox||board.box,base=Math.min((W-70)/(c-a),(H-62)/(d-b));
   const [l,r,u,v]=data.perLayer.get(val('layer')).box;
   zoom=Math.max(1,Math.min(30,Math.min((W-112)/Math.max(6,u-l),(H-100)/Math.max(6,v-r))/Math.max(base,.05)));
   mx=zoom===1?(a+c)/2:(l+u)/2;my=zoom===1?(b+d)/2:(r+v)/2
  }
 }
 draw()
}
function stepNet(){
 const n=netsIndex.get(inspection);if(!n)return;
 const ks=board.layers.map(l=>l.name).filter(k=>n.perLayer.has(k));
 if(ks.length){set('layer',ks[(ks.indexOf(val('layer'))+1)%ks.length]);selectNet(n.name,true)}
}
function renderNetLabels(x,y,occupied,marked){
 netBoxes=[];
 if(view!=='board'||probing||!id('netNames').classList.contains('on'))return;
 const count=Math.max(3,Math.min(38,Math.floor(W*H/(zoom<1.5?14500:9700))));
 ctx.font='bold 12px "Microsoft YaHei UI", sans-serif';ctx.lineWidth=1;
 const fixed=marked.map(k=>[x(cfg[k].x),y(cfg[k].y)]);
 for(const net of netSequence){
  if(netBoxes.length>=count)break;
  if(inspection&&inspection!==net.name)continue;
  let sites=net.perLayer.get(currentLayer)?.items;if(!sites)continue;
  let drawn=0;
  if(inspection)sites=sites.filter(r=>r.tag).concat(sites.filter(r=>!r.tag));
  for(const s of sites){
   if(netBoxes.length>=count||drawn&&(!inspection||!s.tag||net.pins.length>40))break;
   let a=x(s.x),b=y(s.y);
   if(a<1||a>W-1||b<2||b>H-1||(!s.tag&&netAt(s.x,s.y)!==net.name))continue;
   let text=inspection&&s.tag?s.tag:net.name;
   if(text.length>29)text=text.slice(0,27)+'…';
   let w=ctx.measureText(text).width+14,d=a<W/2?-1:1,v=b<H/2?-1:1;
   const options=[[d,v],[d,-v],[-d,v],[-d,-v],[d,0],[-d,0]];
   for(const [dx,dy] of options){
    let u=a+dx*(w/2+12),z=b+dy*18;
    if(u-w/2<6||u+w/2>W-8||z<13||z>H-13||z<53&&u-w/2<225||z<130&&u+w/2>W-64||z>H-55)continue;
    if(occupied.some(([ox,oy,ow])=>Math.abs(ox-u)<(w+ow)/2+3&&Math.abs(oy-z)<23)||fixed.some(([px,py])=>Math.abs(px-u)<w/2+32&&Math.abs(py-z)<38))continue;
    const tone=inspection?'#74ffdb':netTone(net.name);
    ctx.strokeStyle=ctx.fillStyle=tone;ctx.beginPath();ctx.moveTo(a,b);ctx.lineTo(u-dx*w/2,z);ctx.stroke();ctx.beginPath();ctx.arc(a,b,2,0,7);ctx.fill();
    ctx.fillStyle='#07222ff0';ctx.fillRect(u-w/2,z-10,w,20);ctx.fillStyle=tone;ctx.fillRect(u-w/2,z-10,1,20);ctx.fillText(text,u,z);
    occupied.push([u,z,w]);netBoxes.push({x:u,y:z,w,name:net.name});drawn++;break
   }
  }
 }
}
function netDialog(){
 dialog('查找网络','<input id="netQuery" class="wide" placeholder="网名、位号或引脚，如 U1.1"><p id="netCount"></p><div class="scroll" id="netMatches" style="max-height:31vh"></div><div id="netPreview"></div>');
 const q=id('netQuery');
 function update(){
  const s=q.value.toUpperCase().trim(),eq=p=>p.label.toUpperCase()===s;
  const order=n=>n.name.toUpperCase()===s?0:n.pins.some(eq)?1:n.name.toUpperCase().startsWith(s)?2:3;
  const list=netSequence.filter(n=>n.name.toUpperCase().includes(s)||n.pins.some(p=>p.label.toUpperCase().includes(s))).sort((a,b)=>order(a)-order(b));
  txt('netCount',list.length+' / '+netSequence.length+' 个网络　·　单击名称高亮，按 F3 切层');
  html('netMatches','<table><tr><th>网络名称<th>引脚<th>层数</tr>'+list.slice(0,1000).map((n,i)=>'<tr><td><button class="link" data-netgo="'+i+'" '+(n.perLayer.size?'':'disabled')+'>'+E(n.name)+'</button><td>'+n.pins.length+'<td>'+n.perLayer.size+'</tr>').join('')+'</table>');
  const preview=n=>{
   if(!n)return html('netPreview','');
   let pins=n.pins.filter(p=>p.x!=null&&n.perLayer.has(p.layer)).sort((a,b)=>Number(eq(b))-Number(eq(a)));
   html('netPreview','<h3>'+E(n.name)+'</h3><p>'+E([...n.perLayer.keys()].join(' / ')||'没有可定位的板级坐标')+'</p><div class="row">'+pins.slice(0,60).map((p,i)=>'<button data-netpin="'+i+'">'+E(p.label)+'</button>').join('')+'</div>');
   $$('[data-netpin]').forEach(el=>el.onclick=()=>{close();selectNet(n.name,true,pins[el.dataset.netpin])});
  };
  $$('[data-netgo]').forEach(el=>{const n=list[el.dataset.netgo];el.onmouseenter=el.onfocus=()=>preview(n);el.onclick=()=>{close();selectNet(n.name,true)}});
  q.onkeydown=e=>{if(e.key==='Enter'&&list[0]?.perLayer.size){e.preventDefault();close();selectNet(list[0].name,true)}};
  preview(list[0])
 }
 q.oninput=update;update();q.focus();
}
on('netFind',netDialog);
on('netNames',()=>{const el=id('netNames');el.setAttribute('aria-pressed',el.classList.toggle('on'));draw()});
window.addEventListener('keydown',e=>{
 if(!board||tab!=='copper'||modal.open)return;
 if(e.ctrlKey&&e.key.toLowerCase()==='f'){e.preventDefault();if(!id('netFind').disabled)netDialog()}
 if(e.key==='F3'&&inspection){e.preventDefault();stepNet()}
});
on('refs',()=>{id('refs').classList.toggle('on');draw()});
canvas.onwheel=e=>{e.preventDefault();changeZoom(e.deltaY<0?1.2:1/1.2,e.offsetX,e.offsetY)};
function nearest(x,y){
 let pick=null,dist=9/S;for(let t of pinList){if(t.x==null||t.layer!==currentLayer)continue;let d=Math.hypot(x-t.x,y-t.y);if(d<dist){pick=t;dist=d}}return pick
}
canvas.onpointerdown=e=>{if(e.button!==0)return;drag=[e.clientX,e.clientY,mx,my];canvas.setPointerCapture(e.pointerId)};
canvas.onpointermove=e=>{
 const [x,y]=toBoard(e.offsetX,e.offsetY);txt('cursor',fmt(x,3)+' , '+fmt(y,3)+' mm');
 if(!drag&&answer&&view!=='board'&&performance.now()-lastProbe>30){
  lastProbe=performance.now();send('probe',{stage:val('stage'),layer:currentLayer,x,y})
 }
 if(drag){mx=drag[2]-(e.clientX-drag[0])/S;my=drag[3]+(e.clientY-drag[1])/S;draw();show('tip',false);return}
 const net=netPick(e.offsetX,e.offsetY);
 let t=nearest(x,y);if(!probing&&view==='board'&&!net&&netRegions.get(currentLayer)?.named)t=null;
 show('tip',!!(net||t));
 if(net||t){txt('tip',net?[net.name,net.tag].filter(Boolean).join('  ·  '):t.label+'  '+t.name+'  '+t.net);Object.assign(id('tip').style,{left:Math.max(0,Math.min(W-id('tip').offsetWidth-5,e.offsetX+14))+'px',top:Math.max(4,e.offsetY-39)+'px'})}
};
canvas.onpointerleave=()=>{txt('reading','');txt('cursor','');show('tip',false)};
canvas.onpointerup=e=>{
 if(!drag)return;let d=Math.hypot(e.clientX-drag[0],e.clientY-drag[1]);drag=null;if(d>4)return;
 if(!probing&&view==='board'&&!e.shiftKey){
  const hit=netPick(e.offsetX,e.offsetY);
  if(hit){selectNet(inspection===hit.name?'':hit.name);return}
  if(inspection){selectNet('');return}
 }
 if(!layers.includes(currentLayer))return toast('请先选择一个参与计算的铜层。');
 const [x,y]=toBoard(e.offsetX,e.offsetY),t=!e.shiftKey&&nearest(x,y)||{label:fmt(x,3)+', '+fmt(y,3),net:'',layer:currentLayer,x,y};
 if(probing)changePoint(probing,t);else assign(t)
};
canvas.ondblclick=e=>{
 if(probing||view!=='board'||!layers.includes(currentLayer)||modal.open)return;
 const [x,y]=toBoard(e.offsetX,e.offsetY);
 assign(nearest(x,y)||{label:fmt(x,3)+', '+fmt(y,3),net:'',layer:currentLayer,x,y})
};
canvas.onpointercancel=()=>drag=null;
window.addEventListener('keydown',e=>{if(e.key==='Escape'&&!modal.open){probing='';inspection='';focus=null;connectors();draw()}});
function assign(t){
 dialog('设置端点','<h3>'+E(t.label+'　'+(t.name||'')+'　'+t.net)+'</h3><p>'+E(t.layer)+'　'+fmt(t.x,4)+' , '+fmt(t.y,4)+' mm</p><div class="two">'+abc.map((k,i)=>'<button data-set="'+k+'">'+k.toUpperCase()+' · '+labels[i]+'</button>').join('')+'</div><p>手动选点时按住 Shift 可关闭焊盘吸附。选择 C 或 D 将启用回流。</p>');
 $$('[data-set]').forEach(e=>e.onclick=()=>{close();changePoint(e.dataset.set,t)})
}
function choose(k){
 const choices=pinList.filter(t=>t.x!=null&&layers.includes(t.layer)&&!t.skip),other=cfg[{a:'b',b:'a',c:'d',d:'c'}[k]];
 dialog(k.toUpperCase()+' · '+labels[abc.indexOf(k)],'<div class="row"><button id="manualPoint" class="primary">在板上点选</button><button id="atXY">输入坐标</button></div><input id="pinQuery" placeholder="输入位号、引脚名或网络，如 U1.1"><div id="options" class="scroll"></div><p>仅列出有坐标的已装配焊盘，优先显示同网络。也可直接点选铜箔。</p>');
 on('manualPoint',()=>{close();probing=k;inspection='';view='board';connectors();draw()});
 on('atXY',()=>{dialog('按坐标设置 '+k.toUpperCase(),'<select id="pointLayer">'+layers.map(n=>opt(n)).join('')+'</select><p>坐标单位 mm，Y 轴向上，请使用板图悬停坐标。</p><div class="two"><input type="number" id="px" placeholder="X"><input type="number" id="py" placeholder="Y"></div><button id="useXY" class="primary">确定</button>');
 set('pointLayer',layers.includes(currentLayer)?currentLayer:layers[0]);on('useXY',()=>{if(!val('px')||!val('py')||!val('pointLayer'))return;close();changePoint(k,{x:+val('px'),y:+val('py'),label:val('px')+', '+val('py'),net:'',layer:val('pointLayer')})})});
 function find(){
 let q=val('pinQuery').toLowerCase(),list=choices.filter(t=>(t.label+' '+t.net+' '+t.name).toLowerCase().includes(q)).sort((a,b)=>((b.net===other?.net)-(a.net===other?.net))||((b.label.toLowerCase()===q)-(a.label.toLowerCase()===q))).slice(0,150);
 html('options',list.map((t,i)=>'<button data-choice="'+i+'">'+E(t.label+'　'+t.name+'　'+t.net)+'<br><small>'+E(t.layer+' · '+fmt(t.x,4)+' / '+fmt(t.y,4))+'</small></button>').join('')||'<p>未找到可选焊盘</p>');
 $$('[data-choice]').forEach(e=>e.onclick=()=>{close();changePoint(k,list[e.dataset.choice])})
 }
 id('pinQuery').oninput=find;find();id('pinQuery').focus()
}
function auto(){
 let candidates=pinList.filter(t=>t.x!=null&&layers.includes(t.layer)&&!t.skip&&!floating(t.net)),pairs=[];
 for(let p of board.items.filter(p=>p.kind==='芯片'||p.kind==='稳压器')){
  let pins=candidates.filter(t=>t.part===p.id);
  for(let b of pins.filter(t=>/V(B|DD|CC|IN|BAT|BUS|PWR)|^IN$|\+|\dV|SUPPLY/i.test(t.net+' '+t.name)||t.name==='IN')){
   let sources=candidates.filter(t=>t.net===b.net&&/^(J|P|CN|TP)\d/i.test(t.part)&&t.part!==b.part);
   for(let a of sources){
    let c=pins.find(t=>/GND|VSS|^0$/i.test(t.net)&&candidates.some(d=>d.part===a.part&&d.net===t.net)),d=c&&candidates.find(t=>t.part===a.part&&t.net===c.net);
    pairs.push({a,b,c,d});
   }
  }
 }
 pairs.sort((a,b)=>!!b.d-!!a.d);
 dialog('选择候选供电路径','<p>按位号、网络名和供电脚名筛选。请核对电流方向、实际连通和负载型号。未发现同连接器地脚时只设供电段。</p><div class="menu scroll" id="options">'+(pairs.slice(0,250).map((p,i)=>'<button data-pair="'+i+'">'+E(p.a.label+' → '+p.b.label+'　'+p.b.net)+'<br><small>'+E(p.d?p.c.label+' → '+p.d.label+'　'+p.c.net:'仅供电路径')+'</small></button>').join('')||notice('未找到候选。请点击 A、B 手动选择，或追加带坐标和网络的 PCB 文件。'))+'</div>');
 $$('[data-pair]').forEach(e=>e.onclick=()=>{let p=pairs[e.dataset.pair];close();if(cfg.c&&(!p.c||p.c.label!==cfg.c.label||p.c.layer!==cfg.c.layer)){range={};clearDevice()}cfg.loop=id('loop').checked=!!p.d;cfg.c=cfg.d=null;for(let k of abc)if(p[k])changePoint(k,p[k])})
}
function field(key,text,v){return '<label>'+text+'<input type="number" step="any" id="'+key+'" value="'+E(v)+'"></label>'}
function stack(){
 let films=board.layers.filter(l=>['copper','unknown'].includes(l.role)),order=uniq([...layers,...films.map(f=>f.name)]).filter(n=>films.some(f=>f.name===n));
 const row=n=>{let f=films.find(l=>l.name===n);return '<tr data-film="'+E(n)+'"><td><input type="checkbox" '+(layers.includes(n)?'checked':'')+'><td>'+E(n)+(f.trusted?f.role==='unknown'?' · 待确认':'':' · 不支持')+'<td><input type="number" step="any" placeholder="默认" value="'+E(cfg.copper?.[n]??'')+'"><td><button class="smallbtn" data-up>↑</button> <button class="smallbtn" data-down>↓</button></tr>'};
 dialog('叠层与网格','<div class="three">'+[['thick','默认铜厚 μm'],['plating','孔铜 μm'],['depth','板厚 mm'],['temp','铜温 ℃'],['pitch','网格步长 mm'],['radius','接触半径 mm']].map(([k,s])=>field(k,s,k==='radius'?cfg.radius??cfg.a?.radius??.18:cfg[k])).join('')+'</div><label class="row"><input type="checkbox" id="multi" '+(cfg.multi?'checked':'')+'>跨层计算，使用 PTH 连接</label><p>按顶层到底层排序。请只勾选完整同版正片铜层。缺层会影响孔壁电阻和并联路径。单层模式按各段端点所在层独立计算。</p><table class="stack"><thead><tr><th>使用<th>文件 / 层<th>铜厚 μm<th>顺序</thead><tbody>'+order.map(row).join('')+'</tbody></table><label>层间距 mm，按勾选顺序以逗号分隔<input id="spacing" placeholder="留空则按板厚均分" value="'+E((cfg.spacing||[]).join(', '))+'"></label><details><summary>网格敏感性与网络筛选</summary><div class="two">'+field('ox','X 偏移，±0.5 格',cfg.ox)+field('oy','Y 偏移，±0.5 格',cfg.oy)+'</div><label class="row"><input type="checkbox" id="isolate" '+(cfg.isolate?'checked':'')+'>只保留同网 X2 图元及无标注图元</label><p>建议对比关闭时的结果。先确认光绘与钻孔原点一致。若过孔、间距或最细线不足三格，应减小步长复算。</p></details><p id="stackError" style="color:#a43"></p><button class="primary wide" id="applyStack">应用设置</button>');
 for(let tr of $$('[data-film]')){
  tr.querySelector('[data-up]').onclick=()=>{if(tr.previousElementSibling)tr.parentNode.insertBefore(tr,tr.previousElementSibling)};
  tr.querySelector('[data-down]').onclick=()=>tr.nextElementSibling?.after(tr)
 }
 on('applyStack',()=>{
 const trs=$$('[data-film]').filter(tr=>tr.querySelector('input').checked),nums=['thick','plating','depth','temp','pitch','radius','ox','oy'];
 const fail=s=>txt('stackError',s);
 if(!trs.length)return fail('至少选择一个铜层。');
 if(nums.some(k=>val(k)===''||!Number.isFinite(+val(k)))||['thick','plating','depth','pitch','radius'].some(k=>+val(k)<=0))return fail('请检查数字输入。');
 let spacing=val('spacing').trim()?val('spacing').trim().split(/[,，\s]+/).map(Number):[];
 if(spacing.length&&(spacing.length!==trs.length-1||!spacing.every(x=>x>0)))return fail('层间距的数量应等于勾选层数减一，且均为正值。');
 layers=trs.map(tr=>tr.dataset.film);cfg.spacing=spacing;cfg.copper=Object.fromEntries(trs.map(t=>[t.dataset.film,t.querySelector('input[type=number]').value]).filter(p=>p[1]).map(([n,v])=>[n,+v]));
 for(let n of nums)if(n!=='radius')cfg[n]=+val(n);
 cfg.radius=+val('radius');for(let k of abc)if(cfg[k])cfg[k].radius=cfg.radius;for(let branch of cfg.branches)for(let p of [branch.plus,branch.minus])if(p)p.radius=cfg.radius;cfg.multi=id('multi').checked;cfg.isolate=id('isolate').checked;
 if(!layers.includes(currentLayer))set('layer',layers[0]);txt('stats',board.items.length+' 个器件　'+(id('net').options.length-1)+' 个网络　'+layers.length+' 个铜层');
 close();invalidate()
 })
}
function parts(){
 let q=val('query').trim().toLowerCase(),k=val('kind'),net=val('net');
 const list=board.items.filter(p=>(!k||p.kind===k)&&(!net||p.pins.some(t=>t.net===net))&&(!q||[p.id,p.value,p.mpn,p.device,p.package,p.sheet,p.schematicValue,...p.pins.map(t=>t.net+' '+t.name)].join(' ').toLowerCase().includes(q)));
 if(!list.includes(selected))selected=list[0];
 html('list',list.slice(0,5000).map((p,i)=>'<tr data-part="'+i+'" class="'+(p===selected?'active':'')+'"><td><b>'+E(p.id)+'</b>'+(p.dnp?' <small>DNP</small>':'')+'<td>'+E(p.kind)+'<td>'+E(model(p)||'未标注')+'<td>'+E(p.package||'—')+'<td>'+p.pins.length+'<td>'+E(p.layer||'—')+'</tr>').join(''));
 txt('count','匹配 '+list.length+' / '+board.items.length+' 个位号　·　'+(list.length>5000?'表格显示前 5000 项，请搜索':'类别按位号推断，型号请以原始属性为准'));
 $$('[data-part]').forEach(e=>e.onclick=()=>{selected=list[+e.dataset.part];$$('[data-part].active').forEach(d=>d.classList.remove('active'));e.classList.add('active');detail()});detail()
}
for(let k of ['query','kind','net'])id(k).oninput=parts;
function detail(){
 let p=selected;if(!p)return html('detail',notice('未找到器件。可追加 BOM、网表或 PCB 文件。'));
 html('detail','<h2>'+E(p.id)+'　<span class="badge">'+E(p.kind)+'</span></h2><p>'+E(p.source)+'</p><table>'+line('料号',p.mpn)+line('标称值',p.value)+(p.sheet?line('DSN 原理页',p.sheet)+line('DSN 标称值',p.schematicValue):'')+line('库器件',p.device)+line('封装',p.package)+line('坐标 mm',p.x==null?'':fmt(p.x,4)+', '+fmt(p.y,4))+'</table><div class="row">'+(p.x!=null?btn('locate','板上定位','primary'):'')+btn('datasheet','核对手册')+'</div>'+(!layers.length?notice('当前可查器件。计算压降需补充同版铜层及钻孔。','warn'):'')+'<hr><h3>引脚与网络 · '+p.pins.length+'</h3><p>点击有坐标的引脚设置端点。</p><table><tr><th>脚号<th>名称<th>网络</tr>'+p.pins.map((t,j)=>'<tr data-focus="'+j+'"><td>'+E(t.no)+'<td>'+E(t.name||'—')+'<td>'+E(t.net||'未标注')+'</tr>').join('')+'</table>');id('detail').scrollTop=0;
 $$('[data-focus]').forEach(e=>e.onclick=()=>{let t=p.pins[e.dataset.focus];if(t.x!=null&&layers.includes(t.layer))assign({...t,label:p.id+'.'+t.no});else if(!floating(t.net)){set('net',t.net);set('query','');set('kind','');parts()}else toast('未读到焊盘坐标或网络。')})
}
function locate(){
 let p=selected;focus=p;view='board';inspection=val('net');if(p.layer)set('layer',p.layer);mx=p.x;my=p.y;zoom=2.4;nav('copper')
}
function limitsBrief(){html('savedLimits',range.confirmed?notice(range.target+'　'+range.min+' – '+range.max+' V　'+range.source,'good'):'')}
function limits(fromAI=false){
 let v=fromAI?evidence:tab==='manuals'&&doc&&lastPage&&!range.source?.includes(doc.sha)?{}:range,t=cfg.b?.label||'',src=fromAI?doc.file+' · PDF 第 '+evidence.page+' 页 · SHA256 '+doc.sha:range.source||'人工输入';
 if(!fromAI&&tab==='manuals'&&doc&&lastPage)src=doc.file+' · PDF 第 '+lastPage.page+' 页 · SHA256 '+doc.sha;
 dialog('确认连续工作电压','<p>当前负载端 '+E(t||'尚未选择')+'。仅检查该端相对回流端的稳态电压。切换目标引脚需重新核对。</p><label>位号、型号与引脚<input id="rangeTarget" value="'+E(fromAI?v.part+' '+v.pin:tab==='manuals'&&val('component')?val('component')+' '+val('pin'):range.target||t)+'"></label><div class="two">'+field('vmin','工作下限 V',v.min)+field('vmax','工作上限 V',v.max)+'</div><label>来源与物理页码<input id="source" value="'+E(src)+'"></label><label>适用条件<input id="conditions" value="'+E(v.condition)+'"></label><label>手册原文<textarea id="quote" rows="3" class="wide">'+E(v.quote)+'</textarea></label><label class="row"><input type="checkbox" id="verified">我已核对型号、引脚、原文和条件，确认是连续工作范围。</label><p id="rangeError" style="color:#a43"></p><div class="row"><button class="primary" id="applyRange">确认并使用</button><button id="clearRange">清除范围</button></div>');
 const done=()=>{close();if(wave)waveDisplay(wave);limitsBrief();connectors();metrics();if(tab==='report')report()};
 on('clearRange',()=>{range={};done()});
 on('applyRange',()=>{
 if(!val('vmin')||!val('vmax')||+val('vmin')>=+val('vmax')||!val('rangeTarget').trim()||!val('source').trim()||!id('verified').checked)return txt('rangeError','请核对目标、来源和上下限，并勾选确认。');
 range={target:val('rangeTarget'),min:+val('vmin'),max:+val('vmax'),source:val('source'),condition:val('conditions'),quote:val('quote'),confirmed:true};done()
 })
}
function manual(){
 html('documents',docs.map(d=>opt(d.id,d.file)).join('')||opt('','尚未添加手册'));set('documents',doc?.id||'');
 lastPage=null;evidence=null;html('evidence','');txt('match',doc?(doc.matches.length?'候选位号　'+doc.matches.join(' / '):'未自动匹配，请手动指定型号'):'PDF 仅在本机解析');
 txt('pages','/ '+(doc?.pages||'—'));set('picks','');set('keyword','');limitsBrief();
 if(doc?.matches.length){let p=board.items.find(p=>p.id===doc.matches[0]);if(p)set('component',target(p))}
 if(doc){hits(doc.hits);page(doc.hits[0]?.page||1)}
 else{html('hits','');html('viewer','<div class="empty">'+icon('book',44)+'<h2>在本地查阅芯片手册</h2><p>添加 PDF 后可搜索工作条件、供电引脚和极限值。<br>选中关键页，再决定是否用 AI 提取。</p><button data-native="manual">选择 PDF</button></div>')}
}
function hits(h){html('hits',h.map(t=>'<button data-page="'+t.page+'" class="hit">P. '+t.page+'　'+E(t.type)+'<small>'+E(t.line)+'</small></button>').join('')||notice('未找到匹配文字。请按物理页码查看原图。'))}
function page(n){if(!doc||!Number.isInteger(n)||n<1||n>doc.pages)return;set('number',n);send('page',{id:doc.id,page:n})}
function displayPage(d){
 if(d.id!==doc?.id)return;lastPage=d;set('number',d.page);html('viewer','<img alt="PDF 页图" src="data:image/png;base64,'+d.image+'">');id('viewer').scrollTop=0;$$('[data-page]').forEach(e=>e.classList.toggle('on',+e.dataset.page===d.page))
}
id('documents').onchange=()=>{doc=docs.find(d=>d.id===val('documents'));manual()};
id('number').onchange=()=>page(+val('number'));
id('search').onsubmit=e=>{e.preventDefault();if(doc)send('search',{id:doc.id,q:val('keyword')})};
id('provider').onchange=()=>{show('endpoint',val('provider')==='chat');set('key','')};
id('url').oninput=()=>set('key','');
const picks=()=>uniq(val('picks').trim().split(/[，,\s]+/).filter(Boolean).map(Number));
function ask(){
 if(!doc)return toast('请先添加 PDF。');
 let pages=picks();if(!pages.length||pages.length>6||pages.some(x=>!Number.isInteger(x)||x<1||x>doc.pages))return toast('请填写 1 至 6 个有效物理页码。');
 if(['component','pin','model','key'].some(k=>!val(k).trim()))return toast('请补全目标器件、供电脚、模型和 Key。');
 let ask={doc:doc.id,pages,images:id('images').checked};
 for(let k of ['component','pin','model','key','provider','url'])ask[k]=val(k).trim();
 set('key','');html('evidence','');evidence=null;send('ask',{ask})
}
function evidenceView(d){
 if(d.id!==doc?.id)return;let v=evidence=d.evidence;
 html('evidence','<hr><h3>待人工核对</h3>'+notice((v.category==='operating'?'工作条件':v.category==='absolute'?'绝对最大额定':'类别不明')+' · '+(v.verifiedText?'找到原文':'原文未匹配')+' · '+(v.min!=null?v.min+' – '+v.max+' V':'未带入数值'),v.min!=null?'info':'warn')+'<p>'+E([v.part,v.model,v.pin,v.condition,v.quote,v.note].join('　'))+'</p>'+(v.page?'<button data-page="'+v.page+'">查看第 '+v.page+' 页</button>':'')+(v.min!=null?btn('evidence','核对并使用','link'):''));
 id('evidence').scrollIntoView({block:'end'})
}
function sweep(r){
 let body=[0,.25,.5,.75,1,1.25,1.5,2].map(k=>{
  let i=k*r.amps,d=k*r.drop,u=cfg.voltage-d,m=!range.confirmed?'未设置':u>=range.min&&u<=range.max?'范围内':'范围外';
  return '<tr class="'+(k===1?'active':'')+'"><td>'+k*100+'%<td>'+fmt(i,6)+(u>0?'<td>'+fmt(u,5)+'<td>'+fmt(d*1e3,3)+'<td>'+fmt(r.totalW*k*k*1e3,3)+'<td>'+m:'<td colspan="4">无法维持正电压')+'</tr>'
 }).join('');
 return '<details open><summary>负载电流扫描</summary><p>固定输入电压、温度与路径电阻，以当前工作点为 100% 强制扫流。多路等比例调整，显示主负载电压，总损耗合计。未计入限流与自发热。</p><table><tr><th>比例<th>电流 A<th>负载端 V<th>压降 mV<th>损耗 mW<th>工作电压</tr>'+body+'</table></details>'
}
function report(){
 const r=answer;if(!r)return html('report','<div class="panel empty">'+icon('chart',44)+'<h2>当前工况尚未计算</h2><p>选好端点后运行直流分析，即可查看压降构成、过孔电流和工作电压余量。</p><button data-nav="copper" class="primary">前往电源分析</button></div>');
 let sections=[['供电',r.supply,'#008370'],['回流',r.ground,'#4287c4'],['附加串阻',{mv:r.amps*cfg.extra,mw:1000*r.extraW,resistance:cfg.extra*.001},'#e8a348']].filter(a=>a[1]);
 const stage=(n,p)=>'<h3>'+n+'　'+fmt(p.resistance*1000,4)+' mΩ</h3><p>'+p.active.toLocaleString()+' 个有效节点　'+p.iterations+' 次迭代　电流守恒误差 '+p.discrepancy.toExponential(2)+'　峰值电流密度 '+fmt(p.peakJ,2)+' A/mm²　孔壁损耗 '+fmt(p.viaMw,4)+' mW</p>'+p.notes.map(n=>notice(n)).join('')+(p.barrels.length?'<details><summary>载流孔 '+p.connectedVias+' 个，按电流绝对值列出前 50 段</summary><table><tr><th>X / Y (mm)<th>孔径 mm<th>层对<th>电流 mA<th>损耗 mW</tr>'+p.barrels.map(b=>'<tr><td>'+fmt(b.x,3)+' / '+fmt(b.y,3)+'<td>'+b.diameter+'<td>'+E(b.from+' → '+b.to)+'<td>'+fmt(b.ma,4)+'<td>'+fmt(b.mw,5)+'</tr>').join('')+'</table></details>':'');
 let assess=range.confirmed?notice(range.target+'　'+range.min+' – '+range.max+' V　'+(within()?'电压在设定窗口内':'电压超出设定窗口')+'。距下限 '+fmt(1000*(r.delivered-range.min))+' mV，距上限 '+fmt(1000*(range.max-r.delivered))+' mV。',within()?'good':'warn')+'<p>'+E([range.source,range.condition,range.quote].join('　'))+'</p>':notice('未确认工作电压范围，暂不判断。');
 html('report','<article class="paper panel"><div class="row"><h2>直流分析报告</h2><span class="badge">'+E(r.status)+'</span><div class="spacer"></div><button data-export="grid">导出网格 CSV</button><button class="primary" data-export="report">导出离线报告</button></div><p>'+E(board.title+'　'+cfg.a.label+' → '+cfg.b.label+(r.ground?'　/　'+cfg.c.label+' → '+cfg.d.label:''))+'</p><hr><div class="row"><b class="big">'+fmtV(r.delivered)+' V</b> '+(r.readings?.length?'主负载电压':'负载端电压')+'　'+fmt(r.amps,5)+' A　'+fmt(r.drop*1000,3)+' mV 压降　'+fmt(r.totalW*1000,3)+' mW 损耗</div><p>电源 '+cfg.voltage+' V　负载功率 '+fmt(r.loadW,5)+' W　总串阻 '+fmt(r.totalR*1000,4)+' mΩ　铜温 '+cfg.temp+' ℃　步长 '+cfg.pitch+' mm</p><div class="band">'+sections.map(([n,p,color])=>'<i style="width:'+100*p.resistance/r.totalR+'%;background:'+color+'"></i>').join('')+'</div><table><tr><th>路径<th>电阻 mΩ<th>加权压降 mV<th>损耗 mW<th>占比</tr>'+sections.map(([n,p,c])=>'<tr><td style="color:'+c+'">● '+n+'<td>'+fmt(p.resistance*1000,4)+'<td>'+fmt(p.mv,4)+'<td>'+fmt(p.mw,4)+'<td>'+fmt(100*p.resistance/r.totalR,1)+'%</tr>').join('')+'</table><div class="row"><h3>芯片供电条件</h3><div class="spacer"></div>'+btn('limits','编辑工作范围','link')+'</div>'+assess+deviceTable(r)+branchTable(r)+'<p>只核对当前负载端的稳态供电。启动时序、温升、纹波、芯片内部功能和其他引脚条件仍需单独验证。</p>'+sweep(r)+'<hr><div class="row"><b>计算复核</b> '+E(comparison)+'<div class="spacer"></div>'+btn('refine','细化复算')+'</div>'+stage('供电',r.supply)+(r.ground?stage('回流',r.ground):'')+'<hr><h3>导入与模型说明</h3>'+board.notes.map(s=>'<p>'+E(s)+'</p>').join('')+'<p>铜电阻率 1.724 × 10⁻⁸ Ω·m @ 20 ℃，温度系数 0.00393 / ℃。孔壁圆筒近似，所有接触区按等势处理。网格变化可能引起连通差异。请以原始叠层、手册和实测作最终确认。</p></article>')
}
function notes(){
 dialog('导入信息','<h3>'+E(board.title)+'</h3><p>'+E([board.type,board.info,board.holes.length+' 个钻孔',board.holes.filter(h=>h.plated).length+' 个金属化孔'].join('　'))+'</p>'+board.notes.map(t=>notice(t,'warn')).join('')+'<details open><summary>文件来源 · '+board.sources.length+'</summary><p>'+board.sources.map(E).join('<br>')+'</p></details>')
}
function help(){
 dialog('使用帮助 · BoardScope 0.9.2','<h3>1　打开一块板</h3><p>打开工程可按 Ctrl 多选同一版本的 PCB、网表、BOM、Gerber 和钻孔，或打开 ZIP。追加资料会重新读取工程并重置工况、手册和结果，建议先保存快照。</p><p>KiCad 支持 .kicad_pro / .kicad_pcb。AD 支持 .PrjPcb / .SchDoc / .PcbDoc。OrCAD 可读常见 DSN 位号与属性，引脚网络需 PST 或 BRD，Allegro .brd 需要 Extracta。有完整出图配置时可用本机 Artwork 生成铜层，缺少完整铜层时显示布局预览。检查坐标、层序及铺铜版本。</p>'+notice('本机工具　KiCad CLI '+(tools.kicad?'已找到':'未找到')+'　·　Extracta '+(tools.cadence?'已找到':'未找到'))+'<h3>查看网名</h3><p>悬停看网名，单击高亮，F3 切换同网图层，Esc 清除。Ctrl+F 查找网名和引脚。设置端点可从右侧选择，或双击板图。</p><h3>2　确认电源回路</h3><p>A → B 为同一电源网络，C → D 为同一回流网络。选择焊盘或在板上点击，Shift 可关闭吸附。路径跨越电阻、磁珠或稳压器时请按连续铜路分段计算。附加串阻可计入已知接触电阻。</p><h3>3　核对叠层并复算</h3><p>输入真实的铜厚、孔铜、温度与负载。默认 5 V / 2 A 仅为占位。先用粗网格试算，再细化比较。恒功率采用较高电压稳态解。损耗图为铜面功率密度，温升需热模型。</p><h3>4　检查工作范围</h3><p>在芯片手册页选择 PDF，查看原文，核对推荐工作条件。AI 功能仅按确认发送选页。保存快照包含板图和已确认摘录，不含 PDF、Key 或求解缓存。重开后请重新求解。报告和快照可包含敏感工程数据，请妥善保管。</p>')
}
const actions={help,notes,close,stack,auto,locate,save:()=>save('session'),fit,plus:()=>changeZoom(1.32),minus:()=>changeZoom(1/1.32),refine:()=>solve(true),limits:()=>limits(),evidence:()=>limits(true),ask,
 more:()=>dialog('更多打开方式','<div class="menu"><button data-native="folder">打开单板工程目录</button><button data-native="session">打开本地快照</button><button data-native="demo">重新载入演示板</button></div><p>打开新工程将替换当前工作区。若需要保留选点和参数，请先保存快照。</p>'),
 datasheet:()=>{set('component',target(selected));set('pin','');nav('manuals')},
 prev:()=>page(+val('number')-1),next:()=>page(+val('number')+1),
 text:()=>{if(lastPage){if($('#viewer img'))html('viewer','<pre>'+E(lastPage.text||'此页无文本层。')+'</pre>');else displayPage(lastPage)}},
 enlarge:()=>{let img=$('#viewer img');if(img)img.style.width=img.style.width==='170%'?'100%':'170%'},
 selectPage:()=>{if(lastPage){let a=uniq([...picks(),lastPage.page]);if(a.length<=6)set('picks',a.join(', '));else toast('最多选择 6 页。')}}
};
document.addEventListener('click',e=>{
 let b=e.target.closest('button');if(!b||b.disabled)return;let d=b.dataset;
 if(d.nav)nav(d.nav);if(d.action)actions[d.action]?.();
 if(d.native){close();if(d.native==='append'&&(answer||docs.length||cfg.a)){dialog('重新读取工程','<p>追加资料将重读原文件并重置已有选点、结果和手册。要保留当前工况，可先关闭此框保存快照。</p><button class=\x22primary\x22 id=\x22goAppend\x22>选择追加资料</button>');on('goAppend',()=>{close();send('append')})}else send(d.native)}
 if(d.connector)choose(d.connector);if(d.export)save(d.export);
 if(d.map){view=d.map;inspection='';let st=answer?.[val('stage')];if(view!=='board'&&st&&!st.maps.some(m=>m.name===val('layer')))set('layer',st.maps[0]?.name);draw()}
 if(d.layer){set('layer',d.layer);draw()}
 if(d.page)page(+d.page)
});
bridge.addEventListener('message',e=>{
 let {type,data:d}=e.data;
 switch(type){
 case 'reading':txt('reading',d.valid&&answer&&view!=='board'?fmt(d.mv,4)+' mV　'+fmt(d.density,3)+' A/mm²　'+fmt(d.watts,4)+' mW/mm²':'');break;
 case 'wave':waveDisplay(d);break;
 case 'tools':tools=d;break;
 case 'board':cache.clear();loadBoard(d);break;
 case 'result':cache.clear();solved(d);break;
 case 'busy':show('busy',true);$('#busy span').textContent=d.msg;$('#busy button').hidden=!/求解|复算|AI/.test(d.msg);break;
 case 'idle':show('busy',false);break;
 case 'error':show('busy',false);dialog('未完成当前操作',notice(d.message,'warn')+'<p>原始工程文件保持不变。</p>'+btn('close','知道了','primary'));break;
 case 'wait':toast(d.message);break;
 case 'saved':toast('已保存 '+d.file);break;
 case 'manuals':docs.push(...d);doc=d.at(-1);nav('manuals');manual();break;
 case 'page':displayPage(d);break;
 case 'hits':if(d.id===doc?.id)hits(d.hits);break;
 case 'evidence':evidenceView(d);break;
 }
});
/*WAVE*/
function editDevice(){
 if(cfg.branches?.length)return toast('请先在多负载中移除附加负载。');
 if(!cfg.b)return toast('请先设置负载端 B。');
 const part=pinList.find(p=>p.label===cfg.b.label)?.part,chip=board.items.find(p=>p.id===part);
 let d=cfg.device||{kind:'switch',output:3.3,bias:0,headroom:.3,on:50,efficiency:90,ambient:25,tolerance:5,hot:85,source:board.demo?'教学假设':''};
 let F=(n,t)=>field('dev_'+n,t,d[n]??'');
 dialog('芯片负载与工作条件','<p>'+E('负载端 '+cfg.b.label+'  '+(chip?.mpn||chip?.value||''))+'。下列默认值仅供试算，请按手册和实际条件修改。</p><div class="two"><label>模型<select id="dev_kind"><option value="switch">负载开关</option><option value="ldo">LDO 线性稳压器</option><option value="converter">DC/DC 恒效率</option></select></label>'+field('dev_current','输出负载电流 A',cfg.mode==='device'?cfg.load:cfg.amps)+'</div><div class="three">'+F('on','导通电阻 mΩ')+F('output','目标输出 V')+F('headroom','最小压差 V')+F('bias','静态或接地电流 mA')+F('efficiency','整级效率 %')+F('imax','输出上限 A · 可选')+F('ambient','环境温度 ℃')+F('theta','θJA ℃/W · 可选')+F('tj','结温上限 ℃ · 可选')+'</div><div class="two">'+F('tolerance','输入电压容差 ±%')+F('hot','对比铜温 ℃')+'</div><label>参数来源<input id="dev_source" maxlength="600" placeholder="型号、手册页码、测试条件或手动假设" value="'+E(d.source)+'"></label><p id="dev_note"></p><div id="dev_error"></div><div class="row"><button class="primary" id="dev_apply">应用芯片模型</button><button id="dev_reset">返回恒流模型</button></div>');
 set('dev_kind',d.kind);
 function refresh(){
  let c=val('dev_kind')==='converter',s=val('dev_kind')==='switch';
  for(let [k,enable] of Object.entries({on:s,output:!s,headroom:!c&&!s,efficiency:c,bias:!c,ambient:!c,theta:!c,tj:!c}))id('dev_'+k).disabled=!enable;
  txt('dev_note',c?'按整级效率反算输入电流，未模拟开关波形或芯片内部。':'热阻估算受实际散热条件影响。报告中对比电源偏差与铜温变化。')
 }
 id('dev_kind').onchange=refresh;refresh();
 on('dev_reset',()=>{clearDevice();close();invalidate()});
 on('dev_apply',()=>{
  let model={kind:val('dev_kind'),source:val('dev_source').trim()};
  if(!model.source||+val('dev_current')<=0)return html('dev_error',notice('请填写参数来源和输出电流。','warn'));
  for(let k of ['on','output','headroom','bias','efficiency','imax','ambient','theta','tj','tolerance','hot']){
   let t=id('dev_'+k);if(t.disabled)continue;
   if(!t.value&&['imax','theta','tj'].includes(k))continue;
   if(!t.value||!Number.isFinite(+t.value))return html('dev_error',notice('请完整填写已启用的数值。','warn'));
   model[k]=+t.value
  }
  cfg.mode='device';cfg.device=model;cfg.load=+val('dev_current');set('mode','device');loadField();close();invalidate()
 })
}
function clearDevice(){
 delete cfg.device;
 if(cfg.mode==='device'){cfg.mode='current';set('mode','current');loadField()}
}
function deviceTable(r){
 if(!r.device)return '';
 let d=r.device,f=(v,k=5,scale=1)=>v==null?'—':fmt(v*scale,k);
 return '<h3>芯片负载与供电余量</h3><p>'+E(d.parameters)+'<br>'+E('来源　'+cfg.device.source)+'</p><div class="scroll"><table><tr><th>电源 V<th>铜温 ℃<th>取电 A<th>芯片输入 V<th>输出 V<th>路径 mW<th>器件或整级 mW<th>结温 ℃<th>压差裕量 mV<th>核对结果</tr>'+[d.work,...d.corners].map(p=>{
  let concern=range.confirmed&&p.vin!=null&&(p.vin<range.min||p.vin>range.max);
  let comment=[p.issue,concern?'输入电压超出窗口':!range.confirmed?'输入范围待核对':''].filter(Boolean).join('，');
  return '<tr><td>'+f(p.sourceV,4)+'<td>'+f(p.temp,2)+'<td>'+f(p.amps,5)+'<td>'+f(p.vin)+'<td>'+f(p.vout)+'<td>'+f(p.pathW,3,1000)+'<td>'+f(p.loss,3,1000)+'<td>'+f(p.junction,2)+'<td>'+f(p.margin,3,1000)+'<td class="'+(concern||p.issue?'warn':'')+'">'+E(comment||'所设条件未超限')+'</tr>'
 }).join('')+'</table></div><p>'+E(d.note)+' 强制扫流只比较芯片输入路径。</p>'
}
actions.device=editDevice;

send('ready');

