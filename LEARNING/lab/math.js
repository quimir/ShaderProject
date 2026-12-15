// 只计算理论值。保留原始长度，零向量没有单位方向。
const V=(x=0,y=0,z=0)=>new THREE.Vector3(x,y,z);
const X=V(1),Y=V(0,1),Z=V(0,0,1);
const mul=(v,k)=>v.clone().multiplyScalar(k), unit=v=>v && v.length()>0?mul(v,1/v.length()):null;
const cross=(a,b)=>a.clone().cross(b), angle=d=>d*Math.PI/180;
const rz=(v,d)=>v.clone().applyAxisAngle(Z,angle(d));
function compute(mode,s){
  const a=s.a,b=s.b, n=unit(a),l=unit(b),d=a.dot(b),r=cross(a,b),m=r.length();
  const cos=n&&l?THREE.MathUtils.clamp(n.dot(l),-1,1):null;
  const foot=n?mul(n,b.dot(n)):null;
  const rotated=rz(a,-s.rot), u=rz(X,s.rot),v=rz(Y,s.rot);
  if(mode==='vector') return {u,v,local:rotated,length:a.length()};
  if(mode==='normalize')return {n,length:a.length(),radius:n?.length()};
  if(mode==='dot'||mode==='cross')return {n,l,d,cos,foot,r,m,t:unit(r),
    degrees:cos===null?null:Math.acos(cos)*180/Math.PI,
    projection:n?b.dot(n):null,height:foot?foot.distanceTo(b):null};
  if(mode==='matrix'){
    const scale=q=>q.clone().multiply(V(s.scale,1,1));
    const transform=q=>s.reverse?scale(rz(q,s.rot)):rz(scale(q),s.rot);
    const i=transform(X),j=transform(Y),result=transform(a);
    return {i,j,result,xpart:mul(i,a.x),ypart:mul(j,a.y)};
  }
  if(mode==='tbn'){
    // 圆球的一个局部 UV 小片，旋转其 U 轴；不能代表任意导入网格的烘焙切线。
    const raw=n?cross(n,Y):null,t=unit(raw),bt=t?unit(cross(n,t)):null;
    const uv=t?t.clone().applyAxisAngle(n,angle(s.rot)):null;
    const bit=uv?mul(cross(n,uv),s.reverse?-1:1):null;
    return {n,raw,t,bt,uv,bit,color:t?mul(t,.5).addScalar(.5):null};
  }
  if(mode==='interpolate'){
    const w=V(s.p,s.q,1-s.p-s.q);
    const tri=[V(-1.4,-.9),V(1.4,-.9),V(0,1.45)];
    const point=tri.reduce((sum,q,i)=>sum.addScaledVector(q,w.getComponent(i)),V());
    return {tri,w,point,sum:w.x+w.y+w.z};
  }
  if(mode==='lighting'){
    const eye=unit(s.eye),h=l&&eye?unit(l.clone().add(eye)):null;
    return {n,l,eye,h,ref:n&&l?mul(l,-1).reflect(n):null,
      diffuse:cos===null?null:Math.max(0,cos),spec:n&&h?Math.pow(Math.max(0,n.dot(h)),s.power):null};
  }
}
