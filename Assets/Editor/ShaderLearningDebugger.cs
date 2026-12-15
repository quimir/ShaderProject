using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShaderLearning
{
    // 观察 FlatColor 本身的片元输出，绝不把 CPU 计算填到实测列。
    public sealed class ShaderLearningDebugger : EditorWindow
    {
        const int Size = 224;
        const float Epsilon = .005f;
        static readonly string[] Axes = { "T", "B", "N" };
        static readonly string[] Names = { "normalWS", "N", "up", "crossRaw", "lengthCross", "T", "B", "color", "rotatedN" };
        static readonly string[] Types = { "float3", "half3", "half3", "half3", "half", "half3", "half3", "half3", "float3" };
        static readonly string[] Steps = {
            "由顶点 normalOS 转到世界空间，经光栅化插值。此行用作共同输入。",
            "检查长度，再取单位方向。", "固定世界 Y 轴。",
            "对照 N 与 up 的叉积。", "先看长度，再判断能否定向。",
            "固定本课的叉乘顺序并单位化。", "用 N 和辅助 T 造第三根轴。",
            "当前轴从 [-1,1] 映射到 [0,1]。", "用 TransformDirection 等效的纯旋转作参考。"
        };
        MeshFilter subject;
        int axis, index = Size * (Size / 2) + Size / 2;
        float degrees = 90;
        bool explain = true, showAxes = true, compare = true;
        [NonSerialized] Texture2D preview;
        Color[][] data;
        string notice;
        Vector2 scroll;
        string capture;
        Vector3 vertexNormal;

        [MenuItem("Window/Shader Learning/Shader Debugger")]
        public static void Open() => GetWindow<ShaderLearningDebugger>("Shader Debugger");

        void OnEnable()
        {
            subject = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<MeshFilter>() : null;
            if (!subject || !IsLearningMesh(subject)) subject = GameObject.Find("Sphere")?.GetComponent<MeshFilter>();
            minSize = new Vector2(455, 420);
        }
        static bool IsLearningMesh(MeshFilter obj)
        {
            var material = obj ? obj.GetComponent<MeshRenderer>()?.sharedMaterial : null;
            return material && material.shader && material.shader.name == "ShaderLearning/FlatColor";
        }
        void OnDisable() => Clear();
        void Clear()
        {
            if (preview) DestroyImmediate(preview);
            data = null;
            notice = null;
        }

        // 一次点击才执行，所有槽使用同一个变换和采样网格。读回完成后才回收 RT。
        static Color[][] Read(MeshFilter obj, int selected, float angle)
        {
            if (!IsLearningMesh(obj) || !obj.sharedMesh || obj.sharedMesh.subMeshCount != 1)
                throw new InvalidOperationException("请选择使用 ShaderLearning/FlatColor 的单子网格。");
            if (!SystemInfo.supportsAsyncGPUReadback || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat))
                throw new InvalidOperationException("当前图形设备不支持所需的浮点回读。");
            var renderer = obj.GetComponent<MeshRenderer>();
            if (ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader)) throw new InvalidOperationException("请先检查 Shader 编译信息。");
            var bounds = renderer.bounds;
            float r = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) * 1.1f;
            if (!(r > 0)) throw new InvalidOperationException("空网格或包围盒退化。");
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) *
                Matrix4x4.Translate(-bounds.center + Vector3.forward * (3 * r));
            var proj = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-r, r, -r, r, r, 5 * r), true);
            var mat = new Material(renderer.sharedMaterial) { hideFlags = HideFlags.HideAndDontSave };
            var dest = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            try
            {
                mat.EnableKeyword("_LEARNING_PROBE");
                var block = new MaterialPropertyBlock();
                block.SetMatrix("_LabVP", proj * view);
                block.SetFloat("_LabAxis", selected);
                block.SetFloat("_LabAngle", angle * Mathf.Deg2Rad);
                var snapshots = new Color[10][];
                using (var cmd = new CommandBuffer { name = "Shader Learning · 观察片元" })
                {
                    for (int i = 0; i < snapshots.Length; i++)
                    {
                        block.SetFloat("_LabSlot", i + 1);
                        cmd.Clear();
                        cmd.SetRenderTarget(dest);
                        cmd.ClearRenderTarget(true, true, Color.clear);
                        cmd.DrawMesh(obj.sharedMesh, obj.transform.localToWorldMatrix, mat, 0, 0, block);
                        Graphics.ExecuteCommandBuffer(cmd);
                        var req = AsyncGPUReadback.Request(dest, 0, TextureFormat.RGBAFloat);
                        req.WaitForCompletion();
                        if (req.hasError) throw new InvalidOperationException("GPU 回读失败，保留待验证。");
                        snapshots[i] = req.GetData<Color>().ToArray();
                    }
                }
                return snapshots;
            }
            finally { RenderTexture.ReleaseTemporary(dest); DestroyImmediate(mat); }
        }

        public void Sample(MeshFilter obj, int selected = 0)
        {
            Clear();
            subject = obj;
            axis = selected;
            try
            {
                data = Read(subject, axis, degrees);
                int hit = Array.FindIndex(data[9], c => c.a > 0);
                if (hit < 0 || !Close(ToV(data[9][hit]), new Vector3(-2,.5f,3)))
                    throw new InvalidOperationException("未通过线性浮点校准，请检查变体、网格与设备。");
                preview = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true)
                    { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
                var pixels = (Color[])data[7].Clone();
                for (int i=0; i<pixels.Length; i++) if (pixels[i].a < 0) pixels[i]=Color.gray;
                preview.SetPixels(pixels);
                preview.Apply();
                var mesh = subject.sharedMesh;
                vertexNormal = mesh.isReadable && mesh.normals.Length>0 ? mesh.normals[0] : Vector3.zero;
                capture = $"{DateTime.Now:O}  {subject.name}  {Axes[axis]}  {degrees:F2}°  Unity {Application.unityVersion}  {SystemInfo.graphicsDeviceType}";
            }
            catch (Exception ex) { Clear(); notice = "环境待验证 · " + ex.Message; }
            Repaint();
        }

        static Vector3 ToV(Color c) => new Vector3(c.r,c.g,c.b);
        static bool Close(Vector3 a, Vector3 b) => (a-b).sqrMagnitude >= 0 &&
            Mathf.Abs(a.x-b.x)<=Epsilon && Mathf.Abs(a.y-b.y)<=Epsilon && Mathf.Abs(a.z-b.z)<=Epsilon;
        static Vector3[] Reference(Vector3 raw, int axis, float degrees)
        {
            var n = raw.normalized;
            var c = Vector3.Cross(n,Vector3.up);
            var t = c.normalized;
            var b = Vector3.Cross(n,t).normalized;
            var color = ((axis==0?t:axis==1?b:n)+Vector3.one)*.5f;
            return new[]{raw,n,Vector3.up,c,new Vector3(c.magnitude,0,0),t,b,color,Quaternion.AngleAxis(degrees,Vector3.forward)*n};
        }
        static string Format(int i, Vector3 v) => i==4 ? v.x.ToString("F5") : v.ToString("F5");

        // 可供自检使用。每行都从同一原始输入重新推导，避免后面步骤掩盖前面的偏差。
        static string Compare(Color[][] frames, int pixel, int axis, float angle, Action<int,string,string,string> emit)
        {
            if (frames[0][pixel].a == 0) return "背景像素，请在物体内选点。";
            var raw=ToV(frames[0][pixel]);
            if (!(raw.sqrMagnitude > 1e-10f)) return "输入法线退化，暂停判定。";
            var refs=Reference(raw,axis,angle);
            bool pole=refs[4].x < 1e-5f;
            int first=-1;
            for(int i=0;i<Names.Length;i++)
            {
                var c=frames[i][pixel];
                bool skip=pole && (i==5 || i==6 || (i==7 && axis!=2));
                bool todo=i==8 && c.a<0;
                bool ok=c.a>0 && Close(ToV(c),refs[i]);
                if(!ok && !skip && !todo && first<0) first=i;
                emit(i,skip?"未定义":todo?"待手写":Format(i,ToV(c)),i==0?"同一输入":skip?"—":Format(i,refs[i]),
                    skip||todo?"—":i==0?"输入":ok?"相符":"偏差");
            }
            if (first>=0) return "前 "+first+" 个观察点已核对。首次偏差 · "+Names[first]+"  "+Steps[first]+"  保持其余输入不变，单独检查此行。";
            return pole?"固定轴构造退化，跳过无定义的方向。":"已接入的观察点与参考相符。";
        }

        internal static void TestComparison()
        {
            var frames=new Color[10][];
            Vector3[] expected=Reference(new Vector3(.6f,.8f,0),0,90);
            for(int i=0;i<expected.Length;i++)
            {
                var v=expected[i];
                frames[i]=new[]{new Color(v.x,v.y,v.z,1)};
            }
            string Check() => Compare(frames,0,0,90,(i,g,c,state)=>{});
            if(!Check().StartsWith("已接入")) throw new Exception("同一输入的对照失败");
            frames[3][0].b*=-1;
            frames[5][0].b*=-1;
            if(!Check().Contains("首次偏差 · crossRaw")) throw new Exception("未定位第一次偏差");
        }

        public string Report()
        {
            if(data==null)return notice??"尚未取样";
            var sb=new StringBuilder(capture+"\nFragment / WS  pixel ("+index%Size+", "+index/Size+")  ε="+Epsilon+"\n");
            sb.AppendLine("顶点 0 normalOS（网格样例） "+(vertexNormal==Vector3.zero?"不可读":vertexNormal.ToString("F5")));
            sb.AppendLine("变量\tGPU\tC# 参考\t状态");
            string result=Compare(data,index,axis,degrees,(i,g,c,state)=>sb.AppendLine($"{Names[i]}\t{g}\t{c}\t{state}"));
            return sb.AppendLine(result).ToString();
        }

        public void SaveEvidence(string directory, string name)
        {
            if (data==null || data[0][index].a==0) throw new InvalidOperationException("先选择物体内的有效采样点。");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory,name+".png"), preview.EncodeToPNG());
            File.WriteAllText(Path.Combine(directory,name+".txt"), Report());
        }

        void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            subject=(MeshFilter)EditorGUILayout.ObjectField("观察对象",subject,typeof(MeshFilter),true);
            axis=GUILayout.Toolbar(axis,Axes);
            degrees=EditorGUILayout.Slider("T0.4 · 绕 Z 旋转",degrees,-180,180);
            if (EditorGUI.EndChangeCheck()) Clear();
            if (GUILayout.Button("采集 GPU 快照   ·   Fragment / World Space")) Sample(subject,axis);
            if (data==null) {EditorGUILayout.HelpBox(notice??"请选择 FlatColor 网格。独立正交预览只渲染此物体，不修改场景材质。",MessageType.Info);return;}
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label(capture,EditorStyles.miniLabel);
            var row=EditorGUILayout.GetControlRect(false,Size);
            var rect=new Rect(row.x,row.y,Size,Size);
            EditorGUI.DrawRect(rect,new Color(.06f,.1f,.14f));
            GUI.DrawTexture(rect,preview);
            if (Event.current.type==EventType.MouseDown && rect.Contains(Event.current.mousePosition))
            {
                var p=Event.current.mousePosition-rect.position;
                index=(Size-1-(int)p.y)*Size+(int)p.x;
                Event.current.Use();
                Repaint();
            }
            var pt=new Vector2(rect.x+(index%Size)+.5f,rect.y+Size-1-(index/Size)+.5f);
            EditorGUI.DrawRect(new Rect(pt.x-5,pt.y,11,1),Color.white);
            EditorGUI.DrawRect(new Rect(pt.x,pt.y-5,1,11),Color.white);
            GUILayout.BeginArea(new Rect(rect.xMax+12,row.y,row.width-Size-12,Size));
            GUILayout.Label($"点选像素 ({index%Size}, {index/Size})");
            GUILayout.Label("顶点 0 · normalOS 示例\n"+(vertexNormal==Vector3.zero?"不可读":vertexNormal.ToString("F3")));
            showAxes=GUILayout.Toggle(showAxes,"显示方向投影（世界 XY）");
            compare=GUILayout.Toggle(compare,"对照 C# 参考值");
            explain=GUILayout.Toggle(explain,"查看计算过程");
            if (GUILayout.Button("复制读数")) EditorGUIUtility.systemCopyBuffer=Report();
            using(new EditorGUI.DisabledScope(data[0][index].a==0))
                if (GUILayout.Button("保存图与读数"))
                {
                    SaveEvidence(Path.Combine(LearningQuizWindow.ProjectRoot,"LEARNING/shots"),"Debug-"+Axes[axis]+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
                    ShowNotification(new GUIContent("已保存到 LEARNING/shots"));
                }
            GUILayout.EndArea();
            if(showAxes && data[0][index].a>0)
            {
                Handles.BeginGUI();
                var old=Handles.color;
                for(int i=0;i<3;i++){
                    Color c=data[new[]{5,6,1}[i]][index];
                    if(c.a<=0)continue;
                    Handles.color=new[]{Color.red,Color.green,Color.blue}[i];
                    var end=pt+new Vector2(c.r,-c.g)*50;
                    Handles.DrawAAPolyLine(3,pt,end);GUI.Label(new Rect(end.x,end.y,24,20),Axes[i]);
                }
                Handles.color=old;
                Handles.EndGUI();
            }
            EditorGUILayout.LabelField(compare?"GPU 实测 / C# 参考 · 分量误差 ≤ 0.005":"GPU 实测 · 线性数值",EditorStyles.boldLabel);
            var result=Compare(data,index,axis,degrees,(i,g,c,state)=>{
                GUILayout.Label(Names[i]+"  "+Types[i]+"   "+g+(compare?"    "+c+"  "+state:""),EditorStyles.wordWrappedLabel);
                if(explain)GUILayout.Label(Steps[i],EditorStyles.miniLabel);
            });
            if(compare || data[0][index].a==0)EditorGUILayout.HelpBox(result,MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
    }
}
