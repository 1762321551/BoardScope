const fs=require('fs'),assert=require('assert'),vm=require('vm');
const context={uniq:a=>[...new Set(a)],actions:{}};
vm.createContext(context);vm.runInContext(fs.readFileSync('app/wwwroot/network.js','utf8'),context);
const {ohms,networkSolve}=context;
for(const [s,v] of [['1k',1000],['4K7',4700],['4R7',4.7],['10 mΩ',.01],['2M2',2.2e6],['4.7k 1%',4700],['NC',null],['DNP',null],['0R',0],['0.033',.033],['ABC',null],['10R DNP',null],['1MΩ',1e6]])assert.equal(ohms(s),v,s);
const R=(a,b,r)=>({a,b,r,id:'test'});
let res=networkSolve([R('p','a',1),R('a','b',0),R('b','c',2),R('b','c',2),R('x','y',1)],'p','g',5,[{n:'b',i:.1},{n:'c',i:.2}]);
assert(Math.abs(res.current-.3)<1e-12);assert(Math.abs(new Map(res.values).get('c')-4.5)<1e-12);assert.equal(res.excluded,1);
assert.throws(()=>networkSolve([R('p','g',0)],'p','g',5,[]));
assert.throws(()=>networkSolve([R('p','a',10)],'p','g',5,[{n:'a',i:1}]));
console.log('PASS')
