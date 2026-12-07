using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Cursor settings inside the game's Settings -> General tab:
    /// size slider + numeric input, "use default cursor" toggle and "pick image" button.
    /// All user-visible strings are ASCII escapes so file encoding can never break them.
    /// </summary>
    public static class QoLSettings
    {
        public const string CursorSizeKey = "qol.cursorSize";
        public const string CursorDefaultKey = "qol.cursorDefault";
        public const string CursorCustomKey = "qol.cursorCustom";

        public const float MinSize = 0.25f;
        public const float MaxSize = 4f;

        private static Texture2D _master;
        private static Texture2D _original;
        private static Texture2D _custom;
        private static DateTime _customStamp;
        private static bool _initTried;
        private static float _appliedSize = -1f;
        private static int _appliedDefault = -1;
        private static int _appliedCustom = -1;
        private static FieldInfo _bodyField;
        private static FieldInfo _tabField;
        private static string _customPath;
        private static int _cycle = -1;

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

        private static string CustomPath
        {
            get
            {
                if (_customPath == null)
                    _customPath = System.IO.Path.Combine(Application.persistentDataPath, "cursor_custom.png");
                return _customPath;
            }
        }

        private static float _forceCursorUntil = 180f;
        private static float _nextForce;

        public static void Tick()
        {
            // Re-apply the cursor while the game boots, but at most twice a second:
            // doing it every frame flooded TerraformTiers.log with thousands of lines.
            if (Time.unscaledTime < _forceCursorUntil && Time.unscaledTime >= _nextForce)
            {
                _nextForce = Time.unscaledTime + 0.5f;
                _appliedSize = -1f;
            }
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
                var tex = LoadTexture(System.IO.File.ReadAllBytes(path));
                if (tex == null) { _initTried = true; return; }
                _master = tex;
                _initTried = true;
            }
            catch (Exception e)
            {
                Bootstrap.FileLog("cursor init error: " + e.Message);
                _initTried = true;
            }
        }

        private static Texture2D LoadTexture(byte[] bytes)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) return null;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        private static Texture2D CustomTexture()
        {
            try
            {
                if (!System.IO.File.Exists(CustomPath)) return null;
                var stamp = System.IO.File.GetLastWriteTimeUtc(CustomPath);
                if (_custom != null && stamp == _customStamp) return _custom;
                var tex = LoadTexture(System.IO.File.ReadAllBytes(CustomPath));
                if (tex == null) return null;
                _custom = tex;
                _customStamp = stamp;
                return _custom;
            }
            catch { return null; }
        }

        private static Texture2D Resize(Texture2D src, int targetHeight, float maxScale)
        {
            int h = Mathf.Max(4, targetHeight);
            int w = Mathf.Max(4, Mathf.RoundToInt(src.width * (float)h / src.height));
            if (w > 4096) { w = 4096; h = Mathf.Max(4, Mathf.RoundToInt(src.height * (float)w / src.width)); }
            if (w == src.width && h == src.height) return src;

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
                float size = Mathf.Clamp(SettingsValues.GetFloat(CursorSizeKey, 1f), MinSize, MaxSize);
                int useDefault = SettingsValues.GetInt(CursorDefaultKey, 0);
                int useCustom = SettingsValues.GetInt(CursorCustomKey, 0);

                if (Mathf.Approximately(size, _appliedSize) && useDefault == _appliedDefault && useCustom == _appliedCustom) return;
                _appliedSize = size;
                _appliedDefault = useDefault;
                _appliedCustom = useCustom;

                var cfg = Resources.Load<SoftwareCursorConfig>("SoftwareCursorConfig");
                if (cfg == null) return;
                var field = typeof(SoftwareCursorConfig).GetField("defaultCursor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null) return;

                if (useDefault == 1)
                {
                    field.SetValue(cfg, _original);
                    Bootstrap.FileLog("cursor: default (vanilla)");
                    return;
                }

                Texture2D source = useCustom == 1 ? CustomTexture() : null;
                if (source == null) source = _master;

                int targetHeight = Mathf.RoundToInt(32f * size);
                var tex = Resize(source, targetHeight, size);
                field.SetValue(cfg, tex);
                Bootstrap.FileLog("cursor: applied size=" + size + " custom=" + (source != _master) + " tex=" + tex.width + "x" + tex.height);
            }
            catch (Exception e) { Bootstrap.FileLog("cursor apply error: " + e.Message); }
        }

        // ---------------- settings rows ----------------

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
                    if ((int)_tabField.GetValue(c) != 0) continue;

                    var container = body.contentContainer;
                    if (container == null) continue;
                    if (container.Q("qol-cursor-size") != null) continue;

                    container.Add(BuildCursorSizeRow());
                    container.Add(BuildCursorPickRow());
                    container.Add(SettingsRowBuilder.CreateToggle(
                        CursorDefaultKey,
                        IsRu ? "\u0421\u0442\u0430\u043d\u0434\u0430\u0440\u0442\u043d\u044b\u0439 \u043a\u0443\u0440\u0441\u043e\u0440" : "Default cursor",
                        IsRu ? new[] { "\u041d\u0435\u0442", "\u0414\u0430" } : new[] { "Off", "On" },
                        0));
                    container.Add(SettingsRowBuilder.CreateToggle(
                        CodexTheme.ThemeKey,
                        IsRu ? "\u0422\u0435\u043c\u0430 \u043a\u043e\u0434\u0435\u043a\u0441\u0430" : "Codex theme",
                        IsRu ? new[] { "\u0410\u0432\u0442\u043e", "\u0422\u0451\u043c\u043d\u0430\u044f", "\u0421\u0432\u0435\u0442\u043b\u0430\u044f" } : new[] { "Auto", "Dark", "Light" },
                        0));
                    container.Add(SettingsRowBuilder.CreateToggle(
                        CodexHidden.Key,
                        IsRu ? "\u0421\u043a\u0440\u044b\u0442\u044b\u0435 \u0440\u0435\u0446\u0435\u043f\u0442\u044b \u0432 \u043a\u043e\u0434\u0435\u043a\u0441\u0435" : "Hidden codex recipes",
                        IsRu ? new[] { "\u041d\u0435\u0442", "\u0414\u0430" } : new[] { "Off", "On" },
                        0));
                    Bootstrap.FileLog("settings: cursor rows added (" + (IsRu ? "ru" : "en") + ")");
                }
            }
            catch (Exception e) { Bootstrap.FileLog("settings rows error: " + e.Message); }
        }

        private static VisualElement BuildCursorSizeRow()
        {
            string label = IsRu ? "\u0420\u0430\u0437\u043c\u0435\u0440 \u043a\u0443\u0440\u0441\u043e\u0440\u0430" : "Cursor size";

            var row = SettingsRowBuilder.CreateSlider(CursorSizeKey, label, MinSize, MaxSize, 1f, "x", null, true, false, 0.05f);
            row.name = "qol-cursor-size";

            var slider = row.Q<Slider>();
            if (slider == null) return row;

            var caption = row.Q<Label>();
            if (caption != null)
            {
                caption.style.minWidth = 190;
                caption.style.flexGrow = 0;
                caption.style.whiteSpace = WhiteSpace.Normal;
            }
            slider.style.minWidth = 110;
            foreach (var readout in row.Query<Label>(className: "settings-slider-value").ToList())
                if (readout != null) readout.style.display = DisplayStyle.None;

            var input = new TextField { value = FormatSize(slider.value) };
            input.name = "qol-cursor-size-input";
            input.style.width = 70;
            input.style.marginLeft = 6;
            input.style.unityTextAlign = TextAnchor.MiddleCenter;

            Action<float> apply = v =>
            {
                float clamped = Mathf.Clamp(Mathf.Round(v * 100f) / 100f, MinSize, MaxSize);
                SettingsValues.SetFloat(CursorSizeKey, clamped);
                slider.SetValueWithoutNotify(clamped);
                input.SetValueWithoutNotify(FormatSize(clamped));
                ApplyCursor();
            };

            slider.RegisterValueChangedCallback(evt =>
            {
                input.SetValueWithoutNotify(FormatSize(evt.newValue));
                ApplyCursor();
            });

            Action commit = () =>
            {
                float v;
                var text = (input.value ?? string.Empty).Replace(',', '.').Replace("x", "").Replace("\u00d7", "").Trim();
                if (float.TryParse(text, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out v))
                    apply(v);
                else
                    input.SetValueWithoutNotify(FormatSize(SettingsValues.GetFloat(CursorSizeKey, 1f)));
            };

            input.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    commit();
                    e.StopPropagation();
                }
            });
            input.RegisterCallback<FocusOutEvent>(_ => commit());

            var group = slider.parent;
            if (group != null) group.Add(input);
            else row.Add(input);
            return row;
        }

        private static string FormatSize(float v)
        {
            return v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static VisualElement BuildCursorPickRow()
        {
            string label = IsRu ? "\u041a\u0443\u0440\u0441\u043e\u0440 \u0438\u0437 \u043a\u0430\u0440\u0442\u0438\u043d\u043a\u0438" : "Cursor from image";

            // reuse the vanilla row so the caption lines up with the other settings
            var row = SettingsRowBuilder.CreateToggle("qol.cursorPick", label, new[] { "-" }, 0);
            row.name = "qol-cursor-pick";

            var placeholder = row.Q<Button>();
            if (placeholder != null) placeholder.style.display = DisplayStyle.None;

            var files = ImageFiles();
            var names = new List<string>();
            foreach (var f in files) names.Add(System.IO.Path.GetFileName(f));
            if (names.Count == 0) names.Add(IsRu ? "\u043d\u0435\u0442 \u043a\u0430\u0440\u0442\u0438\u043d\u043e\u043a" : "no images");

            var pick = new DropdownField(names, 0);
            pick.style.minWidth = 150;
            pick.style.height = 26;
            pick.RegisterValueChangedCallback(evt =>
            {
                int idx = names.IndexOf(evt.newValue);
                var current = ImageFiles();
                if (idx >= 0 && idx < current.Length) UseImage(current[idx]);
            });
            row.Add(pick);

            var folder = new Button(() => OpenImagesFolder()) { text = IsRu ? "\u041f\u0430\u043f\u043a\u0430" : "Folder" };
            folder.style.minWidth = 80;
            folder.style.height = 26;
            folder.style.marginLeft = 6;
            row.Add(folder);

            var reset = new Button(() =>
            {
                SettingsValues.SetInt(CursorCustomKey, 0);
                ApplyCursor();
            })
            { text = IsRu ? "\u0421\u0431\u0440\u043e\u0441" : "Reset" };
            reset.style.minWidth = 70;
            reset.style.height = 26;
            reset.style.marginLeft = 6;
            row.Add(reset);

            return row;
        }

        public static string ImagesDir
        {
            get
            {
                var d = System.IO.Path.Combine(Application.persistentDataPath, "cursor_images");
                if (!System.IO.Directory.Exists(d)) System.IO.Directory.CreateDirectory(d);
                return d;
            }
        }

        private static string[] ImageFiles()
        {
            try
            {
                var files = System.IO.Directory.GetFiles(ImagesDir);
                var list = new System.Collections.Generic.List<string>();
                foreach (var f in files)
                {
                    var ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp") list.Add(f);
                }
                return list.ToArray();
            }
            catch { return new string[0]; }
        }

        public static void UseImage(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return;
                var bytes = System.IO.File.ReadAllBytes(path);
                var check = LoadTexture(bytes);
                if (check == null)
                {
                    Bootstrap.FileLog("cursor image: cannot decode " + path);
                    return;
                }
                System.IO.File.WriteAllBytes(CustomPath, bytes);
                _custom = null;
                SettingsValues.SetInt(CursorCustomKey, 1);
                SettingsValues.SetInt(CursorDefaultKey, 0);
                ApplyCursor();
                Bootstrap.FileLog("cursor image: " + path + " (" + check.width + "x" + check.height + ")");
            }
            catch (Exception e) { Bootstrap.FileLog("cursor image error: " + e.Message); }
        }

        public static void OpenImagesFolder()
        {
            try
            {
                var dir = ImagesDir;
                System.IO.Directory.CreateDirectory(dir);
                // Unity's persistentDataPath uses forward slashes; explorer.exe does not
                // understand them and silently falls back to the Documents folder.
                string win = dir.Replace('/', '\\');
                Bootstrap.FileLog("cursor folder: " + win);
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = "\"" + win + "\"",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = win,
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception e) { Bootstrap.FileLog("cursor folder error: " + e.Message); }
        }

    }
}
