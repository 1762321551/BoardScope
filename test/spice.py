import subprocess,json,sys
from pathlib import Path
def wave(obj,ok=True):
 app=Path('app/bin/Release/net9.0-windows/BoardScope.exe').resolve()
 p=subprocess.run([app,"--transient-worker"],input=json.dumps(obj).encode(),capture_output=True,timeout=15,creationflags=subprocess.CREATE_NO_WINDOW)
 print("exit",p.returncode,"stdout",p.stdout[:125],"err",p.stderr[:480])
 w=json.loads(p.stdout.decode('utf8').strip().splitlines()[-1])
 assert ok==(not w['error']),w['error']
 if ok:
  print(len(w["us"]),w["v"][-1],w["amps"][-1],w['outV'][-1:])
  return w
w=wave({})
assert abs(w['v'][-1]-4.962)<.000001 and abs(w['amps'][-1]-2)<1e-6
w=wave(dict(sub='.SUBCKT device input gnd out\nR1 input out 0.05\nR2 out gnd 1e12\n.ENDS device',ports='vin 0 out'))
assert abs(w['outV'][-1]-4.862)<1e-6
wave(dict(sub='.SUBCKT bad vin gnd\n.include example.lib\n.ENDS',ports='vin 0'),False)
print('SPICE OK')
