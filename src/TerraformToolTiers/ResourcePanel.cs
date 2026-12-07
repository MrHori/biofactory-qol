using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Biofactory.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Collapsible panel with the contents of the global storage.
    /// </summary>
    public static class ResourcePanel
    {
        private static VisualElement _panel;
        private static VisualElement _list;
        private static bool _open;
        private static float _nextRefresh;

        public static void Close()
        {
            _open = false;
            Rebuild();
        }

        public static void EnsureUi()
        {
            try
            {
                if (_panel != null && _panel.panel != null) return;
                foreach (var doc in UnityEngine.Object.FindObjectsOfType<UIDocument>())
                {
                    if (doc == null) continue;
                    var root = doc.rootVisualElement;
                    if (root == null) continue;
                    if (root.Q("selection-tools") == null) continue;
                    if (root.Q("qol-res-panel") != null) { _panel = root.Q("qol-res-panel"); return; }

                    var panel = new VisualElement();
                    panel.name = "qol-res-panel";
                    panel.style.position = Position.Absolute;
                    panel.style.left = 12;
                    panel.style.top = 56;

                    var head = new Button(() => { _open = !_open; if (_open) BlueprintLibrary.Close(); Rebuild(); })
                    {
                        text = (IsRu ? "\u0420\u0435\u0441\u0443\u0440\u0441\u044b" : "Resources")
                    };
                    head.style.height = 32;
                    head.style.fontSize = 15;
                    head.style.unityFontStyleAndWeight = FontStyle.Bold;
                    head.style.color = new Color(1f, 0.93f, 0.85f, 1f);
                    head.style.backgroundColor = new Color(0.62f, 0.27f, 0.36f, 1f);
                    head.style.paddingLeft = 12;
                    head.style.paddingRight = 12;
                    head.style.borderTopLeftRadius = 6;
                    head.style.borderTopRightRadius = 6;
                    head.style.borderBottomLeftRadius = 6;
                    head.style.borderBottomRightRadius = 6;
                    panel.Add(head);

                    var list = new VisualElement();
                    list.name = "qol-res-list";
                    list.style.display = DisplayStyle.None;
                    list.style.marginTop = 4;
                    list.style.minWidth = 190;
                    list.style.backgroundColor = new Color(0.12f, 0.07f, 0.15f, 0.95f);
                    list.style.paddingTop = 6;
                    list.style.paddingBottom = 6;
                    list.style.paddingLeft = 8;
                    list.style.paddingRight = 8;
                    list.style.borderTopLeftRadius = 6;
                    list.style.borderTopRightRadius = 6;
                    list.style.borderBottomLeftRadius = 6;
                    list.style.borderBottomRightRadius = 6;
                    panel.Add(list);

                    root.Add(panel);
                    _panel = panel;
                    _list = list;
                    Bootstrap.FileLog("resources: panel added");
                    return;
                }
            }
            catch (Exception e) { Bootstrap.FileLog("resources ui error: " + e.Message); }
        }

        public static void Tick()
        {
            EnsureUi();
            if (_panel == null) return;
            try
            {
                var bp = UnityEngine.Object.FindObjectsOfType<UIDocument>()
                    .Select(d => d.rootVisualElement != null ? d.rootVisualElement.Q("qol-bp-panel") : null)
                    .FirstOrDefault(e => e != null);
                if (bp != null)
                {
                    float top = bp.layout.y + bp.layout.height + 10f;
                    if (!float.IsNaN(top) && top > 0 && Mathf.Abs(_panel.style.top.value.value - top) > 0.5f)
                        _panel.style.top = top;
                }
            }
            catch { }
            if (!_open) return;
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 1f;
            Rebuild();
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
                catch { return false; }
            }
        }

        private static Dictionary<int, int> Snapshot()
        {
            try
            {
                GlobalStorage.Refresh();
                var field = typeof(GlobalStorage).GetField("_snapshot", BindingFlags.Static | BindingFlags.NonPublic);
                return field != null ? field.GetValue(null) as Dictionary<int, int> : null;
            }
            catch { return null; }
        }

        private static void Rebuild()
        {
            if (_list == null) return;
            _list.Clear();
            _list.style.display = _open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_open) return;

            var snap = Snapshot();
            if (snap == null || snap.Count == 0)
            {
                var empty = new Label(IsRu ? "\u041f\u0443\u0441\u0442\u043e" : "Empty");
                empty.style.fontSize = 12;
                empty.style.color = new Color(0.85f, 0.8f, 0.75f, 1f);
                _list.Add(empty);
                return;
            }

            DataRegistryManager mgr = null;
            Services.TryGet<DataRegistryManager>(out mgr);

            foreach (var kv in snap.OrderByDescending(x => x.Value).Take(60))
            {
                string name = "#" + kv.Key;
                Item item = null;
                try { item = mgr != null ? mgr.GetItem(kv.Key) : null; } catch { }
                if (item != null)
                {
                    try { name = item.ItemName.GetFormattedText(); } catch { try { name = item.name; } catch { } }
                }

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginTop = 2;

                var label = new Label(name);
                label.style.fontSize = 12;
                label.style.color = new Color(0.95f, 0.92f, 0.85f, 1f);
                label.style.flexGrow = 1;
                row.Add(label);

                var amount = new Label(kv.Value.ToString());
                amount.style.fontSize = 12;
                amount.style.unityFontStyleAndWeight = FontStyle.Bold;
                amount.style.color = new Color(1f, 0.85f, 0.6f, 1f);
                row.Add(amount);

                _list.Add(row);
            }
        }
    }
}
