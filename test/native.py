import numpy as np,ctypes as c, time,os
from pathlib import Path
dll=c.CDLL(str(Path('bin/copper.dll').resolve()))
p=c.c_void_p;i=c.c_int
dll.scope_solve.argtypes=[i,i,i,p,p,i,i,p,i,p,p,c.c_double,p,p,p,p,p]
def run(mask,thick=35,amps=5,rings=0,touches=[],barrels=[],g=[]):
 l,h,w=mask.shape
 gs=np.ones(l)*thick*1e-6/1.724e-8
 vals=np.zeros_like(mask,dtype=np.float32)
 loss=vals.copy(); stats=np.zeros(12);curr=np.zeros(len(g))
 t=np.array(touches,dtype=np.int32);b=np.array(barrels,dtype=np.int32);gg=np.array(g,dtype=np.float64)
 st=time.time()
 code=dll.scope_solve(w,h,l,mask.ctypes.data,gs.ctypes.data,rings,len(t),t.ctypes.data,len(g),b.ctypes.data,gg.ctypes.data,amps,vals.ctypes.data,loss.ctypes.data,stats.ctypes.data,curr.ctypes.data,None)
 print(mask.shape,'code',code,'time',round(time.time()-st,4),'result',stats[:8].tolist(),curr.tolist()[:4],flush=True)
 if code==0:
  assert abs(loss.sum()+stats[3]-stats[2])<stats[2]*.00001
 return code,stats,curr,vals
for h,w in [(1,2),(1,2001),(2,201),(51,200),(100,400),(500,1000)]:
 mask=np.ones((1,h,w),np.uint8);mask[:,:,0]=2;mask[:,:,-1]=3
 code,stats,cur,v=run(mask);assert code==0 and abs(stats[0]/(1.724e-8/35e-6*(w-1)/h)-1)<1e-8
 assert np.max(abs(v[0]-np.linspace(stats[1],0,w)))<stats[1]*1e-6
mask=np.zeros((2,1,101),np.uint8);mask[:]=1;mask[0,0,0]=2;mask[1,0,0]=3
code,stats,cur,v=run(mask,rings=2,touches=[(100,0),(201,1)],barrels=[(0,1)],g=[1000])
assert code==0 and abs(stats[0]/(.001+200*1.724e-8/35e-6)-1)<1e-8 and abs(cur[0]-5)<1e-6
assert run(mask)[0]==3
mask[1,0,0]=1;assert run(mask)[0]==1
mask[1,0,0]=3;assert run(mask,rings=1,touches=[(0,0),(101,0)])[0]==2
print('Verified native solver.')
