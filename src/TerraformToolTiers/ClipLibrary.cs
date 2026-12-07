using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Biofactory.Tools;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;


namespace TerraformToolTiers
{
    /// <summary>
    /// Clipboard history: last 5 copies + up to 3 favourites, with a small dropdown
    /// panel inside the copy tool window.
    /// </summary>
    public static class BlueprintLibrary
    {
        public const int MaxRecent = 5;
        public const int MaxFavorites = 3;

        private static string Dir
        {
            get
            {
                var d = Path.Combine(Application.persistentDataPath, "blueprints");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }

        private static string RecentDir { get { var d = Path.Combine(Dir, "recent"); if (!Directory.Exists(d)) Directory.CreateDirectory(d); return d; } }
        private static string FavDir { get { var d = Path.Combine(Dir, "fav"); if (!Directory.Exists(d)) Directory.CreateDirectory(d); return d; } }

        public class Entry
        {
            public string Path;
            public DateTime Time;
            public int Count;
            public bool IsFavorite;
        }

        public static void PushRecent(byte[] data, int count)
        {
            try
            {
                if (data == null || data.Length == 0) return;
                var list = List(RecentDir);
                if (list.Count > 0)
                {
                    var newest = list[0];
                    var bytes = File.ReadAllBytes(newest.Path);
                    if (bytes.Length == data.Length && bytes.SequenceEqual(data)) return;
                }
                string name = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".bp";
                File.WriteAllBytes(Path.Combine(RecentDir, name), Pack(data, count));
                Trim(RecentDir, MaxRecent);
            }
            catch (Exception e) { Bootstrap.FileLog("library push error: " + e.Message); }
        }

        public static void AddFavorite(Entry entry)
        {
            try
            {
                if (entry == null || !File.Exists(entry.Path)) return;
                var favs = List(FavDir);
                if (favs.Count >= MaxFavorites) File.Delete(favs[favs.Count - 1].Path);
                string name = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".bp";
                File.Copy(entry.Path, Path.Combine(FavDir, name), true);
            }
            catch (Exception e) { Bootstrap.FileLog("library fav error: " + e.Message); }
        }

        public static List<Entry> Recent { get { return List(RecentDir); } }
        public static List<Entry> Favorites { get { return List(FavDir); } }

        private static List<Entry> List(string dir)
        {
            var result = new List<Entry>();
            try
            {
                foreach (var f in Directory.GetFiles(dir, "*.bp").OrderByDescending(f => f))
                {
                    var packed = File.ReadAllBytes(f);
                    result.Add(new Entry
                    {
                        Path = f,
                        Time = File.GetLastWriteTime(f),
                        Count = UnpackCount(packed),
                        IsFavorite = dir == FavDir
                    });
                }
            }
            catch { }
            return result;
        }

        private static void Trim(string dir, int keep)
        {
            var files = Directory.GetFiles(dir, "*.bp").OrderByDescending(f => f).ToList();
            for (int i = keep; i < files.Count; i++) File.Delete(files[i]);
        }

        private static byte[] Pack(byte[] data, int count)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(1);
                bw.Write(count);
                bw.Write(data.Length);
                bw.Write(data);
                return ms.ToArray();
            }
        }

        private static int UnpackCount(byte[] packed)
        {
            try
            {
                using (var ms = new MemoryStream(packed))
                using (var br = new BinaryReader(ms))
                {
                    br.ReadInt32();
                    return br.ReadInt32();
                }
            }
            catch { return 0; }
        }

        public static bool TryUnpack(byte[] packed, out byte[] data, out int count)
        {
            data = null; count = 0;
            try
            {
                using (var ms = new MemoryStream(packed))
                using (var br = new BinaryReader(ms))
                {
                    if (br.ReadInt32() != 1) return false;
                    count = br.ReadInt32();
                    int len = br.ReadInt32();
                    if (len <= 0 || len > 16 * 1024 * 1024) return false;
                    data = br.ReadBytes(len);
                    return data.Length == len;
                }
            }
            catch { return false; }
        }

        // ---------------- UI ----------------

        private static VisualElement _panel;
        private static VisualElement _list;
        private static bool _open;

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
                    if (root.Q("qol-bp-panel") != null) { _panel = root.Q("qol-bp-panel"); return; }

                    var panel = new VisualElement();
                    panel.name = "qol-bp-panel";
                    panel.style.position = Position.Absolute;
                    panel.style.left = 12;
                    panel.style.top = 12;

                    var toggle = new Button(() => { _open = !_open; if (_open) ResourcePanel.Close(); Rebuild(); }) { text = IsRu ? "\u0427\u0435\u0440\u0442\u0435\u0436\u0438" : "Blueprints" };
                    toggle.style.fontSize = 15;
                    toggle.style.paddingLeft = 12;
                    toggle.style.paddingRight = 12;
                    StyleButton(toggle, 32);
                    panel.Add(toggle);

                    var list = new VisualElement();
                    list.name = "qol-bp-list";
                    list.style.display = DisplayStyle.None;
                    list.style.marginTop = 4;
                    list.style.backgroundColor = new Color(0.12f, 0.07f, 0.15f, 0.95f);
                    list.style.paddingTop = 4;
                    list.style.paddingBottom = 4;
                    list.style.paddingLeft = 4;
                    list.style.paddingRight = 4;
                    list.style.borderTopLeftRadius = 6;
                    list.style.borderTopRightRadius = 6;
                    list.style.borderBottomLeftRadius = 6;
                    list.style.borderBottomRightRadius = 6;
                    panel.Add(list);

