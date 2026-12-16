'use strict';
const $=id=>document.getElementById(id);
const lessons={
 vector:['坐标系','一根箭头，两套读数','坐标是箭头沿各根基轴的读数。旋转基，观察固定箭头在新坐标系里的分量。','角度按右手约定：从 +Z 看向原点，逆时针为正。保持箭头不动，只转动橙色坐标系。什么量始终保持不变？'],
 normalize:['单位化','把方向放到单位球上','从原点沿箭头延伸，第一次遇到单位球的位置给出单位方向。','试试长度小于 1 的箭头，再试零向量。'],
 dot:['点乘','把一根箭头投到另一根上','从 B 的端点向 A 所在的直线作垂线。脚点在反方向时，有符号投影为负。','将 B 拉长一倍，对比原始点积和夹角余弦。'],
 cross:['叉乘','两条边如何撑起一个面积','两根箭头张成一块平行四边形。叉积垂直于这块面，长度等于面积。','先预测交换 A、B 后哪些量会变化，再试平行和反平行。'],
 tbn:['切线空间','球面上的局部坐标系','选取法线 N 的端点。青色箭头由固定 up 构造，橙色网格是可旋转的局部 UV 小片。','只转动 UV 小片，再切换镜像。比较辅助切线和 UV 基。'],
 matrix:['矩阵','移动基向量，重建原来的点','矩阵的列是各单位轴变换后的去向。用原来的坐标给这些新轴加权。','先缩放后转动时，拖 X′ 改变新基。再交换顺序，看相同输入走向哪里。'],
 interpolate:['插值','用三个顶点混出内部的颜色','每个顶点贡献一种基色。拖动白点，观察三个权重此消彼长。','把点放在一条边上，看看哪个顶点的权重消失了。'],
 lighting:['光照','寻找光线与视线的中间方向','L 指向光源，V 指向观察者。单位方向之和给出两条射线的角平分线方向。','固定光源，转动视线。比较半程方向、高光与漫反射。']
};
let mode,s,step=0,auto=false,cam,grips=[],drag,snapshot;
const cv=$('scene'),ctx=cv.getContext('2d');
const mint='#56ebc3',orange='#ffc077',blue='#84b6ff',pink='#fb91ae',white='#eaf4ff',gray='#89a7b8';
const f=x=>x==null?'未定义':x.isVector3?'('+x.toArray().map(f).join(', ')+')':Number(x.toFixed(4)).toString();
const html=(id,value)=>$(id).innerHTML=value;
function setAuto(on){auto=on;$('auto').textContent=on?'Ⅱ 暂停':'▶ 演示';$('auto').classList.toggle('live',on)}
function boot(){
 mode=Object.hasOwn(lessons,location.hash.slice(1))?location.hash.slice(1):'vector';
 setAuto(false);step=0;drag=null;
 s={a:V(1.4,.3,.1),b:V(.35,1.35,-.35),eye:V(.68,.58,.45),rot:35,scale:1.65,reverse:false,
  p:.25,q:.35,power:12,norm:false,yaw:.48,pitch:.35,zoom:1};
 if(mode==='tbn'){
   s.a=snapshot?snapshot.input.clone():V(.6,.8,0);
   if(snapshot){s.yaw=-2.13;s.pitch=.38;s.zoom=1.12}
 }
 if(mode==='lighting'){s.a=V(0,1,0);s.b=V(-.85,.9,.35)}
 if(mode==='interpolate'||mode==='matrix'||mode==='vector'){s.yaw=s.pitch=0;s.a=V(1,1,0)}
 if(mode==='cross'){s.yaw=.75;s.pitch=.1;s.zoom=1.22}
 const item=lessons[mode];
 $('title').textContent=item[1];$('intuition').textContent=item[2];$('try').textContent=item[3];
 $('guess').value=$('observation').value='';
 document.querySelectorAll('nav button').forEach(el=>el.setAttribute('aria-current',el.dataset.mode===mode));
 $('space').textContent=mode==='interpolate'?'屏幕空间 · 等 w':mode==='matrix'?'列向量 · Z 轴':'世界空间 · XYZ';
 inputs();update()
}
function inputs(){
 let content='';
 const vec=(name,label)=>content+='<div class="pair"><span>'+label+'</span>'+['x','y','z'].map(axis=>'<input type="number" step="0.1" min="-8" max="8" aria-label="'+label+'.'+axis+'" data-key="'+name+'" data-axis="'+axis+'">').join('')+'</div>';
 const range=(name,label,min,max,inc=1)=>content+='<label class="pair"><span>'+label+'</span><input type="range" min="'+min+'" max="'+max+'" step="'+inc+'" data-key="'+name+'"><output></output></label>';
 if(mode!=='interpolate')vec('a',mode==='tbn'||mode==='lighting'?'N 输入':'A');
 if(['dot','cross','lighting'].includes(mode))vec('b',mode==='lighting'?'L 输入':'B');
 if(mode==='lighting'){vec('eye','V 输入');range('power','指数',1,64)}
 if(['vector','matrix','tbn'].includes(mode))range('rot',mode==='tbn'?'UV 角度':'角度 °',-180,180);
 if(mode==='matrix')range('scale','X 倍率',-2.5,2.5,.05);
 if(mode==='interpolate'){range('p','红权重',0,1,.01);range('q','绿权重',0,1,.01)}
 if(['dot','cross','normalize'].includes(mode))range('length',mode==='normalize'?'A 长度':'B 长度',0,3,.01);
 const actions={
  vector:['旋转 90°','世界基'],normalize:['零向量','3-4-5'],dot:['B 加倍','垂直','反向'],
  cross:['交换 A / B','平行','反平行','单位方向'],tbn:['转 90°','镜像 V','极点','还原 N'],
  matrix:['交换顺序','旋转 90°','不缩放'],interpolate:['重心','红绿边','蓝顶点'],lighting:['正入射','L 与 V 反向']
 };
 html('controls',content+'<div class="presets">'+actions[mode].map(x=>'<button>'+x+'</button>').join('')+'</div>');
 $('controls').oninput=e=>{
   const {key,axis}=e.target.dataset,x=e.target.valueAsNumber;
   if(!Number.isFinite(x))return;
   setAuto(false);
   if(axis)s[key][axis]=Math.max(-8,Math.min(8,x));
   else if(key==='length'){const k=mode==='normalize'?'a':'b';s[k]=mul(unit(s[k])||X,x)}
   else {s[key]=x;if(key==='p')s.q=Math.min(s.q,1-x);if(key==='q')s.p=Math.min(s.p,1-x)}
   update(e.target);
 };
 $('controls').onclick=e=>{
   if(e.target.tagName!=='BUTTON')return;
   setAuto(false);
   switch(e.target.textContent){
    case '交换 A / B':[s.a,s.b]=[s.b,s.a];break;
    case '平行':s.b=s.a.clone();break;
    case '反平行':case '反向':s.b=mul(s.a,-1);break;
    case '单位方向':s.norm=!s.norm;break;
    case '垂直':s.b=cross(s.a,Math.abs(s.a.y)<s.a.length()*.9?Y:X);break;
    case 'B 加倍':s.b.multiplyScalar(2);break;
    case '转 90°':s.rot=(s.rot+270)%360-180;break;
    case '旋转 90°':s.rot=90;break;
    case '世界基':s.rot=0;break;
    case '不缩放':s.scale=1;break;
    case '镜像 V':case '交换顺序':s.reverse=!s.reverse;break;
    case '极点':s.a=Y.clone();break;
    case '还原 N':s.a=snapshot?snapshot.input.clone():V(.6,.8);break;
    case '零向量':s.a=V();break;
    case '3-4-5':s.a=V(3,4);break;
    case '重心':s.p=s.q=1/3;break;
    case '红绿边':s.p=s.q=.5;break;
    case '蓝顶点':s.p=s.q=0;break;
    case '正入射':s.b=s.a.clone();break;
    case 'L 与 V 反向':s.eye=mul(s.b,-1);break;
   }
   update()
 }
}
function describe(o){
 const a=s.a,b=s.b;
 switch(mode){
 case 'vector':return [[['局部 A′',o.local],['世界 A',a],['|A|',o.length],['旋转角 °',s.rot]],
  [['局部 X 轴在世界中的方向',o.u],['沿局部 X 轴投影  A · X′',o.local.x],['沿局部 Y 轴投影  A · Y′',o.local.y]],'float3 local = mul(transpose(R), A);',{A:mint,'局部基':orange}];
 case 'normalize':return [[['原向量 A',a],['单位方向',o.n],['原长度',o.length],['新长度',o.radius]],
  [['平方和  x² + y² + z²',a.lengthSq()],['开平方  |A|',o.length],['沿 A 取单位长度  A / |A|',o.n]],o.n?'float3 dir = normalize(A);':'// 零向量没有方向，停止归一化',{A:mint,'单位球':gray,'单位方向':orange}];
 case 'dot':return [[['A · B',o.d],['夹角 °',o.degrees],['有符号投影长度',o.projection],['cos θ',o.cos]],
  [['对应分量乘积',a.clone().multiply(b)],['加总  AxBx + AyBy + AzBz',o.d],['只保留方向  Â · B̂',o.cos]],'float d = dot(A, B);\n'+(o.n?'float projected = dot(normalize(A), B);':'// A 无方向，不能作为投影轴'),{A:mint,B:orange,'投影':blue}];
 case 'cross':return [[['A × B',o.r],['夹角 °',o.degrees],['面积  |A × B|',o.m],['单位方向',o.t]],
  [['以 A 为底，底长 |A|',a.length()],['高  |B| sin θ',o.height],['面积  底 × 高',o.m],['垂直方向，顺序按右手定则',o.t]],'float3 raw = cross(A, B);\n'+(s.norm&&o.t?'float3 dir = normalize(raw);':o.t?'float area = length(raw);':'// 面积为 0，无单位方向'),{A:mint,B:orange,[s.norm?'单位方向':'A × B']:blue,'高':pink}];
 case 'tbn':return [[['UV 切线 U',o.uv],['辅助切线 T',o.t],['UV 副切线 V',o.bit],['辅助 T 编码 RGB',o.color]],
  [['球面单位法线 N',o.n],['N × up，up = (0, 1, 0)',o.raw],['在切平面转动 U，V 符号',s.reverse?-1:1],['辅助 B = N × T',o.bt]],o.t?'// 局部 UV 示例，U 为单位切线\nfloat3 V = '+(s.reverse?'-':'')+'cross(N, U);':'// 固定 up 构造退化，停止生成该小片',{N:blue,'固定 up 构造 T':mint,'UV 小片':orange}];
 case 'matrix':return [[['输出 M A',o.result],['输入 A',a],['新 X 轴',o.i],['新 Y 轴',o.j]],
  [[s.reverse?'先转动，再沿世界 X 缩放':'先沿 X 缩放，再转动',s.rot],['x 倍新 X 轴',o.xpart],['y 倍新 Y 轴',o.ypart],['两者相加，保留 Z',o.result]],'float3 result = '+(s.reverse?'mul(S, mul(R, A));':'mul(R, mul(S, A));'),{A:mint,'变换后':orange,'新基':blue}];
 case 'interpolate':return [[['RGB 权重',o.w],['位置 P',o.point],['权重之和',o.sum],['蓝权重',o.w.z]],
  [['从红顶点贡献的位置',mul(o.tri[0],s.p)],['从绿顶点贡献的位置',mul(o.tri[1],s.q)],['加上蓝顶点贡献，得到 P',o.point]],'// 三个顶点的裁剪 w 相同\nfloat3 rgb = r * C0 + g * C1 + b * C2;',{R:pink,G:mint,B:blue,'采样点':white}];
 case 'lighting':return [[['半程 H',o.h],['反射 R',o.ref],['漫反射因子',o.diffuse],['高光角度项',o.spec]],
  [['单位 L 与 V 相加',o.l&&o.eye?o.l.clone().add(o.eye):null],['归一化得到 H',o.h],['正面程度  max(N · H, 0)',o.n&&o.h?Math.max(0,o.n.dot(o.h)):null],['单独观察幂次，不含遮挡',o.spec]],'// L、V、N 已单位化\n'+(o.h?'float3 H = normalize(L + V);':'// H 无定义')+'\nfloat3 R = reflect(-L, N);',{N:blue,L:orange,V:mint,H:pink,R:white}];
 }
}
function update(except){
 document.querySelectorAll('#controls input').forEach(el=>{
   const {key,axis}=el.dataset;
   const x=axis?s[key][axis]:key==='length'?(mode==='normalize'?s.a:s.b).length():s[key];
   if(key==='length')el.max=Math.max(3,Math.ceil(x));
   if(el!==except)el.value=Number(x.toFixed(6));
   if(!axis)el.nextElementSibling.textContent=f(x)
 });
 const o=compute(mode,s),[values,steps,code,legend]=describe(o);
 html('readout',values.map(([k,v])=>'<div><small>'+k+'</small><strong>'+f(v)+'</strong></div>').join(''));
 if(step>steps.length)step=0;
 $('step').textContent=step?(step===steps.length?'显示全部':'下一步 '+step+'/'+steps.length):'分步看';
 html('steps',steps.slice(0,step||steps.length).map(([k,v],i)=>'<div><i>0'+(i+1)+'</i>'+k+'<strong>'+f(v)+'</strong></div>').join(''));
 $('code').textContent=code+'\n// '+values[0][0]+' = '+f(values[0][1]);
 html('legend',Object.entries(legend).map(([k,color])=>'<span style="color:'+color+'">'+k+'</span>').join(''));
 draw(o);showSnapshot(o)
}

