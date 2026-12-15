// Three.js 变换与正交投影。用 Canvas 绘制标注，远程桌面无 WebGL 时仍可操作。
function draw(o){
 const W=cv.clientWidth,H=cv.clientHeight,dpr=Math.min(2,devicePixelRatio);
 if(!W||!H)return;
 if(cv.width!==Math.round(W*dpr)||cv.height!==Math.round(H*dpr)){
   cv.width=Math.round(W*dpr);cv.height=Math.round(H*dpr)
 }
 ctx.setTransform(dpr,0,0,dpr,0,0);ctx.clearRect(0,0,W,H);
 const A=s.a,B=s.b,O=V(), ext=[A,B];
 if(mode==='cross')ext.push(A.clone().add(B),s.norm?o.t:o.r);
 if(mode==='matrix')ext.push(o.i,o.j,o.result,o.i.clone().add(o.j),o.xpart);
 if(mode==='interpolate')ext.push(...o.tri);
 const radius=drag?.radius??Math.max(1.65,...ext.filter(Boolean).map(a=>a.length()*1.15));
 const k=Math.min(W,H)*.41*s.zoom/radius;
 cam=new THREE.OrthographicCamera(-W/2/k,W/2/k,H/2/k,-H/2/k,.01,1000);
 cam.position.setFromSphericalCoords(300,Math.PI/2-s.pitch,s.yaw);cam.lookAt(O);cam.updateMatrixWorld();
 const xy=p=>{const q=p.clone().project(cam);return [(q.x+1)*W/2,(1-q.y)*H/2]};
 function line(p,q,c,width=1,dash=[]){
   ctx.beginPath();ctx.setLineDash(dash);ctx.strokeStyle=c;ctx.lineWidth=width;
   ctx.moveTo(...xy(p));ctx.lineTo(...xy(q));ctx.stroke();ctx.setLineDash([])
 }
 function poly(ps,c,edge){
   ctx.fillStyle=c;ctx.beginPath();ps.forEach((p,i)=>i?ctx.lineTo(...xy(p)):ctx.moveTo(...xy(p)));
   ctx.closePath();ctx.fill();if(edge){ctx.lineWidth=1;ctx.strokeStyle=edge;ctx.stroke()}
 }
 function dot(x,y,r,c){ctx.fillStyle=c;ctx.beginPath();ctx.arc(x,y,r,0,7);ctx.fill()}
 grips=[];
 const texts=[];
 function arrow(p,q,c,label,key){
   const [x,y]=xy(p),[u,v]=xy(q),a=Math.atan2(v-y,u-x),len=Math.hypot(x-u,y-v);
   if(len>6){
    line(p,q,c,3);
    ctx.save();ctx.translate(u,v);ctx.rotate(a);ctx.fillStyle=c;ctx.beginPath();
    ctx.moveTo(0,0);ctx.lineTo(-13,5);ctx.lineTo(-13,-5);ctx.fill();ctx.restore()
   }else dot(u,v,3,c);
   if(key){
    dot(u,v,7,c);dot(u,v,3.8,'#0d202e');
    grips.push({x:u,y:v,key,point:q,radius})
   }
   if(label)texts.push({x:u+(label.length>2?30:18)*Math.cos(a),y:v+18*Math.sin(a),c,label})
 }
 function ball(){
   const [x,y]=xy(O),g=ctx.createRadialGradient(x-k*.32,y-k*.45,0,x,y,k);
   g.addColorStop(0,'#7bacc95c');g.addColorStop(1,'#6793bb19');dot(x,y,k,g);
   ctx.strokeStyle='#a7d0e680';ctx.lineWidth=1;ctx.stroke();
   for(let j=-3;j<=3;j++){
    const t=j*Math.PI/7;
    for(let i=0;i<64;i++){
      const p=i=>V(Math.sin(i*Math.PI/32)*Math.cos(t),Math.sin(t),Math.cos(i*Math.PI/32)*Math.cos(t));
      const q=i=>V(Math.cos(i*Math.PI/32)*Math.cos(t),Math.sin(i*Math.PI/32),Math.cos(i*Math.PI/32)*Math.sin(t));
      for(const fn of [p,q])if(fn(i).dot(cam.position)>0)line(fn(i),fn(i+1),'#a7d0e632')
    }
   }
 }
 const unitGrid=radius>4?Math.pow(2,Math.floor(Math.log2(radius/2))):.5;
 for(let t=-12;t<=12;t++){
   const n=t*unitGrid,h=unitGrid*12;
   line(V(n,-h),V(n,h),'#9dc9e012');line(V(-h,n),V(h,n),'#9dc9e012')
 }
 ctx.font='12px Consolas';
 for(const [v,c] of [[X,'X'],[Y,'Y'],[Z,'Z']]){
   const end=mul(v,radius*1.05);
   line(mul(end,-1),end,'#80acc755',1);
   if(c!=='Z'||s.pitch||s.yaw) {ctx.fillStyle=gray;ctx.fillText(c,...xy(end))}
 }
 dot(...xy(O),3,gray);
 if(mode==='tbn'||mode==='normalize')ball();
 if(mode==='vector'){
   const split=mul(o.u,o.local.x);
   line(O,split,blue,5);line(split,A,blue,1,[5,4]);
   arrow(O,o.u,orange,'X′');arrow(O,o.v,orange,'Y′')
 }
 if(mode==='dot'||mode==='cross'){
   if(mode==='cross'){
     poly([O,A,A.clone().add(B),B],'#56ebc324','#5edabd80');
     const t=s.norm?o.t:o.r;if(t)arrow(O,t,blue,s.norm?'T':'A × B')
   }
   if(o.foot){line(B,o.foot,pink,2,[5,4]);line(O,o.foot,blue,6);dot(...xy(o.foot),4,white)}
   if(o.n&&o.l&&o.m>0){
     const axis=unit(o.r),arc=i=>mul(o.n,.38).applyAxisAngle(axis,angle(o.degrees*i/32));
     for(let i=0;i<32;i++)line(arc(i),arc(i+1),white,1.7)
   }
   arrow(O,B,orange,'B','b')
 }
 if(mode==='matrix'){
   const {i,j,result}=o;
   poly([O,X,V(1,1),Y],'#87b6ff0c','#9cbfd880');
   poly([O,i,i.clone().add(j),j],'#84b6ff2b','#84b6ff99');
   line(o.xpart,result,orange,1,[5,4]);line(o.ypart,result,orange,1,[5,4]);
   arrow(O,i,blue,'X′',s.reverse?null:'basisX');arrow(O,j,blue,'Y′',s.reverse?null:'basisY');arrow(O,result,orange,'MA')
 }
 if(mode==='normalize'&&o.n)arrow(O,o.n,orange,'Â');
 if(mode==='tbn'){
   const {n,t,uv,bit}=o;
   if(t){
     const loc=(i,j)=>n.clone().addScaledVector(uv,i).addScaledVector(bit,j);
     poly([loc(-.5,-.5),loc(-.5,.5),loc(.5,.5),loc(.5,-.5)],'#ffbb7035');
     for(let i=-.5;i<.51;i+=.25){
       line(loc(i,-.5),loc(i,.5),'#ffc07791');line(loc(-.5,i),loc(.5,i),'#ffc07791')
     }
     arrow(n,loc(.79,0),orange,'U');arrow(n,loc(0,.79),orange,'V');arrow(n,n.clone().addScaledVector(t,.82),mint,'T')
   }
   arrow(O,n||O,blue,'N','a')
 }else if(mode==='interpolate'){
   const [p,q,r]=o.tri;
   poly(o.tri,'#24344b');ctx.save();ctx.clip();ctx.globalCompositeOperation='lighter';
   o.tri.forEach((v,i)=>{
     const [x,y]=xy(v),[a,b]=xy(o.tri[(i+1)%3]),[u,w]=xy(o.tri[(i+2)%3]);
     const dx=u-a,dy=w-b,t=((x-a)*dx+(y-b)*dy)/(dx*dx+dy*dy);
     const g=ctx.createLinearGradient(a+t*dx,b+t*dy,x,y);
     g.addColorStop(0,'transparent');g.addColorStop(1,[pink,mint,blue][i]);
     ctx.globalAlpha=.77;ctx.fillStyle=g;ctx.fillRect(0,0,W,H)
   });ctx.restore();
   for(const [v,k,c] of [[p,'R',pink],[q,'G',mint],[r,'B',blue]]){
     line(v,o.point,white,1,[5,4]);dot(...xy(v),6,c);texts.push({x:xy(v)[0],y:xy(v)[1]-20,label:k,c})
   }
   arrow(o.point,o.point,white,'P','point')
 }else if(mode==='lighting'){
   for(const [v,k,c,key] of [[o.n,'N',blue,'a'],[o.l,'L',orange,'b'],[o.eye,'V',mint,'eye'],[o.h,'H',pink],[o.ref,'R',white]]){
     if(v)arrow(O,v,c,k,key)
   }
 }else arrow(O,A,mint,'A','a');
 ctx.font='bold 14px Consolas';ctx.textAlign='center';ctx.textBaseline='middle';
 const used=[];
 for(let {x,y,c,label} of texts){
   x=Math.max(27,Math.min(W-27,x));y=Math.max(47,Math.min(H-44,y));
   while(used.some(([u,v])=>Math.abs(u-x)<43&&Math.abs(v-y)<20))y+=22;
   used.push([x,y]);ctx.fillStyle=c;ctx.fillText(label,x,y)
 }
 ctx.textAlign='left';ctx.textBaseline='alphabetic'
}
cv.onpointerdown=e=>{
 const x=e.offsetX,y=e.offsetY,hit=grips.find(g=>Math.hypot(g.x-x,g.y-y)<16);
 setAuto(false);cv.setPointerCapture(e.pointerId);
 const depth=hit?.point.clone().project(cam).z;
 drag={x,y,yaw:s.yaw,pitch:s.pitch,depth,...hit}
};
cv.onpointermove=e=>{
 if(!drag)return;
 if(!drag.key){
   s.yaw=drag.yaw-(e.offsetX-drag.x)*.009;
   s.pitch=Math.max(-1.47,Math.min(1.47,drag.pitch+(e.offsetY-drag.y)*.009))
 }else{
   const q=V(e.offsetX/cv.clientWidth*2-1,1-e.offsetY/cv.clientHeight*2,drag.depth).unproject(cam);
   if(drag.key==='point'||drag.key.startsWith('basis')){
     const dir=cam.getWorldDirection(V());
     if(Math.abs(dir.z)<.001)return;
     q.addScaledVector(dir,-q.z/dir.z);
     if(drag.key!=='point'){
       const xAxis=drag.key==='basisX';
       const a=Math.atan2(q.y,q.x)*180/Math.PI-(xAxis?0:90);
       s.rot=(a+540)%360-180;
       if(xAxis)s.scale=Math.min(2.5,q.length());
       update();return
     }
     const b=THREE.Triangle.getBarycoord(q,...compute(mode,s).tri,V()).max(V());
     s.p=b.x/(b.x+b.y+b.z);s.q=b.y/(b.x+b.y+b.z)
   }else s[drag.key]=q.clampScalar(-8,8)
 }
 update()
};
cv.onlostpointercapture=cv.onpointercancel=()=>{drag=null;update()};
cv.onwheel=e=>{e.preventDefault();s.zoom=Math.min(3,Math.max(.35,s.zoom*Math.exp(-.001*e.deltaY)));update()};
html('nav',Object.entries(lessons).map(([id,t],i)=>'<button data-mode="'+id+'"><small>0'+(i+1)+'</small>'+t[0]+'</button>').join(''));
$('nav').onclick=e=>{const btn=e.target.closest('button');if(btn)location.hash=btn.dataset.mode};
$('reset').onclick=boot;
$('iso').onclick=()=>{s.yaw=.56;s.pitch=.38;s.zoom=1;update()};
$('front').onclick=()=>{s.pitch=s.yaw=0;s.zoom=1;update()};
$('step').onclick=()=>{step++;update()};
$('auto').onclick=()=>{setAuto(!auto);if(auto)requestAnimationFrame(play)};
let lastTime=0;
function play(time){
 if(!auto)return;
 const dt=Math.min(50,time-lastTime);lastTime=time;
 if(['matrix','vector','tbn'].includes(mode))s.rot=(s.rot+180+dt*.035)%360-180;
 else if(mode==='interpolate'){s.p=.33+.29*Math.sin(time*.001);s.q=(1-s.p)*.6}
 else if(mode==='normalize')s.a=mul(unit(s.a)||X,1.3+Math.sin(time*.001));
 else {const key=mode==='lighting'?'eye':'b';s[key]=rz(s[key],dt*.043)}
 update();requestAnimationFrame(play)
}
$('save').onclick=()=>{
 const content=JSON.stringify({experiment:mode,space:$('space').innerText,inputs:s,theory:compute(mode,s),snapshot:mode==='tbn'?snapshot:undefined,
   prediction:$('guess').value,observed:$('observation').value},null,2);
 const a=document.createElement('a');a.href=URL.createObjectURL(new Blob([content],{type:'application/json'}));
 a.download='ShaderLab-'+mode+'.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),5000)
};
window.addEventListener('hashchange',boot);boot();
new ResizeObserver(()=>draw(compute(mode,s))).observe(cv.parentElement);