                    root.Add(panel);
                    _panel = panel;
                    _list = list;
                    Bootstrap.FileLog("blueprints: panel added");
                    return;
                }
            }
            catch (Exception e) { Bootstrap.FileLog("blueprints ui error: " + e.Message); }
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

        private static void StyleButton(Button b, int height)
        {
            b.style.height = height;
            b.style.paddingLeft = 10;
            b.style.paddingRight = 10;
            b.style.fontSize = 14;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = new Color(1f, 0.93f, 0.85f, 1f);
            b.style.backgroundColor = new Color(0.62f, 0.27f, 0.36f, 1f);
            b.style.borderTopLeftRadius = 6;
            b.style.borderTopRightRadius = 6;
            b.style.borderBottomLeftRadius = 6;
            b.style.borderBottomRightRadius = 6;
        }

        private static void Rebuild()
        {
            if (_list == null) return;
            _list.Clear();
            _list.style.display = _open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_open) return;

            AddHeader(IsRu ? "\u041d\u0435\u0434\u0430\u0432\u043d\u0438\u0435" : "Recent");
            foreach (var e in Recent) AddRow(e, false);

            AddHeader(IsRu ? "\u0418\u0437\u0431\u0440\u0430\u043d\u043d\u044b\u0435" : "Favorites");
            foreach (var e in Favorites) AddRow(e, true);

            if (Recent.Count == 0 && Favorites.Count == 0)
            {
                var l = new Label(IsRu ? "\u041f\u043e\u043a\u0430 \u043f\u0443\u0441\u0442\u043e" : "Empty");
                l.style.fontSize = 13;
                l.style.color = new Color(0.8f, 0.75f, 0.7f, 1f);
                _list.Add(l);
            }
        }

        private static void AddHeader(string text)
        {
            var l = new Label(text);
            l.style.fontSize = 13;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = new Color(0.95f, 0.85f, 0.7f, 1f);
            l.style.marginTop = 4;
            _list.Add(l);
        }

        private static void AddRow(Entry e, bool favorite)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 2;

            var btn = new Button(() => Paste(e)) { text = DisplayName(e) };
            btn.style.flexGrow = 1;
            StyleButton(btn, 28);
            row.Add(btn);

            var pencil = new Button(() => Rename(e)) { text = "\u270E" };
            pencil.style.width = 30;
            pencil.style.marginLeft = 4;
            StyleButton(pencil, 28);
            row.Add(pencil);

            if (!favorite)
            {
                var star = new Button(() => { AddFavorite(e); Rebuild(); }) { text = "\u2605" };
                star.style.width = 32;
                star.style.fontSize = 15;
                star.style.marginLeft = 4;
                StyleButton(star, 28);
                row.Add(star);
            }

            _list.Add(row);
        }

        private static string DisplayName(Entry e)
        {
            var custom = NameOf(e);
            var baseName = custom != null ? custom + "  " : e.Time.ToString("HH:mm") + "  ";
            return baseName + e.Count + (IsRu ? " \u0441\u0442\u0440." : " pcs");
        }

        private static string NameOf(Entry e)
        {
            try
            {
                var f = e.Path + ".name";
                return File.Exists(f) ? File.ReadAllText(f).Trim() : null;
            }
            catch { return null; }
        }

        private static void Rename(Entry e)
        {
            try
            {
                if (_panel == null) return;
                var existing = _panel.Q("qol-bp-rename");
                if (existing != null) existing.RemoveFromHierarchy();

                var box = new VisualElement();
                box.name = "qol-bp-rename";
                box.style.position = Position.Absolute;
                box.style.left = 0;
                box.style.top = 40;
                box.style.backgroundColor = new Color(0.16f, 0.1f, 0.2f, 0.98f);
                box.style.paddingTop = 8; box.style.paddingBottom = 8;
                box.style.paddingLeft = 8; box.style.paddingRight = 8;
                box.style.borderTopLeftRadius = 6; box.style.borderTopRightRadius = 6;
                box.style.borderBottomLeftRadius = 6; box.style.borderBottomRightRadius = 6;

                var field = new TextField { value = NameOf(e) ?? "" };
                field.style.width = 180;
                box.Add(field);

                var ok = new Button(() =>
                {
                    var name = (field.value ?? "").Trim();
                    try
                    {
                        var f = e.Path + ".name";
                        if (name.Length == 0) { if (File.Exists(f)) File.Delete(f); }
                        else File.WriteAllText(f, name);
                    }
                    catch { }
                    box.RemoveFromHierarchy();
                    Rebuild();
                })
                { text = "OK" };
                StyleButton(ok, 24);
                ok.style.marginTop = 4;
                box.Add(ok);

                _panel.Add(box);
                field.Focus();
            }
            catch (Exception ex) { Bootstrap.FileLog("library rename error: " + ex.Message); }
        }

        private static void Paste(Entry e)
        {
            try
            {
                if (e == null || !File.Exists(e.Path)) return;
                byte[] data; int count;
                if (!TryUnpack(File.ReadAllBytes(e.Path), out data, out count)) return;

                var world = World.DefaultGameObjectInjectionWorld;
                if (world == null || !world.IsCreated) return;
                var system = world.GetExistingSystemManaged<CopyToolSystem>();
                if (system == null) return;

                var bp = ClipboardKeeper.CreateBlueprint(data, count);
                ClipboardKeeper.SetBlueprint(system, bp);
                ClipboardKeeper.EnterPaste(system);
                _open = false;
                Rebuild();
                Bootstrap.FileLog("blueprints: pasted " + e.Count + " entities");
            }
            catch (Exception ex) { Bootstrap.FileLog("blueprints paste error: " + ex.Message); }
        }
    }
}
