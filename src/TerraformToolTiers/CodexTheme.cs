using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Dark theme for the codex window. Three states: auto (follow Windows), dark, light.
    /// Original inline colours are remembered so "light" restores the vanilla look.
    /// </summary>
    public static class CodexTheme
    {
        public const string ThemeKey = "qol.codexTheme"; // 0 = auto, 1 = dark, 2 = light

        private static readonly Color WindowBg = new Color(0.17f, 0.13f, 0.21f, 1f);
        private static readonly Color PanelBg = new Color(0.23f, 0.18f, 0.28f, 1f);
        private static readonly Color CardBg = new Color(0.30f, 0.23f, 0.36f, 1f);
        private static readonly Color TextColor = new Color(0.96f, 0.92f, 0.85f, 1f);
        private static readonly Color AccentBg = new Color(0.56f, 0.25f, 0.34f, 1f);

        private static readonly Dictionary<VisualElement, (StyleColor bg, StyleColor color)> Saved =
            new Dictionary<VisualElement, (StyleColor, StyleColor)>();

        private static bool _applied;

        private static int Mode
        {
            get
            {
                try { return Mathf.Clamp(SettingsValues.GetInt(ThemeKey, 0), 0, 2); }
                catch { return 0; }
            }
        }

        private static bool WindowsDark()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("reg",
                    "query \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize\" /v AppsUseLightTheme")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var p = System.Diagnostics.Process.Start(psi);
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(1500);
                return output != null && output.Contains("0x0");
            }
            catch { }
            return false;
        }

        private static bool WantDark
        {
            get
            {
                int mode = Mode;
                if (mode == 1) return true;
                if (mode == 2) return false;
                return WindowsDark();
            }
        }

        public static void Tick()
        {
            try
            {
                bool found = false;
                foreach (var c in UnityEngine.Object.FindObjectsOfType<CodexUIController>())
                {
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    var doc = c.GetComponent<UIDocument>();
                    var root = doc != null ? doc.rootVisualElement : null;
                    if (root == null) continue;
                    var window = root.Q(className: "codex-window");
                    if (window == null) continue;
                    found = true;

                    if (WantDark) ApplyDark(root, window);
                    else Restore();
                    break;
                }
                if (!found && _applied) Restore();
            }
            catch (Exception e) { Bootstrap.FileLog("codex theme error: " + e.Message); }
        }

        private static void Remember(VisualElement e)
        {
            if (e == null || Saved.ContainsKey(e)) return;
            Saved[e] = (e.style.backgroundColor, e.style.color);
        }

        private static void SetBg(VisualElement e, Color c)
        {
            if (e == null) return;
            Remember(e);
            e.style.backgroundColor = c;
        }

        private static void SetColor(VisualElement e, Color c)
        {
            if (e == null) return;
            Remember(e);
            e.style.color = c;
        }

        private static void ApplyDark(VisualElement root, VisualElement window)
        {
            _applied = true;

            SetBg(root, WindowBg);
            SetBg(window, WindowBg);

            // kill any remaining full-screen white backdrop (document root / scrim)
            // the white frame comes from full-screen backdrops of other UI documents,
            // so sweep every open document while the codex is visible
            float rootW = root.resolvedStyle.width > 0 ? root.resolvedStyle.width : 1920f;
            float rootH = root.resolvedStyle.height > 0 ? root.resolvedStyle.height : 1080f;
            foreach (var doc in UnityEngine.Object.FindObjectsOfType<UIDocument>())
            {
                if (doc == null) continue;
                var r = doc.rootVisualElement;
                if (r == null) continue;
                if (r.resolvedStyle.width > 0) rootW = Mathf.Max(rootW, 0f);
                foreach (var e in r.Query<VisualElement>().ToList())
                {
                    if (e == null) continue;
                    var bg = e.resolvedStyle.backgroundColor;
                    if (bg.a < 0.5f) continue;
                    float lum = 0.2126f * bg.r + 0.7152f * bg.g + 0.0722f * bg.b;
                    if (lum < 0.72f) continue;
                    bool big = e.resolvedStyle.width >= rootW * 0.8f || e.resolvedStyle.height >= rootH * 0.8f;
                    if (big) SetBg(e, WindowBg);
                }
            }

            foreach (var e in window.Query<VisualElement>(className: "codex-pane").ToList()) SetBg(e, PanelBg);
            foreach (var e in window.Query<VisualElement>(className: "codex-window").ToList()) SetBg(e, WindowBg);
            foreach (var e in window.Query<ScrollView>(className: "codex-scroll").ToList()) SetBg(e, PanelBg);
            foreach (var e in window.Query<ScrollView>(className: "codex-content-scroll").ToList()) SetBg(e, PanelBg);
            foreach (var e in window.Query<VisualElement>(className: "codex-detail-icon").ToList()) SetBg(e, CardBg);

            foreach (var e in window.Query<Label>().ToList())
            {
                if (e.ClassListContains("main-tab-button")) continue;
                SetColor(e, TextColor);
            }

            foreach (var b in window.Query<Button>().ToList())
            {
                if (b.ClassListContains("main-tab-button"))
                    SetBg(b, b.ClassListContains("main-tab-button-active") ? AccentBg : CardBg);
                SetColor(b, TextColor);
            }

            foreach (var t in window.Query<TextElement>().ToList()) SetColor(t, TextColor);

            var search = window.Q<TextField>(className: "codex-search");
            if (search != null)
            {
                SetBg(search, CardBg);
                SetColor(search, TextColor);
            }
        }

        private static void Restore()
        {
            if (!_applied) return;
            foreach (var kv in Saved)
            {
                var e = kv.Key;
                if (e == null) continue;
                e.style.backgroundColor = kv.Value.bg;
                e.style.color = kv.Value.color;
            }
            Saved.Clear();
            _applied = false;
        }
    }
}