// 只接受本地快照的数值行，永不执行文件内容。Unity 坐标与理论坐标使用同一组分量。
function readSnapshot(text){
 const lines=text.split(/\r?\n/);
 const axis=lines[0].match(/\s([TBN])\s+-?[\d.,]+°\s+Unity /)?.[1];
 if(!axis)throw Error('请选择 Shader Debugger 保存的 txt 文件。');
 const gpu={};
 for(const line of lines){
   const [name,value]=line.split('\t');
   if(!['normalWS','N','up','crossRaw','lengthCross','T','B','color'].includes(name))continue;
   if(value==='未定义'){gpu[name]=null;continue}
   const parts=value?.replace(/[()]/g,'').split(/,\s+/).map(x=>Number(x.replace(',','.')));
   if(parts?.length!==(name==='lengthCross'?1:3)||!parts.every(Number.isFinite))throw Error('无法读取 '+name+' 的各分量。');
   gpu[name]=parts.length===1?parts[0]:V(...parts)
 }
 if(!gpu.normalWS||!gpu.normalWS.length()||Object.keys(gpu).length!==8)throw Error('缺少有效观察点，请采集网格内的像素。');
 return {axis,gpu,input:gpu.normalWS}
}
$('import').onclick=()=>$('snapshot').click();
$('snapshot').onchange=async e=>{
 const file=e.target.files[0];if(!file)return;
 try{
   if(file.size>65536)throw Error('请选择单个像素的读数 txt。');
   snapshot=readSnapshot(await file.text());
   if(location.hash==='#tbn')boot();else location.hash='tbn'
 }catch(error){alert(error.message)}
 finally{e.target.value=''}
};
function showSnapshot(o){
 const panel=$('comparison');
 panel.hidden=!snapshot||mode!=='tbn';
 if(panel.hidden)return;
 const {gpu,axis,input}=snapshot;
 const selected={N:o.n,T:o.t,B:o.bt}[axis];
 const theory={N:o.n,up:Y,crossRaw:o.raw,lengthCross:o.raw?.length(),T:o.t,B:o.bt,color:selected?mul(selected,.5).addScalar(.5):null};
 const same=s.a.equals(input);
 const rows=Object.entries(theory).map(([name,v])=>{
   const g=gpu[name],d=v==null||g==null?null:typeof v==='number'?Math.abs(g-v):Math.max(...v.toArray().map((x,i)=>Math.abs(x-g.getComponent(i))));
   return '<tr><td>'+name+'</td><td>'+f(v)+'</td><td>'+f(g)+'</td><td class="'+(d<=.005?'pass':'diff')+'">'+(!same?'输入已变化':d===null?'无定义':d<=.005?'相符':'偏差')+'</td></tr>'
 });
 html('comparison','<div class="sub"><b>固定 up 构造 · '+axis+' 图 · 分量误差 ≤ 0.005</b><div><button id="restoreInput">恢复采样输入</button> <button id="forget">移除快照</button></div></div><table><tr><th>变量</th><th>理论值</th><th>GPU 实测</th><th>对照</th></tr>'+rows.join('')+'</table>');
 $('restoreInput').onclick=()=>{setAuto(false);s.a=input.clone();update()};
 $('forget').onclick=()=>{snapshot=null;update()}
}
