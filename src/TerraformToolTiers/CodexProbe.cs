using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// One-shot diagnostic: dumps USS classes of the codex window so the dark theme
    /// can target real elements. Writes to TerraformTiers.log.
    /// </summary>
    public static class CodexProbe
    {
        private static bool _dumped;

        public static void Tick()
        {
            if (_dumped) return;
            try
            {
                foreach (var c in UnityEngine.Object.FindObjectsOfType<CodexUIController>())
                {
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    var doc = c.GetComponent<UIDocument>();
                    var root = doc != null ? doc.rootVisualElement : null;
                    if (root == null) continue;

                    var sb = new StringBuilder();
                    sb.AppendLine("codex root: name=" + root.name + " classes=" + Join(root));
                    int count = 0;
                    Walk(root, sb, ref count, 0);
                    Bootstrap.FileLog(sb.ToString());
                    _dumped = true;
                    return;
                }
            }
            catch (Exception e) { Bootstrap.FileLog("codex probe error: " + e.Message); }
        }

        private static void Walk(VisualElement e, StringBuilder sb, ref int count, int depth)
        {
            if (e == null || count > 260 || depth > 9) return;
            count++;
            var cls = Join(e);
            if (!string.IsNullOrEmpty(cls) || !string.IsNullOrEmpty(e.name))
                sb.AppendLine(new string(' ', depth * 2) + e.name + " | " + e.GetType().Name + " | " + cls);
            foreach (var child in e.Children())
                Walk(child, sb, ref count, depth + 1);
        }

        private static string Join(VisualElement e)
        {
            var list = new List<string>();
            foreach (var c in e.GetClasses()) list.Add(c);
            return string.Join(",", list.ToArray());
        }
    }
}
