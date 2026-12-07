using System;
using System.Reflection;
using Biofactory.Environment;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Huge / super-huge / hyper worlds.
    ///
    /// A second button row is placed under the vanilla Small/Medium/Large options
    /// (Huge under Small, Super under Medium, Hyper under Large). WorldSize only has
    /// three compiled values, so the draft presets are scaled instead: size x k,
    /// lengthScale x k (borders, cave lengths) and countScale x k^2 so ore and
    /// geyser density stays the same per area. Hyper is always 3000x3000.
    ///
    /// Pressing "Create" with one of these sizes shows a blocking warning with a
    /// RAM estimate; it can be accepted after 5 seconds.
    /// </summary>
    public static class WorldSizeExtra
    {
        private const float WarnDelay = 5f;

        /// <summary>Settings key: 1 = sandbox mode is enabled for new games.</summary>
        public const string SandboxKey = "qol.sandbox";

        /// <summary>Fixed sizes: huge / super / hyper.</summary>
        private static readonly int[] Sizes = { 1000, 1600, 2000 };

        private static readonly string[] Ru = { "\u041e\u0433\u0440\u043e\u043c\u043d\u044b\u0439", "\u0421\u0432\u0435\u0440\u0445\u043e\u0433\u0440\u043e\u043c\u043d\u044b\u0439", "\u0413\u0438\u043f\u0435\u0440\u043c\u0438\u0440" };
        private static readonly string[] En = { "Huge", "Super", "Hyper" };

        private static readonly FieldInfo RootField = typeof(NewGameMenu).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo DraftField = typeof(NewGameMenu).GetField("_draft", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo PreviewField = typeof(NewGameMenu).GetField("_previewPanel", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo StartButtonField = typeof(NewGameMenu).GetField("_startButton", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo MenuField = typeof(MainMenuUIController).GetField("_newGameMenu", BindingFlags.Instance | BindingFlags.NonPublic);

        private static VisualElement _row;
        private static VisualElement _vanilla;
        private static Label _caption;
        private static Toggle _sandboxToggle;
        private static readonly Button[] Buttons = new Button[3];
        private static NewGameMenu _menu;
        private static MainMenuUIController _controller;
        private static Button _startButton;
        private static int _mode;                 // 0 = vanilla, 1 = huge, 2 = super, 3 = hyper

        private static bool _baseReady;
        private static WorldSizePreset _baseSmall, _baseMedium, _baseLarge;

        private static VisualElement _warning;
        private static Button _warnButton;
        private static Label _warnText;
        private static float _warnUntil;
        private static bool _confirmed;

        public static void Tick()
        {
            try
            {
                UpdateWarning();
                if (_row != null && _row.panel != null) return;
                _row = null; _menu = null; _controller = null; _startButton = null; _baseReady = false;
                for (int i = 0; i < Buttons.Length; i++) Buttons[i] = null;

                if (RootField == null || MenuField == null) return;
                foreach (var c in UnityEngine.Object.FindObjectsOfType<MainMenuUIController>())
                {
                    if (c == null) continue;
                    var m = MenuField.GetValue(c) as NewGameMenu;
                    if (m == null || !m.IsOpen) continue;
                    var root = RootField.GetValue(m) as VisualElement;
                    if (root == null) continue;
                    var anchor = root.Q("choice-world-size");
                    if (anchor == null || anchor.parent == null) continue;

                    _menu = m;
                    _controller = c;
                    Build(root, anchor);
                    HookStart(root);
                    return;
                }
            }
            catch (Exception e) { Host.Log("worldsize error: " + e.Message); }
        }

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
                catch { return true; }
            }
        }

        private static void Build(VisualElement root, VisualElement anchor)
        {
            // Put the vanilla options into a column and add our row underneath, so the
            // buttons line up under Small / Medium / Large instead of a separate row.
            var col = new VisualElement();
            col.name = "qol-world-size-col";
            col.style.flexDirection = FlexDirection.Column;
            col.style.flexGrow = 1;

            var parent = anchor.parent;
            int idx = parent.IndexOf(anchor);
            parent.Insert(idx, col);
            col.Add(anchor);

            var row = new VisualElement();
            row.name = "qol-world-size";
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 4;
            row.style.marginBottom = 4;
            for (int i = 0; i < 3; i++)
            {
                int mode = i + 1;
                var b = new Button(() => Select(mode));
                b.text = IsRu ? Ru[i] : En[i];
                b.style.flexGrow = 1;
                b.style.height = 26;
                b.style.marginRight = 4;
                b.style.paddingLeft = 4; b.style.paddingRight = 4;
                b.style.fontSize = 12;
                b.style.unityFontStyleAndWeight = FontStyle.Bold;
                b.style.borderTopLeftRadius = 10; b.style.borderTopRightRadius = 10;
                b.style.borderBottomLeftRadius = 10; b.style.borderBottomRightRadius = 10;
                b.style.color = new Color(0.24f, 0.16f, 0.12f, 1f);
                b.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                b.style.borderTopWidth = 0; b.style.borderBottomWidth = 0;
                b.style.borderLeftWidth = 0; b.style.borderRightWidth = 0;
                Buttons[i] = b;
                row.Add(b);
            }
            col.Add(row);

            var caption = new Label("");
            caption.style.fontSize = 11;
            caption.style.color = new Color(0.24f, 0.16f, 0.12f, 0.85f);
            caption.style.marginBottom = 2;
            col.Add(caption);

            var sandbox = new Toggle(IsRu ? "\u0420\u0435\u0436\u0438\u043c \u043f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u044b" : "Sandbox mode");
            sandbox.style.fontSize = 12;
            sandbox.style.color = new Color(0.24f, 0.16f, 0.12f, 1f);
            sandbox.style.marginTop = 2;
            sandbox.SetValueWithoutNotify(SettingsValues.GetInt(SandboxKey, 0) == 1);
            sandbox.RegisterValueChangedCallback(evt => SettingsValues.SetInt(SandboxKey, evt.newValue ? 1 : 0));
            col.Add(sandbox);

            _row = row;
            _caption = caption;
            _vanilla = anchor;
            _sandboxToggle = sandbox;
            if (_mode != 0) Apply();
            UpdateButtons();
            Host.Log("worldsize: row under the vanilla options");
        }

        private static void Select(int mode)
        {
            try
            {
                _mode = _mode == mode ? 0 : mode;
                Apply();
                UpdateButtons();
                Host.Log("worldsize: mode " + _mode + " -> " + CurrentSize());
            }
            catch (Exception e) { Host.Log("worldsize select error: " + e.Message); }
        }

        private static void UpdateButtons()
        {
            var dark = new Color(0.24f, 0.16f, 0.12f, 1f);
            for (int i = 0; i < Buttons.Length; i++)
            {
                if (Buttons[i] == null) continue;
                bool on = _mode == i + 1;
                Buttons[i].style.color = dark;
                Buttons[i].style.backgroundColor = on
                    ? new Color(0.86f, 0.62f, 0.62f, 0.55f)
                    : new Color(0f, 0f, 0f, 0f);
                Buttons[i].style.borderTopWidth = on ? 2 : 0;
                Buttons[i].style.borderBottomWidth = on ? 2 : 0;
                Buttons[i].style.borderLeftWidth = on ? 2 : 0;
                Buttons[i].style.borderRightWidth = on ? 2 : 0;
                Buttons[i].style.borderTopColor = dark;
                Buttons[i].style.borderBottomColor = dark;
                Buttons[i].style.borderLeftColor = dark;
                Buttons[i].style.borderRightColor = dark;
            }

            // the vanilla tier is meaningless while one of our fixed sizes is active
            if (_vanilla != null) _vanilla.style.opacity = _mode == 0 ? 1f : 0.4f;
            if (_caption != null)
                _caption.text = _mode == 0 ? "" : CurrentSize() + "   " + RamEstimate();
        }

        private static string CurrentSize()
        {
            try
            {
                var draft = DraftField != null && _menu != null ? DraftField.GetValue(_menu) as WorldGenSettings : null;
                if (draft == null) return "";
                var p = draft.Preset;
                return p.size.x + "\u00d7" + p.size.y;
            }
            catch { return ""; }
        }

        private static void Apply()
        {
            if (_menu == null || DraftField == null) return;
            var draft = DraftField.GetValue(_menu) as WorldGenSettings;
            if (draft == null) return;

            if (!_baseReady)
            {
                _baseSmall = draft.smallPreset;
                _baseMedium = draft.mediumPreset;
                _baseLarge = draft.largePreset;
                _baseReady = true;
            }

            draft.smallPreset = Scaled(_baseSmall, _mode);
            draft.mediumPreset = Scaled(_baseMedium, _mode);
            draft.largePreset = Scaled(_baseLarge, _mode);

            try
            {
                var preview = PreviewField != null ? PreviewField.GetValue(_menu) : null;
                if (preview != null)
                {
                    var q = preview.GetType().GetMethod("Queue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    q?.Invoke(preview, null);
                }
            }
            catch { }
        }

        private static WorldSizePreset Scaled(WorldSizePreset b, int mode)
        {
            var p = b;
            if (mode <= 0) return p;

            int target = Sizes[Mathf.Clamp(mode - 1, 0, Sizes.Length - 1)];
            float k = (float)target / Mathf.Max(1, b.size.x);

            p.size = new Vector2Int(target, target);
            p.countScale = b.countScale * k * k;
            p.lengthScale = b.lengthScale * k;
            return p;
        }

        // ---------------- start warning ----------------

        private static void HookStart(VisualElement root)
        {
            if (StartButtonField == null) return;
            var button = StartButtonField.GetValue(_menu) as Button;
            if (button == null || button == _startButton) return;
            _startButton = button;
            button.RegisterCallback<PointerDownEvent>(OnStartPointerDown, TrickleDown.TrickleDown);
            button.clicked += OnStartClicked;
        }

        /// <summary>Runs after the game's own start handler: the save is created by then.</summary>
        private static void OnStartClicked()
        {
            try
            {
                if (_sandboxToggle == null || !_sandboxToggle.value) return;
                string name = null;
                try { name = _menu != null ? _menu.FactoryName : null; } catch { }
                SandboxState.Mark(name);
            }
            catch (Exception e) { Host.Log("sandbox mark error: " + e.Message); }
        }

        private static void OnStartPointerDown(PointerDownEvent evt)
        {
            try
            {
                if (_confirmed) { _confirmed = false; return; }
                if (_mode == 0) return;
                evt.StopPropagation();
                ShowWarning();
            }
            catch (Exception e) { Host.Log("worldsize warn error: " + e.Message); }
        }

        private static void ShowWarning()
        {
            var root = RootField != null ? RootField.GetValue(_menu) as VisualElement : null;
            if (root == null) return;
            if (_warning != null && _warning.panel != null) { _warnUntil = Time.unscaledTime + WarnDelay; return; }

            var overlay = new VisualElement();
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.top = 0; overlay.style.right = 0; overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.78f);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.pickingMode = PickingMode.Position;

            var box = new VisualElement();
            box.style.backgroundColor = new Color(0.16f, 0.09f, 0.12f, 0.98f);
            box.style.paddingLeft = 28; box.style.paddingRight = 28;
            box.style.paddingTop = 22; box.style.paddingBottom = 22;
            box.style.maxWidth = 640;
            box.style.borderTopLeftRadius = 10; box.style.borderTopRightRadius = 10;
            box.style.borderBottomLeftRadius = 10; box.style.borderBottomRightRadius = 10;
            overlay.Add(box);

            var head = new Label(IsRu ? "\u0412\u041d\u0418\u041c\u0410\u041d\u0418\u0415" : "WARNING");
            head.style.fontSize = 34;
            head.style.unityFontStyleAndWeight = FontStyle.Bold;
            head.style.color = new Color(1f, 0.35f, 0.35f, 1f);
            head.style.unityTextAlign = TextAnchor.MiddleCenter;
            box.Add(head);

            var text = new Label();
            text.style.fontSize = 18;
            text.style.color = new Color(1f, 0.93f, 0.85f, 1f);
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginTop = 12;
            text.style.marginBottom = 18;
            text.style.unityTextAlign = TextAnchor.MiddleCenter;
            box.Add(text);

            var button = new Button(() => Confirm()) { text = "" };
            button.style.height = 40;
            button.style.fontSize = 18;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.backgroundColor = new Color(0.62f, 0.27f, 0.36f, 1f);
            button.style.color = new Color(1f, 0.93f, 0.85f, 1f);
            button.SetEnabled(false);
            box.Add(button);

            // close (X): cancels and returns to the menu
            var close = new Button(() => CloseWarning()) { text = "\u2715" };
            close.style.position = Position.Absolute;
            close.style.top = 6; close.style.right = 8;
            close.style.width = 30; close.style.height = 30;
            close.style.fontSize = 18;
            close.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            close.style.borderTopWidth = 0; close.style.borderBottomWidth = 0;
            close.style.borderLeftWidth = 0; close.style.borderRightWidth = 0;
            close.style.color = new Color(1f, 0.75f, 0.7f, 1f);
            box.Add(close);
            box.style.position = Position.Relative;

            // clicking the dark background also cancels
            overlay.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == overlay) CloseWarning();
            });

            root.Add(overlay);
            _warning = overlay;
            _warnButton = button;
            _warnText = text;
            _warnUntil = Time.unscaledTime + WarnDelay;
            UpdateWarning();
        }

        private static void UpdateWarning()
        {
            if (_warning == null || _warning.panel == null) return;
            float left = _warnUntil - Time.unscaledTime;
            if (_warnText != null)
            {
                string size = CurrentSize();
                string ram = RamEstimate();
                _warnText.text = IsRu
                    ? "\u041c\u0438\u0440 " + size + ", \u043e\u0436\u0438\u0434\u0430\u0435\u043c\u0430\u044f \u043f\u0430\u043c\u044f\u0442\u044c " + ram + ".\n\u0413\u0435\u043d\u0435\u0440\u0430\u0446\u0438\u044f \u043c\u043e\u0436\u0435\u0442 \u0437\u0430\u043d\u044f\u0442\u044c \u0434\u043e\u043b\u0433\u043e\u0435 \u0432\u0440\u0435\u043c\u044f, \u0432\u043e\u0437\u043c\u043e\u0436\u0435\u043d \u043a\u0440\u0430\u0448 \u0438\u0437-\u0437\u0430 \u043d\u0435\u0445\u0432\u0430\u0442\u043a\u0438 \u041e\u0417\u0423.\n\u0421\u043e\u0445\u0440\u0430\u043d\u0438\u0442\u0435 \u0442\u0435\u043a\u0443\u0449\u0443\u044e \u0438\u0433\u0440\u0443."
                    : "World " + size + ", estimated memory " + ram + ".\nGeneration can take a long time; a crash from out-of-memory is possible.\nSave your current game first.";
            }
            if (_warnButton != null)
            {
                if (left > 0f)
                {
                    _warnButton.SetEnabled(false);
                    _warnButton.text = (IsRu ? "\u041f\u043e\u0434\u043e\u0436\u0434\u0438\u0442\u0435 " : "Wait ") + Mathf.CeilToInt(left) + "\u2026";
                }
                else
                {
                    _warnButton.SetEnabled(true);
                    _warnButton.text = IsRu ? "\u0412\u0441\u0451 \u0440\u0430\u0432\u043d\u043e \u0441\u043e\u0437\u0434\u0430\u0442\u044c" : "Create anyway";
                }
            }
        }

        private static void CloseWarning()
        {
            if (_warning != null) { _warning.RemoveFromHierarchy(); _warning = null; }
            _warnButton = null;
            _warnText = null;
        }

        private static void Confirm()
        {
            try
            {
                if (Time.unscaledTime < _warnUntil) return;
                CloseWarning();
                _confirmed = true;
                var draft = DraftField != null && _menu != null ? DraftField.GetValue(_menu) as WorldGenSettings : null;
                if (draft != null)
                {
                    var p = draft.Preset;
                    Host.Log("worldsize: starting " + p.size.x + "x" + p.size.y
                             + " count=" + p.countScale.ToString("0.##") + " len=" + p.lengthScale.ToString("0.##"));
                }
                if (_controller != null) _controller.StartNewGame();
                if (SettingsValues.GetInt(SandboxKey, 0) == 1)
                {
                    string factoryName = null;
                    try { factoryName = _menu != null ? _menu.FactoryName : null; } catch { }
                    SandboxState.Mark(factoryName);
                }
                _confirmed = false;
            }
            catch (Exception e) { Host.Log("worldsize confirm error: " + e.Message); }
        }

        /// <summary>
        /// Rough RAM hint. Measured: 2100x2100 (4.41M cells) held ~5.2 GB private
        /// bytes, so memory is modelled as proportional to the cell count.
        /// </summary>
        private static string RamEstimate()
        {
            try
            {
                var draft = DraftField != null && _menu != null ? DraftField.GetValue(_menu) as WorldGenSettings : null;
                if (draft == null) return "-";
                var p = draft.Preset;
                double cells = (double)p.size.x * p.size.y;
                double gb = Math.Max(1.0, cells / 4410000.0 * 5.2);
                return "\u2248" + gb.ToString("0.#") + (IsRu ? " \u0413\u0411" : " GB");
            }
            catch { return "-"; }
        }
    }
}
