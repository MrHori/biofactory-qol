using System;
using System.Reflection;
using Biofactory.Environment;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Huge / super-huge / hyper worlds for the new-game screen.
    ///
    /// WorldSize has only Small/Medium/Large compiled in, so instead of touching
    /// the enum we scale the draft presets of the open NewGameMenu: size x k,
    /// lengthScale x k (borders, cave lengths) and countScale x k^2 so ore and
    /// geyser density stays the same per area.
    /// </summary>
    public static class WorldSizeExtra
    {
        private static readonly string[] NamesRu = { "обычный", "\u043e\u0433\u0440\u043e\u043c\u043d\u044b\u0439", "\u0441\u0432\u0435\u0440\u0445\u043e\u0433\u0440\u043e\u043c\u043d\u044b\u0439", "\u0433\u0438\u043f\u0435\u0440" };
        private static readonly string[] NamesEn = { "normal", "huge", "super", "hyper" };

        private static readonly FieldInfo RootField = typeof(NewGameMenu).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo DraftField = typeof(NewGameMenu).GetField("_draft", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo PreviewField = typeof(NewGameMenu).GetField("_previewPanel", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo MenuField = typeof(MainMenuUIController).GetField("_newGameMenu", BindingFlags.Instance | BindingFlags.NonPublic);

        private static Button _button;
        private static NewGameMenu _menu;
        private static int _mult = 1;

        private static bool _baseReady;
        private static WorldSizePreset _baseSmall, _baseMedium, _baseLarge;

        public static void Tick()
        {
            try
            {
                if (_button != null && _button.panel != null) return;
                _button = null;
                _menu = null;
                _baseReady = false;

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

                    var button = MakeButton();
                    anchor.parent.Insert(anchor.parent.IndexOf(anchor) + 1, button);
                    _button = button;
                    _menu = m;
                    if (_mult != 1) Apply();
                    UpdateLabel();
                    Host.Log("worldsize: selector added");
                    return;
                }
            }
            catch (Exception e) { Host.Log("worldsize error: " + e.Message); }
        }

        private static Button MakeButton()
        {
            var b = new Button(Cycle);
            b.style.height = 28;
            b.style.marginLeft = 6;
            b.style.marginRight = 6;
            b.style.marginTop = 4;
            b.style.marginBottom = 4;
            b.style.paddingLeft = 12;
            b.style.paddingRight = 12;
            b.style.fontSize = 14;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = new Color(1f, 0.93f, 0.85f, 1f);
            b.style.backgroundColor = new Color(0.62f, 0.27f, 0.36f, 1f);
            b.style.borderTopLeftRadius = 6; b.style.borderTopRightRadius = 6;
            b.style.borderBottomLeftRadius = 6; b.style.borderBottomRightRadius = 6;
            return b;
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

        private static void UpdateLabel()
        {
            if (_button == null) return;
            string name = IsRu ? NamesRu[_mult - 1] : NamesEn[_mult - 1];
            string size = _menu != null && _mult > 0 ? Describe() : "";
            _button.text = (IsRu ? "\u041c\u0438\u0440: " : "World: ") + name + " \u00d7" + _mult + (size.Length > 0 ? "  (" + size + ")" : "");
        }

        private static string Describe()
        {
            try
            {
                var draft = DraftField != null ? DraftField.GetValue(_menu) as WorldGenSettings : null;
                if (draft == null) return "";
                var p = draft.Preset;
                return p.size.x + "\u00d7" + p.size.y;
            }
            catch { return ""; }
        }

        private static void Cycle()
        {
            try
            {
                _mult = _mult % 4 + 1;
                Apply();
                UpdateLabel();
                Host.Log("worldsize: multiplier " + _mult);
            }
            catch (Exception e) { Host.Log("worldsize cycle error: " + e.Message); }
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

            draft.smallPreset = Scaled(_baseSmall, _mult);
            draft.mediumPreset = Scaled(_baseMedium, _mult);
            draft.largePreset = Scaled(_baseLarge, _mult);

            // refresh the preview map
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

        private static WorldSizePreset Scaled(WorldSizePreset b, int k)
        {
            var p = b;
            p.size = new Vector2Int(b.size.x * k, b.size.y * k);
            p.countScale = b.countScale * k * k;
            p.lengthScale = b.lengthScale * k;
            return p;
        }
    }
}
