// 无 npm 安装或联网依赖。与浏览器使用同一套计算。
const {readFileSync}=require('node:fs');
const {join}=require('node:path');
const assert=require('node:assert/strict');
const THREE=require('./vendor/three.min.js');
const {V,compute}=new Function('THREE',readFileSync(join(__dirname,'math.js'),'utf8')+'\nreturn {V,compute}')(THREE);
const near=(x,y)=>assert(Math.abs(x-y)<1e-10,x+' != '+y);
const state={a:V(1,1),b:V(1,2),eye:V(1),power:8,rot:90,scale:2,p:.2,q:.3};
const calc=(name,args)=>compute(name,{...state,...args});
const v=calc('vector');near(v.local.x,1);near(v.local.y,-1);
assert.equal(calc('normalize',{a:V()}).n,null);
near(calc('normalize').radius,1);
near(calc('dot').d,3);near(calc('dot',{b:V(2,4)}).cos,calc('dot').cos);
near(calc('dot',{b:V(-1,-1)}).projection,-Math.SQRT2);
assert.equal(calc('dot',{b:V()}).degrees,null);
const c=calc('cross');near(c.r.z,1);near(c.height*state.a.length(),c.m);
near(calc('cross',{a:state.b,b:state.a}).r.z,-1);
assert.equal(calc('cross',{b:V(-1,-1)}).t,null);
const t=calc('tbn');near(t.uv.dot(t.t),0);near(t.uv.dot(t.n),0);
near(t.bit.dot(calc('tbn',{reverse:true}).bit),-1);
assert.equal(calc('tbn',{a:V(0,1)}).t,null);
near(calc('matrix').result.distanceTo(V(-1,2)),0);
near(calc('matrix',{reverse:true}).result.distanceTo(V(-2,1)),0);
near(calc('interpolate').sum,1);
assert.equal(calc('lighting',{eye:V(-1,-2)}).h,null);
near(calc('lighting').ref.length(),1);
// 用 Unity 的独立采集数据验证符号、方向和颜色编码。
for(const axis of ['T','B','N']){
  const report=readFileSync(join(__dirname,'../shots/tool-checks/axis-'+axis+'.txt'),'utf8');
  const rows=Object.fromEntries(report.split(/\r?\n/).map(row=>row.split('\t')));
  const read=name=>V(...rows[name].replace(/[()]/g,'').split(',').map(Number));
  const o=calc('tbn',{a:read('normalWS')});
  const actual={N:o.n,T:o.t,B:o.bt,crossRaw:o.raw};
  actual.color=actual[axis].clone().addScalar(1).multiplyScalar(.5);
  for(const [name,value] of Object.entries(actual))assert(value.distanceTo(read(name))<.005,name);
}
console.log('8 组数学实验及 3 份 GPU 快照对照 · 通过');
