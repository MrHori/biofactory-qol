using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Extras that live in the game's settings UI: cursor size and "use default cursor" toggle.
    /// All user-visible strings are ASCII escapes so the file encoding can never break them.
    /// </summary>
    public static class QoLSettings
    {
        public const string CursorSizeKey = "qol.cursorSize";
        public const string CursorDefaultKey = "qol.cursorDefault";

        private static Texture2D _master;
        private static Texture2D _original;
        private static Texture2D _current;
        private static bool _initTried;
        private static float _appliedSize = -1f;
        private static int _appliedDefault = -1;
        private static FieldInfo _bodyField;
        private static FieldInfo _tabField;

        private static bool IsRu
        {
            get
            {
                try
                {
                    var loc = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
                    var code = loc != null ? loc.Identifier.Code : "en";
                    return (code ?? "en").StartsWith("ru");
                }
                catch { return false; }
            }
        }

        public static void Tick()
        {
            EnsureInit();
            ApplyCursor();
            EnsureSettingsRows();
        }

        private static void EnsureInit()
        {
            if (_initTried) return;
            try
            {
                var cfg = Resources.Load<SoftwareCursorConfig>("SoftwareCursorConfig");
                if (cfg == null) return;
                var field = typeof(SoftwareCursorConfig).GetField("defaultCursor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null) { _initTried = true; return; }
                if (_original == null) _original = field.GetValue(cfg) as Texture2D;

                var path = System.IO.Path.Combine(Application.persistentDataPath, "cursor.png");
                if (!System.IO.File.Exists(path)) { _initTried = true; return; }
                var bytes = System.IO.File.ReadAllBytes(path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(bytes)) { _initTried = true; return; }
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                _master = tex;
                _initTried = true;
            }
            catch (Exception e)
            {
                Bootstrap.FileLog("cursor init error: " + e.Message);
                _initTried = true;
            }
        }

        private static Texture2D Scale(Texture2D src, float scale)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(src.width * scale));
            int h = Mathf.Max(8, Mathf.RoundToInt(src.height * scale));
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var srcPx = src.GetPixels32();
            var dstPx = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float sy = (y + 0.5f) * src.height / h - 0.5f;
                int y0 = Mathf.Clamp(Mathf.FloorToInt(sy), 0, src.height - 1);
                int y1 = Mathf.Clamp(y0 + 1, 0, src.height - 1);
                float fy = Mathf.Clamp01(sy - y0);
                for (int x = 0; x < w; x++)
                {
                    float sx = (x + 0.5f) * src.width / w - 0.5f;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(sx), 0, src.width - 1);
                    int x1 = Mathf.Clamp(x0 + 1, 0, src.width - 1);
                    float fx = Mathf.Clamp01(sx - x0);

                    var c00 = srcPx[y0 * src.width + x0];
                    var c10 = srcPx[y0 * src.width + x1];
                    var c01 = srcPx[y1 * src.width + x0];
                    var c11 = srcPx[y1 * src.width + x1];
                    dstPx[y * w + x] = new Color32(
                        (byte)((c00.r * (1 - fx) + c10.r * fx) * (1 - fy) + (c01.r * (1 - fx) + c11.r * fx) * fy),
                        (byte)((c00.g * (1 - fx) + c10.g * fx) * (1 - fy) + (c01.g * (1 - fx) + c11.g * fx) * fy),
                        (byte)((c00.b * (1 - fx) + c10.b * fx) * (1 - fy) + (c01.b * (1 - fx) + c11.b * fx) * fy),
                        (byte)((c00.a * (1 - fx) + c10.a * fx) * (1 - fy) + (c01.a * (1 - fx) + c11.a * fx) * fy));
                }
            }
            dst.SetPixels32(dstPx);
            dst.Apply();
            dst.filterMode = FilterMode.Bilinear;
            dst.wrapMode = TextureWrapMode.Clamp;
            return dst;
        }

        public static void ApplyCursor()
        {
            try
            {
                if (_original == null || _master == null) return;
                float size = Mathf.Clamp(SettingsValues.GetFloat(CursorSizeKey, 1f), 0.5f, 2f);
                int useDefault = SettingsValues.GetInt(CursorDefaultKey, 0);

                if (Mathf.Approximately(size, _appliedSize) && useDefault == _appliedDefault) return;
                _appliedSize = size;
                _appliedDefault = useDefault;

                var cfg = Resources.Load<SoftwareCursorConfig>("SoftwareCursorConfig");
                if (cfg == null) return;
                var field = typeof(SoftwareCursorConfig).GetField("defaultCursor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null) return;

                if (useDefault == 1)
                {
                    field.SetValue(cfg, _original);
                    _current = _original;
                }
                else
                {
                    if (Mathf.Approximately(size, 1f)) _current = _master;
                    else _current = Scale(_master, size);
                    field.SetValue(cfg, _current);
                }
                Bootstrap.FileLog("cursor: applied size=" + size + " default=" + useDefault);
            }
            catch (Exception e) { Bootstrap.FileLog("cursor apply error: " + e.Message); }
        }

        private static void EnsureSettingsRows()
        {
            try
            {
                foreach (var c in UnityEngine.Object.FindObjectsOfType<SettingsUIController>())
                {
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    if (_bodyField == null)
                        _bodyField = typeof(SettingsUIController).GetField("_body", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_tabField == null)
                        _tabField = typeof(SettingsUIController).GetField("_currentTab", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_bodyField == null || _tabField == null) return;

                    var body = _bodyField.GetValue(c) as ScrollView;
                    if (body == null) continue;
                    int tab = (int)_tabField.GetValue(c);
                    if (tab != 0) continue;

                    var container = body.contentContainer;
                    if (container == null) continue;
                    if (container.Q("qol-cursor-size") != null) continue;

                    string sizeLabel = IsRu ? "\u0420\u0430\u0437\u043c\u0435\u0440 \u043a\u0443\u0440\u0441\u043e\u0440\u0430" : "Cursor size";
                    string defaultLabel = IsRu ? "\u0421\u0442\u0430\u043d\u0434\u0430\u0440\u0442\u043d\u044b\u0439 \u043a\u0443\u0440\u0441\u043e\u0440" : "Default cursor";
                    string[] states = IsRu ? new[] { "\u041d\u0435\u0442", "\u0414\u0430" } : new[] { "Off", "On" };

                    var sizeRow = SettingsRowBuilder.CreateSlider(CursorSizeKey, sizeLabel, 0.5f, 2f, 1f, "x", null, true, false, 0.05f);
                    sizeRow.name = "qol-cursor-size";
                    var defaultRow = SettingsRowBuilder.CreateToggle(CursorDefaultKey, defaultLabel, states, 0);
                    defaultRow.name = "qol-cursor-default";
                    container.Add(sizeRow);
                    container.Add(defaultRow);
                    Bootstrap.FileLog("settings: cursor rows added (" + (IsRu ? "ru" : "en") + ")");
                }
            }
            catch (Exception e) { Bootstrap.FileLog("settings rows error: " + e.Message); }
        }
    }
}
