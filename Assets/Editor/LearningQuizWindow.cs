// 练习题窗口 —— 阶段 0 题库（LEARNING/exercises/S0-quiz.json）的做题与判分入口。
//
// 设计要点（为什么不是普通的问答框）：
//   1. 每道数值题的答案都存在 recompute 字段里，窗口会**独立重算一遍**再和 answer 比对。
//      二者不一致时顶部亮红条「题卡自检失败」——那是题目错了，不是答错了。
//   2. 选择题/数值题的判分是纯计算，没有任何主观空间。
//   3. source 题的答案必须能在工程文件里被找到，窗口把那一行原文读出来当证据。
//
// 菜单：Window ▸ Shader Learning ▸ 练习题
//       Tools  ▸ Shader Learning ▸ 练习题自检（把自检结果打进 Console，供无界面校验）

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ShaderLearning
{
    [Serializable]
    public class QuizTrap
    {
        public float[] value;
        public int choice;
        public string why;
    }

    [Serializable]
    public class QuizRecompute
    {
        public string op;
        public float[] a;
        public float[] b;
    }

    [Serializable]
    public class QuizQuestion
    {
        public string id;
        public string task;
        public string kind;        // numeric | choice | source
        public string format;      // vec3 | scalar
        public string title;
        public string prompt;
        public string hint;
        public string material;    // 指向资料页小节
        public float[] answer;
        public float tolerance;
        public QuizRecompute recompute;
        public string why;
        public string solution;
        public QuizTrap[] traps;
        public string[] options;
        public int answerIndex = -1;
        public string answerText;
        public int version;
        public string sourceFile;
        public string sourcePattern;
    }

    [Serializable]
    public class QuizBank
    {
        public int schemaVersion;
        public string title;
        public string note;
        public string opsDoc;
        public QuizQuestion[] questions;
    }

    public class LearningQuizWindow : EditorWindow
    {
        const string PrefRoot = "ShaderLearningQuiz/"; // 仅读取旧输入，不沿用旧判分

        // ─────────────────────────────── 路径 ───────────────────────────────

        public static string ProjectRoot
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
        }

        public static string QuizPath
        {
            get { return Path.Combine(ProjectRoot, "LEARNING", "exercises", "S0-quiz.json"); }
        }

        public static string ResultsPath
        {
            get { return Path.Combine(ProjectRoot, "LEARNING", "exercises", "results.json"); }
        }

        // ─────────────────────────────── 状态 ───────────────────────────────

        class QState
        {
            public string[] fields = { "", "", "" };
            public int choice = -1;
            public string text = "";
            public int verdict;      // 0 未做, 1 对, 2 错
            public string feedback = "";
            public bool showHint;
            public bool showSolution;
        }

        QuizBank bank;
        string loadError;
        readonly List<string> cardProblems = new List<string>();
        readonly Dictionary<string, QState> state = new Dictionary<string, QState>();
        Vector2 scroll;

        [MenuItem("Window/Shader Learning/练习题", false, 20)]
        public static void Open()
        {
            var w = GetWindow<LearningQuizWindow>("练习题");
            w.minSize = new Vector2(560, 420);
            w.Reload();
        }

        // 无界面自检：把结果打进 Console，便于命令行/CI 校验题库是否还自洽。
        [MenuItem("Tools/Shader Learning/练习题自检", false, 21)]
        public static void SelfCheckMenu()
        {
            string err;
            var b = LoadBank(out err);
            if (b == null) { Debug.LogError("[练习题自检] " + err); return; }

            var problems = ValidateBankData(b);
            int numeric = 0, choice = 0, source = 0;
            foreach (var q in b.questions)
            {
                if (q.kind == "numeric") numeric++;
                else if (q.kind == "choice") choice++;
                else if (q.kind == "source") source++;
            }

            if (problems.Count == 0)
                Debug.Log("[练习题自检] 通过：共 " + b.questions.Length + " 题（数值 " + numeric + " · 选择 " + choice + " · 源码 " + source + " · 工程 " + (b.questions.Length-numeric-choice-source) + "），结构与数值检查通过。");
            else
            {
                var sb = new StringBuilder("[练习题自检] 失败 " + problems.Count + " 项：\n");
                foreach (var p in problems) sb.AppendLine(" - " + p);
                Debug.LogError(sb.ToString());
            }
        }

        [MenuItem("Tools/Shader Learning/判分回归测试")]
        static void RunRegression() => Regression();
        public static string Regression()
        {
            var bank=LoadBank(out string error);
            if(error!=null)throw new Exception(error);
            var problems=ValidateBankData(bank);
            if(problems.Count!=0)throw new Exception(string.Join("\n",problems));
            void Check(bool ok,string reason){ if(!ok)throw new Exception(reason); }
            const string line="float sgn = input.tangentWS.w; // sign";
            Check(AnswerHitsLine(" input . tangentWS . w ",line),"空白");
            foreach(string invalid in new[]{"sgn","input.tangentWS.x","tangentWS","input.tangentWS","input.tangentWS.W","w"})
                Check(!AnswerHitsLine(invalid,line),"源码误判 "+invalid);
            var zero=new[]{0f};
            Check(Close(zero,new[]{.001f},.001f),"容差边界");
            foreach(float n in new[]{.00101f,float.NaN,float.PositiveInfinity})
                Check(!Close(zero,new[]{n},.001f),"非有限值或越界");
            Check(Compute(new QuizRecompute{op="normalize",a=new float[3]})==null,"零向量");
            var q=Array.Find(bank.questions,x=>x.id=="T0.3-E01");
            foreach(var t in new[]{Vector3.right,Vector3.left,Vector3.up,new Vector3(.6f,.8f,0)})
                Check(Accepts(q,ToArr(t),out _),"等价方向");
            foreach(var t in new[]{Vector3.zero,Vector3.forward,Vector3.right*2})
                Check(!Accepts(q,ToArr(t),out _),"错误切线");
            var cases=Array.Find(bank.questions,x=>x.id=="T1.3-E01");
            Check(Accepts(cases,Array.ConvertAll(cases.recompute.a,x=>Mathf.Clamp01(x)),out _),"等价钳制");
            Check(!Accepts(cases,Array.ConvertAll(cases.recompute.a,x=>Mathf.Abs(x)),out _),"错误背光");
            var test=new Entry{rule=JsonUtility.ToJson(q),id=q.id,version=q.version,fields=new[]{"0","1","0"}};
            var reloaded=JsonUtility.FromJson<Entry>(JsonUtility.ToJson(test));
            Check(reloaded.rule==test.rule && reloaded.fields[1]=="1","跨会话记录");
            // 用独立临时文件模拟另一会话读回，旧题条件改变时拒绝复用。
            var window=CreateInstance<LearningQuizWindow>();
            string scratch=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
            try
            {
                window.storage=scratch;
                Check(window.ReadHistory(),"临时文件初始化");
                window.SaveState(q,new QState{fields=test.fields,verdict=1});
                window.SaveState(cases,new QState{fields=new[]{"1","0.5","0"},verdict=1});
                Check(window.ReadHistory(),"跨会话重新读取");
                var restored=new QState();
                window.LoadState(q,restored);
                Check(restored.verdict==1 && restored.fields[1]=="1","实际文件读回");
                var changed=JsonUtility.FromJson<QuizQuestion>(test.rule);
                changed.prompt+=" changed";
                var replay=new QState();
                window.LoadState(changed,replay);
                Check(replay.verdict==0 && window.cardProblems.Count>0,"同版改题保护");
            }
            finally
            {
                DestroyImmediate(window);
                if(File.Exists(scratch))File.Delete(scratch);
                if(File.Exists(scratch+".tmp"))File.Delete(scratch+".tmp");
            }
            ShaderLearningDebugger.TestComparison();
            string result="通过 · "+bank.questions.Length+" 题自检、源码、容差、退化、多解、读档与首次偏差";
            Debug.Log(result);
            return result;
        }

        // ─────────────────────────────── 加载 ───────────────────────────────

        void OnEnable()
        {
            if (bank == null) Reload();
        }

        public void Reload()
        {
            string err;
            bank = LoadBank(out err);
            loadError = err;
            cardProblems.Clear();
            state.Clear();

            if (bank == null) return;

            storage=ResultsPath;
            if (!ReadHistory()) return;
            cardProblems.AddRange(ValidateBankData(bank));
            foreach (var q in bank.questions)
            {
                if (q == null || string.IsNullOrWhiteSpace(q.id) || (q.kind=="choice" && q.options==null)) { loadError = "题卡缺少 ID，暂停判定。"; return; }
                var s = new QState { choice = -1 };
                LoadState(q, s);
                state[q.id] = s;
            }
        }

        static QuizBank LoadBank(out string error)
        {
            error = null;
            if (!File.Exists(QuizPath)) { error = "找不到题库：" + QuizPath; return null; }
            try
            {
                var json = File.ReadAllText(QuizPath, Encoding.UTF8);
                var b = JsonUtility.FromJson<QuizBank>(json);
                if (b == null || b.questions == null || b.questions.Length == 0)
                {
                    error = "题库是空的或格式不对（需要一个根对象，含 questions 数组）。";
                    return null;
                }
                return b;
            }
            catch (Exception e)
            {
                error = "题库解析失败：" + e.Message;
                return null;
            }
        }

        /// <summary>用 recompute 独立重算每道数值题，与 answer 比对。返回问题清单（空 = 题卡可信）。</summary>
        static List<string> ValidateBankData(QuizBank b)
        {
            var problems = new List<string>();
            if (b == null || b.questions == null) return problems;

            var ids = new HashSet<string>();
            foreach (var q in b.questions)
            {
                if (q == null || string.IsNullOrWhiteSpace(q.id) || !ids.Add(q.id) || q.version <= 0)
                { problems.Add("题卡缺失、ID 重复或没有版本"); continue; }
                if (Measured(q))
                {
                    if (q.recompute == null || !Finite(q.tolerance) || q.tolerance<=0 ||
                        (q.format!="scalar" && q.format!="vec3"))
                    { problems.Add(q.id+" 计算条件或容差无效"); continue; }
                    if (q.recompute.op=="unit_tangent")
                    {
                        if(q.kind!="engineering" || q.format!="vec3" || !Vector(q.recompute.a) ||
                           ToVec(q.recompute.a).sqrMagnitude<=1e-10f) problems.Add(q.id+" 法线无效");
                        continue;
                    }
                    var got = Compute(q.recompute);
                    if (got == null || got.Length!=(q.format=="scalar"?1:3))
                    { problems.Add(q.id+" 计算无定义、数据形状或算子无效"); continue; }
                    if (!Close(got, q.answer, q.tolerance))
                        problems.Add(q.id + "：重算得 " + Fmt(got) + "，但 answer 写的是 " + Fmt(q.answer));
                }
                else if (q.kind == "choice")
                {
                    if (q.options == null || q.options.Length == 0) problems.Add(q.id + "：没有 options");
                    else if (q.answerIndex < 0 || q.answerIndex >= q.options.Length)
                        problems.Add(q.id + "：answerIndex(" + q.answerIndex + ") 越界");
                }
                else if (q.kind == "source")
                {
                    string line; int lineNo;
                    string err = FindSourceLine(q, out line, out lineNo);
                    if (err != null) problems.Add(q.id + "：" + err);
                    else if (!AnswerHitsLine(q.answerText, line))
                        problems.Add(q.id + "：参考答案「" + q.answerText + "」没出现在源码第 " + lineNo + " 行：" + line.Trim());
                }
                else
                {
                    problems.Add(q.id + "：未知 kind「" + q.kind + "」");
                }
            }
            return problems;
        }

        // ─────────────────────────────── 判分核心（静态，可被外部调用） ───────────────────────────────

        static Vector3 ToVec(float[] a) => new Vector3(a[0],a[1],a[2]);
        static float[] ToArr(Vector3 v) => new[]{v.x,v.y,v.z};
        static string Fmt(float[] a) => a==null?"空":string.Join(", ", Array.ConvertAll(a,x=>x.ToString("G6",CultureInfo.InvariantCulture)));

        static bool Measured(QuizQuestion q) => q.kind=="numeric" || q.kind=="engineering";
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static bool Vector(float[] values) => values!=null && values.Length==3 && Array.TrueForAll(values,Finite);

        public static float[] Compute(QuizRecompute r)
        {
            if (r==null || !Vector(r.a)) return null;
            Vector3 a=ToVec(r.a);
            if (r.op=="normalize") return a.sqrMagnitude>1e-10f ? ToArr(a.normalized) : null;
            if (r.op=="lambert3") return Array.ConvertAll(r.a,x=>Mathf.Max(0,x));
            if (!Vector(r.b)) return null;
            Vector3 b=ToVec(r.b), c=Vector3.Cross(a,b);
            switch (r.op)
            {
                case "cross": return ToArr(c);
                case "dot": return new[]{Vector3.Dot(a,b)};
                case "length_cross": return new[]{c.magnitude};
                case "normalize_cross": return c.sqrMagnitude>1e-10f ? ToArr(c.normalized) : null;
                case "rotate_z": return ToArr(Quaternion.AngleAxis(b.x,Vector3.forward)*a);
                default: return null;
            }
        }

        public static bool Close(float[] a, float[] b, float tol)
        {
            if (a==null || b==null || a.Length==0 || a.Length!=b.Length || !Finite(tol) || tol<0) return false;
            for(int i=0;i<a.Length;i++)
                if(!Finite(a[i]) || !Finite(b[i]) || Mathf.Abs(a[i]-b[i])>tol) return false;
            return true;
        }

        public static bool Accepts(QuizQuestion q, float[] actual, out string detail)
        {
            detail="";
            if(q.recompute.op=="unit_tangent")
            {
                if(!Vector(actual)||!Vector(q.recompute.a)) return false;
                Vector3 t=ToVec(actual), n=ToVec(q.recompute.a).normalized;
                float dot=Vector3.Dot(t,n);
                detail=$"|T| = {t.magnitude:G6}，N·T = {dot:G6}。先检查长度，再检查垂直关系。";
                return n!=Vector3.zero && Close(new[]{t.magnitude,dot},new[]{1f,0f},q.tolerance);
            }
            if(Close(actual,q.answer,q.tolerance))return true;
            for(int i=0;i<actual.Length;i++)
                if(!Finite(actual[i]) || Mathf.Abs(actual[i]-q.answer[i])>q.tolerance)
                { detail=$"前 {i} 项在容差内。第 {i+1} 项首次偏离，实际 {actual[i]:G6}，参考 {q.answer[i]:G6}。";break; }
            return false;
        }

        // 本题要求抄录成员链。仅忽略点号两侧的空白，拒绝短子串、注释和拼接表达式。
        public static bool AnswerHitsLine(string answer, string line)
        {
            if(string.IsNullOrWhiteSpace(answer)||string.IsNullOrEmpty(line))return false;
            int start=line.IndexOf('='), end=line.IndexOf(';');
            if(start<0 || end<=start)return false;
            string rhs=line.Substring(start+1,end-start-1);
            return Member(answer)==Member(rhs) && Member(rhs)!=null;
        }

        static string Member(string input)
        {
            var path=input.Trim().Split('.');
            if(path.Length<2)return null;
            for(int i=0;i<path.Length;i++)
            {
                path[i]=path[i].Trim();
                if(!System.Text.RegularExpressions.Regex.IsMatch(path[i],@"^[a-zA-Z_][a-zA-Z_0-9]*$"))return null;
            }
            return string.Join(".",path);
        }

        /// <summary>source 题：在工程文件里找那一行。返回 null 表示成功，否则返回错误说明。</summary>
        public static string FindSourceLine(QuizQuestion q, out string line, out int lineNo)
        {
            line = null; lineNo = -1;
            if (string.IsNullOrEmpty(q.sourceFile)) return "没有 sourceFile";
            var full = Path.Combine(ProjectRoot, q.sourceFile.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) return "找不到文件 " + q.sourceFile;

            var lines = File.ReadAllLines(full, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                if (!string.IsNullOrEmpty(q.sourcePattern) && lines[i].Contains(q.sourcePattern))
                {
                    line = lines[i]; lineNo = i + 1; return null;
                }
            }
            return "在 " + q.sourceFile + " 里找不到包含「" + q.sourcePattern + "」的行";
        }

        // ─────────────────────────────── 界面 ───────────────────────────────

        void OnGUI()
        {
            if (loadError != null)
            {
                EditorGUILayout.HelpBox(loadError, MessageType.Error);
                if (GUILayout.Button("重新读取")) Reload();
                return;
            }
            DrawHeader();
            if (bank == null) return;

            scroll = EditorGUILayout.BeginScrollView(scroll);
            string lastTask = null;
            foreach (var q in bank.questions)
            {
                if (q.task != lastTask)
                {
                    lastTask = q.task;
                    EditorGUILayout.Space(6);
                    EditorGUILayout.LabelField(q.task, EditorStyles.boldLabel);
                }
                QState s;
                if (!state.TryGetValue(q.id, out s)) { s = new QState { choice = -1 }; state[q.id] = s; }
                DrawQuestion(q, s);
                EditorGUILayout.Space(4);
            }
            EditorGUILayout.EndScrollView();
        }

        void DrawHeader()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("重新读题库", EditorStyles.toolbarButton, GUILayout.Width(90))) Reload();
            if (GUILayout.Button("保存草稿", EditorStyles.toolbarButton, GUILayout.Width(80))) SaveDraft();
            if (GUILayout.Button("清空作答", EditorStyles.toolbarButton, GUILayout.Width(80))) ClearAll();
            GUILayout.FlexibleSpace();
            if (bank != null)
            {
                int passCount = 0;
                foreach (var q in bank.questions)
                {
                    QState s;
                    if (state.TryGetValue(q.id, out s) && s.verdict == 1) passCount++;
                }
                GUILayout.Label("通过 " + passCount + " / " + bank.questions.Length, EditorStyles.miniLabel);
            }
            EditorGUILayout.EndHorizontal();

            if (loadError == null && bank != null)
            {
                if (cardProblems.Count == 0)
                {
                    EditorGUILayout.HelpBox("可选练习 · 数值已重算，源码已定位，选择题只检查选项结构。日常进度按学习段记录。", MessageType.Info);
                }
                else
                {
                    var sb = new StringBuilder("题卡自检失败 —— 这是题目/答案的问题，不是你答错：\n");
                    foreach (var p in cardProblems) sb.AppendLine("· " + p);
                    EditorGUILayout.HelpBox(sb.ToString(), MessageType.Error);
                }
            }
        }

        void DrawQuestion(QuizQuestion q, QState s)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            Color old = GUI.color;
            if (s.verdict == 1) GUI.color = new Color(0.55f, 0.95f, 0.55f);
            else if (s.verdict == 2) GUI.color = new Color(1f, 0.62f, 0.55f);
            EditorGUILayout.LabelField(q.id + "  " + q.title, EditorStyles.boldLabel);
            GUI.color = old;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("资料", EditorStyles.miniButton, GUILayout.Width(44))) RevealMaterial(q);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField(q.prompt, EditorStyles.wordWrappedLabel);
            GUILayout.Label("v"+q.version+(Measured(q)?" · 逐分量绝对误差 ≤ "+q.tolerance:""),EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();

            if (Measured(q))
            {
                EditorGUILayout.BeginHorizontal();
                if (q.format == "scalar")
                {
                    s.fields[0] = EditorGUILayout.TextField(s.fields[0], GUILayout.Width(140));
                    EditorGUILayout.LabelField("（填一个数）", EditorStyles.miniLabel);
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                        s.fields[i] = EditorGUILayout.TextField(s.fields[i], GUILayout.Width(70));
                    EditorGUILayout.LabelField("（依次填 x, y, z）", EditorStyles.miniLabel);
                }
                EditorGUILayout.EndHorizontal();
            }
            else if (q.kind == "choice")
            {
                for (int i = 0; i < q.options.Length; i++)
                {
                    bool picked = GUILayout.Toggle(s.choice == i, " " + Letter(i) + ". " + q.options[i], EditorStyles.radioButton);
                    if (picked && s.choice != i) { s.choice = i; s.verdict = 0; s.feedback = ""; }
                }
            }
            else if (q.kind == "source")
            {
                s.text = EditorGUILayout.TextField("你的答案", s.text ?? "");
            }

            EditorGUILayout.BeginHorizontal();
            if (EditorGUI.EndChangeCheck()) { s.verdict=0; s.feedback=""; }
            using (new EditorGUI.DisabledScope(cardProblems.Count!=0))
            if (GUILayout.Button("提交", GUILayout.Width(60))) Submit(q, s);
            if (GUILayout.Button(s.showHint ? "收起提示" : "看提示", EditorStyles.miniButton, GUILayout.Width(70))) s.showHint = !s.showHint;
            if (GUILayout.Button(s.showSolution ? "收起推导" : "看推导", EditorStyles.miniButton, GUILayout.Width(70))) s.showSolution = !s.showSolution;
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField(s.verdict == 1 ? "通过" : (s.verdict == 2 ? "再想想" : "—"),
                                       EditorStyles.miniLabel, GUILayout.Width(60));
            EditorGUILayout.EndHorizontal();

            if (s.showHint && !string.IsNullOrEmpty(q.hint))
                EditorGUILayout.HelpBox("提示：" + q.hint, MessageType.None);

            if (!string.IsNullOrEmpty(s.feedback))
                EditorGUILayout.HelpBox(s.feedback, s.verdict==2?MessageType.Warning:MessageType.Info);

            if (s.showSolution)
            {
                var sb = new StringBuilder();
                sb.AppendLine("参考答案：" + RefText(q));
                if (!string.IsNullOrEmpty(q.why)) sb.AppendLine("核对依据　" + q.why);
                if (!string.IsNullOrEmpty(q.solution)) sb.AppendLine(q.solution);
                if (!string.IsNullOrEmpty(q.material)) sb.AppendLine("出处：" + q.material);
                EditorGUILayout.HelpBox(sb.ToString(), MessageType.None);
                if (q.kind == "source")
                {
                    string line; int lineNo;
                    if (FindSourceLine(q, out line, out lineNo) == null)
                        EditorGUILayout.HelpBox("源码第 " + lineNo + " 行：" + line.Trim(), MessageType.Info);
                }
            }

            EditorGUILayout.EndVertical();
        }

        static string Letter(int i) { return ((char)('A' + i)).ToString(); }

        static string RefText(QuizQuestion q)
        {
            if (Measured(q)) return q.recompute.op=="unit_tangent" ? "长度为 1，点积为 0" : Fmt(q.answer);
            if (q.kind == "choice")
            {
                if (q.options == null || q.answerIndex < 0 || q.answerIndex >= q.options.Length) return "?";
                return Letter(q.answerIndex) + ". " + q.options[q.answerIndex];
            }
            return q.answerText;
        }

        // ─────────────────────────────── 提交与反馈 ───────────────────────────────

        void Submit(QuizQuestion q, QState s)
        {
            s.feedback = "";

            if (Measured(q))
            {
                int n = (q.format == "scalar") ? 1 : 3;
                var mine = new float[n];
                for(int i=0;i<n;i++)
                    if(!float.TryParse(s.fields[i],NumberStyles.Float,CultureInfo.InvariantCulture,out mine[i]) || !Finite(mine[i]))
                    {s.verdict=0;s.feedback="请填入有限数，使用小数点。未提交。";return;}
                if (Accepts(q,mine,out string detail))
                {
                    s.verdict = 1;
                    s.feedback = detail;
                }
                else
                {
                    s.verdict = 2;
                    s.feedback = detail;
                    if (q.traps != null)
                        foreach (var t in q.traps)
                            if (t != null && Close(mine, t.value, Mathf.Max(q.tolerance, 0.01f)))
                            { s.feedback += "\n这个错法很常见：" + t.why; break; }
                    if (!string.IsNullOrEmpty(q.hint)) s.feedback += "\n\n下一步　" + q.hint;
                }
            }
            else if (q.kind == "choice")
            {
                if (s.choice < 0 || s.choice >= q.options.Length) { s.verdict = 0; s.feedback = "先选一个再提交。"; return; }
                if (s.choice == q.answerIndex)
                {
                    s.verdict = 1;
                }
                else
                {
                    s.verdict = 2;
                    s.feedback = "你选的是 " + Letter(s.choice) + "。先保持其他条件不变。下一步　" + q.hint;
                    if (q.traps != null)
                        foreach (var t in q.traps)
                            if (t != null && t.choice == s.choice)
                            { s.feedback += "\n这个错法很常见：" + t.why; break; }
                }
            }
            else if (q.kind == "source")
            {
                string line; int lineNo;
                string err = FindSourceLine(q, out line, out lineNo);
                if (err != null)
                {
                    s.verdict = 0;
                    s.feedback = "源码定位失败（环境问题，不算你错）：" + err;
                }
                else
                {
                    if(!AnswerHitsLine(q.answerText,line))
                    {s.verdict=0;s.feedback="源码已变化，重新核验题卡。";return;}
                    if(string.IsNullOrWhiteSpace(s.text)){s.verdict=0;s.feedback="请先填写表达式。";return;}
                    bool ok=AnswerHitsLine(s.text,line);
                    s.verdict = ok ? 1 : 2;
                    s.feedback = ok
                        ? "源码第 " + lineNo + " 行：" + line.Trim()
                        : "请检查第 " + lineNo + " 行等号右侧的完整表达式，包括最后一个分量和大小写。";
                }
            }

            if(s.verdict!=0) SaveState(q, s);
        }

        void RevealMaterial(QuizQuestion q)
        {
            if (string.IsNullOrEmpty(q.material)) return;
            var rel = q.material.Split(' ')[0];
            var full = Path.Combine(ProjectRoot, "LEARNING", rel.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(full)) EditorUtility.RevealInFinder(full);
            else Debug.LogWarning("资料页不存在：" + full);
        }

        // ─────────────────────────────── 持久化 ───────────────────────────────

        [Serializable]
        class Entry
        {
            public string id, rule, verdict, savedAt, text, feedback;
            public string[] fields;
            public int version, choice;
        }
        [Serializable]
        class History
        {
            public int schemaVersion;
            public List<Entry> items=new List<Entry>();
        }
        History history;
        string original;
        string storage;
        bool ReadHistory()
        {
            try
            {
                original=File.Exists(storage)?File.ReadAllText(storage):null;
                history=original==null?new History{schemaVersion=2}:JsonUtility.FromJson<History>(original);
                if(history==null || history.items==null)throw new InvalidDataException("记录为空");
                if(history.schemaVersion==0)
                {
                    // 旧版只有判定标签，没有作答和题面，保留它们作为历史。
                    // 初次读取保留原始条目，只有主动保存时才落盘。
                    history.schemaVersion=2;
                }
                if(history.schemaVersion!=2)throw new InvalidDataException("不支持的记录版本");
                return true;
            }
            catch(Exception e){loadError="记录读取失败，保留原文件。"+e.Message;return false;}
        }
        void LoadState(QuizQuestion q,QState s)
        {
            var e=history.items.FindLast(x=>x.id==q.id && x.version==q.version);
            if(e==null)
            {
                for(int i=0;i<3;i++)
                {
                    string key=PrefRoot+q.id+"/n"+i;
                    if(EditorPrefs.HasKey(key))s.fields[i]=EditorPrefs.GetFloat(key).ToString("R",CultureInfo.InvariantCulture);
                }
                s.choice=EditorPrefs.GetInt(PrefRoot+q.id+"/choice",-1);
                s.text=EditorPrefs.GetString(PrefRoot+q.id+"/text","");
                return;
            }
            if(e.rule!=JsonUtility.ToJson(q))
            {cardProblems.Add(q.id+" 同版题面已改变，保留历史。请订正或升级题卡版本。");return;}
            if(e.fields!=null && e.fields.Length==3)s.fields=(string[])e.fields.Clone();
            s.choice=e.choice;s.text=e.text;s.feedback=e.feedback;
            s.verdict=e.verdict=="pass"?1:e.verdict=="fail"?2:0;
        }
        void SaveState(QuizQuestion q,QState s,bool flush=true)
        {
            history.items.Add(new Entry{
                id=q.id, version=q.version,rule=JsonUtility.ToJson(q),savedAt=DateTime.UtcNow.ToString("O"),
                text=s.text,fields=(string[])s.fields.Clone(),choice=s.choice,feedback=s.feedback,
                verdict=s.verdict==1?"pass":s.verdict==2?"fail":"todo"
            });
            if(flush)SaveResults();
        }
        void SaveDraft()
        {
            if(cardProblems.Count!=0)return;
            foreach(var q in bank.questions)
                if(state[q.id].verdict==0)SaveState(q,state[q.id],false);
            SaveResults();
        }
        void ClearAll()
        {
            if(!EditorUtility.DisplayDialog("重新练习","清空当前显示的答案，保留历史记录。","继续","取消"))return;
            foreach(var q in bank.questions)SaveState(q,new QState(),false);
            SaveResults();
            Reload();
        }
        void SaveResults()
        {
            try
            {
                if((File.Exists(storage)?File.ReadAllText(storage):null)!=original)
                    throw new IOException("作答文件已在其他地方修改，重新读题库后再提交。");
                if(original!=null && !original.Contains("\"schemaVersion\"") && !File.Exists(storage+".v1"))
                    File.Copy(storage,storage+".v1");
                var json=JsonUtility.ToJson(history,true);
                File.WriteAllText(storage+".tmp",json,new UTF8Encoding(false));
                if(original!=null)File.Replace(storage+".tmp",storage,null);
                else File.Move(storage+".tmp",storage);
                original=json;
            }
            catch(Exception e){ShowNotification(new GUIContent("未保存 · "+e.Message));Debug.LogWarning(e.Message);}
        }
    }
}
