// 切线探针 —— 把「切线到底由什么决定」从一句争论变成一次测量。
//
// 做法：不读任何贴图，只用网格自己的**顶点位置 + UV**，按 LearnOpenGL / Mikktspace 的公式
// 反解出每个三角形的 T（以及 B），再和网格里存的 mesh.tangents 比夹角。
//
//   E1 = ΔU1·T + ΔV1·B
//   E2 = ΔU2·T + ΔV2·B     →  T = (ΔV2·E1 − ΔV1·E2) / (ΔU1·ΔV2 − ΔU2·ΔV1)
//
// 如果平均夹角接近 0°，说明「Unity 存的切线确实来自 UV 参数化」——
// 于是「切线空间相对贴图坐标系」这句话成立，而不是「相对贴图内容」。
//
// 菜单：Tools ▸ Shader Learning ▸ 切线探针（选中带 MeshFilter 的物体后运行）

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ShaderLearning
{
    public static class TangentSpaceProbe
    {
        const float Eps = 1e-8f;

        [MenuItem("Tools/Shader Learning/切线探针", false, 22)]
        static void RunOnSelection()
        {
            var go = Selection.activeGameObject;
            if (go == null) { Debug.LogError("[切线探针] 先在 Hierarchy 里选中一个带 MeshFilter 的物体。"); return; }
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { Debug.LogError("[切线探针] " + go.name + " 上没有 MeshFilter / Mesh。"); return; }
            Run(go);
        }

        public static void Run(GameObject go)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogError("[切线探针] 没有网格。");
                return;
            }

            var mesh = mf.sharedMesh;
            var verts = mesh.vertices;
            var uvs = mesh.uv;
            var tangents = mesh.tangents;
            var normals = mesh.normals;
            var tris = mesh.triangles;

            if (uvs == null || uvs.Length != verts.Length)
            {
                Debug.LogError("[切线探针] " + mesh.name + " 没有 UV（或 UV 数量与顶点不符），无法反解切线。");
                return;
            }
            if (tangents == null || tangents.Length != verts.Length)
            {
                Debug.LogError("[切线探针] " + mesh.name + " 没有切线数据。去模型导入设置把 Tangents 设为 Calculate（或调用 Mesh.RecalculateTangents）。");
                return;
            }

            int triCount = tris.Length / 3;
            var angles = new List<float>(triCount);
            int degenerate = 0;      // UV 面积≈0，解不出 T
            int mismatch = 0;        // 夹角 > 45°，通常是 UV 接缝 / 镜像
            float maxAngle = 0f;
            int perpChecked = 0;
            float maxPerp = 0f;
            int wPos = 0, wNeg = 0;
            int formulaAgree = 0, formulaTotal = 0;

            for (int t = 0; t < triCount; t++)
            {
                int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];

                Vector3 p0 = verts[i0], p1 = verts[i1], p2 = verts[i2];
                Vector2 w0 = uvs[i0], w1 = uvs[i1], w2 = uvs[i2];

                Vector3 e1 = p1 - p0;
                Vector3 e2 = p2 - p0;
                Vector2 d1 = w1 - w0;
                Vector2 d2 = w2 - w0;

                float det = d1.x * d2.y - d2.x * d1.y;
                if (Mathf.Abs(det) < Eps) { degenerate++; continue; }
                float f = 1f / det;

                Vector3 T = (d2.y * e1 - d1.y * e2) * f;
                Vector3 B = (-d2.x * e1 + d1.x * e2) * f;
                if (T.sqrMagnitude < Eps) { degenerate++; continue; }
                T.Normalize();

                // 三角形自己的面法线，用于把顶点切线投到同一平面里比较（平滑网格上两者不完全共面）
                Vector3 faceN = Vector3.Cross(e1, e2);
                if (faceN.sqrMagnitude < Eps) { degenerate++; continue; }
                faceN.Normalize();

                // 顶点切线的平均（去掉与面法线平行的分量，避免平滑插值带来的偏差）
                Vector3 vT = Vector3.zero;
                int[] idx = { i0, i1, i2 };
                foreach (int vi in idx)
                {
                    Vector3 vt = new Vector3(tangents[vi].x, tangents[vi].y, tangents[vi].z);
                    vt -= faceN * Vector3.Dot(vt, faceN);
                    if (vt.sqrMagnitude > Eps) vT += vt.normalized;
                }
                if (vT.sqrMagnitude < Eps) { mismatch++; continue; }
                vT.Normalize();

                float ang = Vector3.Angle(T, vT);
                angles.Add(ang);
                if (ang > maxAngle) maxAngle = ang;
                if (ang > 45f) mismatch++;

                // 验证 URP 的写法：sgn * cross(N, T) 是否等于从 UV 反解出的 B
                // （sphere / 手工网格的 UV 常常 v 轴向下，此时 w = −1，两者仍然一致）
                Vector3 faceB = Vector3.Cross(faceN, T);
                float agreeSign = Vector3.Dot(faceB, B) >= 0f ? 1f : -1f;
                foreach (int vi in idx)
                {
                    float w = tangents[vi].w >= 0f ? 1f : -1f;
                    formulaTotal++;
                    if (Mathf.Approximately(w, agreeSign)) formulaAgree++;
                    if (w > 0f) wPos++; else wNeg++;
                }

                // 顶点切线应当垂直于法线
                foreach (int vi in idx)
                {
                    if (normals == null || normals.Length != verts.Length) break;
                    Vector3 vt = new Vector3(tangents[vi].x, tangents[vi].y, tangents[vi].z);
                    float p = Mathf.Abs(Vector3.Dot(vt, normals[vi]));
                    if (p > maxPerp) maxPerp = p;
                    perpChecked++;
                }
            }

            if (angles.Count == 0)
            {
                Debug.LogError("[切线探针] " + mesh.name + " 没有一个三角形能解出切线（UV 退化？）。");
                return;
            }

            angles.Sort();
            float mean = 0f;
            foreach (var a in angles) mean += a;
            mean /= angles.Count;
            float median = angles[angles.Count / 2];

            var sb = new StringBuilder();
            sb.AppendLine("[切线探针] 网格《" + mesh.name + "》  顶点 " + verts.Length + "  三角形 " + triCount);
            sb.AppendLine("  可解三角形     : " + angles.Count + "（UV 退化 " + degenerate + "）");
            sb.AppendLine("  与导入切线夹角 : 平均 " + F(mean) + "°  中位 " + F(median) + "°  最大 " + F(maxAngle) + "°");
            sb.AppendLine("  接缝/镜像(>45°): " + mismatch + " 个三角形，占 " + F(100f * mismatch / angles.Count) + "%");
            sb.AppendLine("  顶点T⊥顶点N    : " + (perpChecked > 0 ? ("max |dot(T,N)| = " + F(maxPerp)) : "无法线数据"));
            sb.AppendLine("  TANGENT.w 分布 : +1 有 " + wPos + " 个，−1 有 " + wNeg + " 个");
            sb.AppendLine("  验证 URP 公式  : sgn·cross(N,T) 与 UV 反解的 B 同向 " + formulaAgree + " / " + formulaTotal
                          + "（" + F(formulaTotal > 0 ? 100f * formulaAgree / formulaTotal : 0f) + "%）");
            sb.AppendLine();
            if (mean < 10f)
                sb.Append("  结论：切线确实由 UV 反解得到（平均夹角 " + F(mean) + "° 很小）。")
                  .Append("「切线空间相对贴图的坐标系(UV)」成立；它与贴图**内容**、相机都无关。");
            else
                sb.Append("  结论：平均夹角偏大（" + F(mean) + "°）。常见原因：网格切线经过手工修改/平滑平均、")
                  .Append("或导入时 Tangents 用了不同于 UV 的算法。此时请把本结果当成「这个网格的切线不是纯 UV 解」，不要当成公式错。");

            if (wNeg > wPos)
                sb.Append("\n  说明：这个网格所有顶点的 TANGENT.w 都是 −1 —— 它的 UV 里 v 轴方向与右手系相反。")
                  .Append("URP 的 `sgn * cross(N, T)` 里那个 sgn 就是干这个的：把顺序固定成 B = cross(N,T)，再用 w 翻回 UV 的真实方向。");

            Debug.Log(sb.ToString());

            // 留档：控制台会截断长消息，而且这份读数值得和资料页一起看
            try
            {
                var dir = System.IO.Path.Combine(Application.dataPath, "..", "LEARNING", "notes");
                System.IO.Directory.CreateDirectory(dir);
                var file = System.IO.Path.Combine(dir, "tangent-probe-last.txt");
                System.IO.File.WriteAllText(file,
                    "# 切线探针读数 · " + go.name + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" + sb,
                    new System.Text.UTF8Encoding(false));
                Debug.Log("[切线探针] 读数已写入 LEARNING/notes/tangent-probe-last.txt");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[切线探针] 写读数失败：" + e.Message);
            }
        }

        static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
    }
}
