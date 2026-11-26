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
        public string[] mustContain;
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
        const string PrefRoot = "ShaderLearningQuiz/";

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
            public float[] nums = new float[3];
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
                Debug.Log("[练习题自检] 通过：共 " + b.questions.Length + " 题（数值 " + numeric + " · 选择 " + choice + " · 源码 " + source + "），所有答案均可独立重算/可溯源。");
            else
            {
                var sb = new StringBuilder("[练习题自检] 失败 " + problems.Count + " 项：\n");
                foreach (var p in problems) sb.AppendLine(" - " + p);
                Debug.LogError(sb.ToString());
            }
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

            foreach (var q in bank.questions)
            {
                var s = new QState { choice = -1 };
                LoadState(q, s);
                state[q.id] = s;
            }
            cardProblems.AddRange(ValidateBankData(bank));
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

            foreach (var q in b.questions)
            {
                if (q.kind == "numeric")
                {
                    if (q.recompute == null) { problems.Add(q.id + "：数值题缺少 recompute，无法自检"); continue; }
                    var got = Compute(q.recompute);
                    if (got == null) { problems.Add(q.id + "：recompute.op 不认识（" + q.recompute.op + "）"); continue; }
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

        public static float[] Compute(QuizRecompute r)
        {
            if (r == null) return null;
            var a = ToVec(r.a);
            var b = ToVec(r.b);
            switch (r.op)
            {
                case "cross":           return ToArr(Vector3.Cross(a, b));
                case "dot":             return new[] { Vector3.Dot(a, b) };
                case "length_cross":    return new[] { Vector3.Cross(a, b).magnitude };
                case "normalize_cross": return ToArr(Vector3.Cross(a, b).normalized);
                case "normalize":       return ToArr(a.normalized);
                default:                return null;
            }
        }

        public static bool Close(float[] a, float[] b, float tol)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            if (tol <= 0f) tol = 0.001f;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i] - b[i]) > tol) return false;
            return true;
        }

        /// <summary>规整成小写去空格，让「tangentWS 的 w」这类中文夹写也能匹配上。</summary>
        static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s.ToLowerInvariant())
                if (!char.IsWhiteSpace(c)) sb.Append(c);
            return sb.ToString();
        }

        public static bool AnswerHitsLine(string answer, string line)
        {
            if (string.IsNullOrEmpty(answer) || string.IsNullOrEmpty(line)) return false;
            return Norm(line).Contains(Norm(answer));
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
            DrawHeader();
            if (loadError != null) { EditorGUILayout.HelpBox(loadError, MessageType.Error); return; }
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
            if (GUILayout.Button("保存进度", EditorStyles.toolbarButton, GUILayout.Width(80))) SaveResults();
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
                    EditorGUILayout.HelpBox("题卡自检通过：所有数值题的答案都能被独立重算出来，源码题的答案能在工程文件里找到。答错就是答错。", MessageType.Info);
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

            if (q.kind == "numeric")
            {
                EditorGUILayout.BeginHorizontal();
                if (q.format == "scalar")
                {
                    s.nums[0] = EditorGUILayout.FloatField(s.nums[0], GUILayout.Width(140));
                    EditorGUILayout.LabelField("（填一个数）", EditorStyles.miniLabel);
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                        s.nums[i] = EditorGUILayout.FloatField(s.nums[i], GUILayout.Width(70));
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
            if (GUILayout.Button("提交", GUILayout.Width(60))) Submit(q, s);
            if (GUILayout.Button(s.showHint ? "收起提示" : "看提示", EditorStyles.miniButton, GUILayout.Width(70))) s.showHint = !s.showHint;
            if (GUILayout.Button(s.showSolution ? "收起推导" : "看推导", EditorStyles.miniButton, GUILayout.Width(70))) s.showSolution = !s.showSolution;
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField(s.verdict == 1 ? "通过" : (s.verdict == 2 ? "再想想" : "—"),
                                       EditorStyles.miniLabel, GUILayout.Width(60));
            EditorGUILayout.EndHorizontal();

            if (s.showHint && !string.IsNullOrEmpty(q.hint))
                EditorGUILayout.HelpBox("提示：" + q.hint, MessageType.None);

            if (s.verdict == 2 && !string.IsNullOrEmpty(s.feedback))
                EditorGUILayout.HelpBox(s.feedback, MessageType.Warning);

            if (s.showSolution)
            {
                var sb = new StringBuilder();
                sb.AppendLine("参考答案：" + RefText(q));
                if (!string.IsNullOrEmpty(q.why)) sb.AppendLine("为什么唯一：" + q.why);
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
            if (q.kind == "numeric") return Fmt(q.answer);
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

            if (q.kind == "numeric")
            {
                int n = (q.format == "scalar") ? 1 : 3;
                var mine = new float[n];
                Array.Copy(s.nums, mine, n);
                if (Close(mine, q.answer, q.tolerance))
                {
                    s.verdict = 1;
                }
                else
                {
                    s.verdict = 2;
                    s.feedback = "你填的是 " + Fmt(mine) + "。";
                    if (q.traps != null)
                        foreach (var t in q.traps)
                            if (t != null && Close(mine, t.value, Mathf.Max(q.tolerance, 0.01f)))
                            { s.feedback += "\n这个错法很常见：" + t.why; break; }
                    if (!string.IsNullOrEmpty(q.hint)) s.feedback += "\n\n提示：" + q.hint;
                }
            }
            else if (q.kind == "choice")
            {
                if (s.choice < 0) { s.verdict = 0; s.feedback = "先选一个再提交。"; return; }
                if (s.choice == q.answerIndex)
                {
                    s.verdict = 1;
                }
                else
                {
                    s.verdict = 2;
                    s.feedback = "你选的是 " + Letter(s.choice) + "。";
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
                    string normMine = Norm(s.text);
                    bool ok = normMine.Length > 0;
                    if (ok && q.mustContain != null)
                        foreach (var token in q.mustContain)
                            if (!normMine.Contains(Norm(token))) { ok = false; break; }
                    // 退路：他写的东西确实是源码那一行的子串，也算对（允许更长的表达式写法）
                    if (!ok && normMine.Length >= 3 && Norm(line).Contains(normMine)) ok = true;

                    s.verdict = ok ? 1 : 2;
                    s.feedback = ok
                        ? "源码第 " + lineNo + " 行：" + line.Trim()
                        : "没对上。源码里确实有那一行（第 " + lineNo + " 行），它包含的表达式不止这一个，再仔细看。";
                }
            }

            SaveState(q, s);
            SaveResults();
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

        void LoadState(QuizQuestion q, QState s)
        {
            for (int i = 0; i < 3; i++)
                s.nums[i] = EditorPrefs.GetFloat(PrefRoot + q.id + "/n" + i, 0f);
            s.choice = EditorPrefs.GetInt(PrefRoot + q.id + "/choice", -1);
            s.text = EditorPrefs.GetString(PrefRoot + q.id + "/text", "");
            s.verdict = EditorPrefs.GetInt(PrefRoot + q.id + "/verdict", 0);
        }

        void SaveState(QuizQuestion q, QState s)
        {
            for (int i = 0; i < 3; i++) EditorPrefs.SetFloat(PrefRoot + q.id + "/n" + i, s.nums[i]);
            EditorPrefs.SetInt(PrefRoot + q.id + "/choice", s.choice);
            EditorPrefs.SetString(PrefRoot + q.id + "/text", s.text ?? "");
            EditorPrefs.SetInt(PrefRoot + q.id + "/verdict", s.verdict);
        }

        void ClearAll()
        {
            if (!EditorUtility.DisplayDialog("清空作答", "把本题库所有作答记录清掉？", "清空", "取消")) return;
            foreach (var q in bank.questions)
            {
                for (int i = 0; i < 3; i++) EditorPrefs.DeleteKey(PrefRoot + q.id + "/n" + i);
                EditorPrefs.DeleteKey(PrefRoot + q.id + "/choice");
                EditorPrefs.DeleteKey(PrefRoot + q.id + "/text");
                EditorPrefs.DeleteKey(PrefRoot + q.id + "/verdict");
            }
            Reload();
        }

        void SaveResults()
        {
            if (bank == null) return;
            var sb = new StringBuilder();
            int passCount = 0;
            sb.Append("{\n");
            sb.Append("  \"savedAt\": \"").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("\",\n");
            sb.Append("  \"items\": [\n");
            for (int i = 0; i < bank.questions.Length; i++)
            {
                var q = bank.questions[i];
                QState s;
                state.TryGetValue(q.id, out s);
                int v = s == null ? 0 : s.verdict;
                if (v == 1) passCount++;
                sb.Append("    { \"id\": \"").Append(q.id)
                  .Append("\", \"task\": \"").Append(q.task)
                  .Append("\", \"verdict\": \"").Append(v == 1 ? "pass" : (v == 2 ? "fail" : "todo"))
                  .Append("\" }");
                if (i < bank.questions.Length - 1) sb.Append(",");
                sb.Append("\n");
            }
            sb.Append("  ],\n");
            sb.Append("  \"pass\": ").Append(passCount).Append(",\n");
            sb.Append("  \"total\": ").Append(bank.questions.Length).Append("\n}\n");

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ResultsPath));
                File.WriteAllText(ResultsPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.LogWarning("写 results.json 失败：" + e.Message);
            }
        }

        // ─────────────────────────────── 工具 ───────────────────────────────

        static Vector3 ToVec(float[] v)
        {
            if (v == null) return Vector3.zero;
            return new Vector3(v.Length > 0 ? v[0] : 0f, v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f);
        }

        static float[] ToArr(Vector3 v) { return new[] { v.x, v.y, v.z }; }

        static string Fmt(float[] a)
        {
            if (a == null) return "(空)";
            var sb = new StringBuilder("(");
            for (int i = 0; i < a.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(a[i].ToString("0.####", CultureInfo.InvariantCulture));
            }
            if (a.Length > 1) sb.Append(")");
            return sb.ToString();
        }
    }
}
