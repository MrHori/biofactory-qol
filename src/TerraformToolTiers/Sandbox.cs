using System;
using System.Collections.Generic;
using System.Reflection;
using Biofactory.Environment;
using Biofactory.Simulation;
using Biofactory.Tools;
using Sylves;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Sandbox: stamp terrain blocks / cells, ore and geysers into the world.
    /// Left click places, Ctrl+wheel changes the brush (1..8), right click or Escape
    /// clears the selection.
    /// </summary>
    public static class Sandbox
    {
        private const int MinSize = 1;
        private const int MaxSize = 8;

        private enum Kind { None, Block, Ore, Geyser, Erase, EraseGeyser }

        private static VisualElement _panel;
        private static ScrollView _list;
        private static Kind _kind;
        private static TerrainBlock _block;
        private static byte _ore;
        private static GeyserType _geyser;
        private static int _size = 1;
        private static float _armedAt;
        private static float _nextPlace;
        private static readonly Dictionary<string, Button> Rows = new Dictionary<string, Button>();

        public static void Tick()
        {
            try
            {
                if (_kind == Kind.None) { HideGhost(); return; }
                KeepGameBuildOff();
                UpdateGhost();
                HandleInput();
            }
            catch (Exception e) { Bootstrap.FileLog("sandbox error: " + e.Message); }
        }

        /// <summary>The menu may start a build for our pseudo item; it must not stick to the cursor.</summary>
        private static void KeepGameBuildOff()
        {
            try
            {
                if (BuildingSystemBase.IsBuildingSystemActive()) BuildingSystemBase.StopBuilding();
            }
            catch { }
        }

        private static SpriteRenderer _ghost;

        private static void UpdateGhost()
        {
            var cam = Camera.main;
            if (cam == null) { HideGhost(); return; }
            Vector3 w = cam.ScreenToWorldPoint(InputHandler.MousePosition);

            if (_ghost == null)
            {
                var go = new GameObject("SandboxGhost");
                UnityEngine.Object.DontDestroyOnLoad(go);
                var sr = go.AddComponent<SpriteRenderer>();
                var tex = Texture2D.whiteTexture;
                sr.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
                sr.color = new Color(0.9f, 0.4f, 0.5f, 0.28f);
                sr.sortingOrder = 2000;
                _ghost = sr;
            }

            _ghost.enabled = true;
            _ghost.transform.position = new Vector3(w.x, w.y, 0f);
            _ghost.transform.localScale = new Vector3(_size, _size, 1f);
        }

        private static void HideGhost()
        {
            if (_ghost != null) _ghost.enabled = false;
        }

        /// <summary>Armed from the build-menu entry: next clicks stamp this ore.</summary>
        public static void ArmOre(byte id)
        {
            CancelGameBuild();
            _kind = Kind.Ore;
            _ore = id;
            _armedAt = Time.unscaledTime + 0.2f;
            Bootstrap.FileLog("sandbox: armed ore " + id);
        }

        /// <summary>Armed from the build-menu entry: next clicks spawn this geyser.</summary>
        public static void ArmGeyser(GeyserType type)
        {
            CancelGameBuild();
            _kind = Kind.Geyser;
            _geyser = type;
            _armedAt = Time.unscaledTime + 0.2f;
            Bootstrap.FileLog("sandbox: armed geyser " + type);
        }

        public static void ArmErase()
        {
            CancelGameBuild();
            _kind = Kind.Erase;
            _armedAt = Time.unscaledTime + 0.2f;
            Bootstrap.FileLog("sandbox: armed erase");
        }

        public static void ArmEraseGeyser()
        {
            CancelGameBuild();
            _kind = Kind.EraseGeyser;
            _armedAt = Time.unscaledTime + 0.2f;
            Bootstrap.FileLog("sandbox: armed erase geyser");
        }

        /// <summary>The menu may have already started a build for our pseudo item; cancel it.</summary>
        private static void CancelGameBuild()
        {
            try { BuildingSystemBase.StopBuilding(); } catch { }
        }

        public static void Disarm()
        {
            _kind = Kind.None;
            HideGhost();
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

        private static void EnsureUi()
        {
            if (_panel != null && _panel.panel != null) return;
            _panel = null; _list = null;
            Rows.Clear();

            foreach (var doc in UnityEngine.Object.FindObjectsOfType<UIDocument>())
            {
                var root = doc != null ? doc.rootVisualElement : null;
                if (root == null || root.Q("selection-tools") == null) continue;

                var existing = root.Q("qol-sandbox");
                if (existing != null)
                {
                    _panel = existing;
                    _list = existing.Q<ScrollView>("qol-sandbox-list");
                    return;
                }

                var panel = new VisualElement();
                panel.name = "qol-sandbox";
                panel.style.position = Position.Absolute;
                panel.style.left = 12;
                panel.style.top = 96;

                var head = new Button(() => Toggle());
                head.text = IsRu ? "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430" : "Sandbox";
                head.style.height = 32;
                head.style.fontSize = 15;
                head.style.unityFontStyleAndWeight = FontStyle.Bold;
                head.style.color = new Color(1f, 0.93f, 0.85f, 1f);
                head.style.backgroundColor = new Color(0.62f, 0.27f, 0.36f, 1f);
                head.style.paddingLeft = 12; head.style.paddingRight = 12;
                head.style.borderTopLeftRadius = 6; head.style.borderTopRightRadius = 6;
                head.style.borderBottomLeftRadius = 6; head.style.borderBottomRightRadius = 6;
                panel.Add(head);

                var list = new ScrollView();
                list.name = "qol-sandbox-list";
                list.style.display = DisplayStyle.None;
                list.style.marginTop = 4;
                list.style.maxHeight = 430;
                list.style.minWidth = 210;
                list.style.backgroundColor = new Color(0.12f, 0.07f, 0.15f, 0.95f);
                list.style.paddingTop = 6; list.style.paddingBottom = 6;
                list.style.paddingLeft = 6; list.style.paddingRight = 6;
                list.style.borderTopLeftRadius = 6; list.style.borderTopRightRadius = 6;
                list.style.borderBottomLeftRadius = 6; list.style.borderBottomRightRadius = 6;
                panel.Add(list);

                root.Add(panel);
                _panel = panel; _list = list;
                Bootstrap.FileLog("sandbox: panel added");
                return;
            }
        }

        private static void Toggle()
        {
            if (_list == null) return;
            bool open = _list.style.display.value != DisplayStyle.Flex;
            _list.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) Rebuild();
        }

        private static void Rebuild()
        {
            Rows.Clear();
            if (_list == null) return;
            _list.Clear();

            AddHeader(IsRu ? "\u0411\u043b\u043e\u043a\u0438 \u0438 \u043a\u043b\u0435\u0442\u043a\u0438" : "Blocks and cells");
            foreach (var b in AllBlocks())
            {
                var block = b;
                AddRow("b:" + block.name, block.name + (block.IsBackground ? "  \u25ab" : ""),
                       () => SelectBlock(block));
            }

            AddHeader(IsRu ? "\u0420\u0443\u0434\u044b" : "Ore");
            AddRow("o:1", IsRu ? "\u0420\u0443\u0434\u0430 \u043f\u043b\u043e\u0442\u0438" : "Flesh ore", () => SelectOre(1));
            AddRow("o:2", IsRu ? "\u041c\u0438\u043d\u0435\u0440\u0430\u043b\u044c\u043d\u0430\u044f \u0440\u0443\u0434\u0430" : "Mineral ore", () => SelectOre(2));
            AddRow("o:3", IsRu ? "\u0412\u043e\u0434\u043e\u0440\u043e\u0441\u043b\u0438" : "Algae", () => SelectOre(3));

            AddHeader(IsRu ? "\u0413\u0435\u0439\u0437\u0435\u0440\u044b" : "Geysers");
            AddRow("g:0", IsRu ? "\u041a\u0438\u0441\u043b\u043e\u0442\u043d\u044b\u0439 \u0433\u0435\u0439\u0437\u0435\u0440" : "Acid geyser", () => SelectGeyser(GeyserType.Acid));
            AddRow("g:1", IsRu ? "\u0412\u043e\u0434\u043d\u044b\u0439 \u0433\u0435\u0439\u0437\u0435\u0440" : "Water geyser", () => SelectGeyser(GeyserType.Water));

            Highlight();
        }

        private static void AddHeader(string text)
        {
            var l = new Label(text);
            l.style.fontSize = 12;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = new Color(0.85f, 0.65f, 0.55f, 1f);
            l.style.marginTop = 6;
            l.style.marginBottom = 2;
            _list.Add(l);
        }

        private static void AddRow(string key, string text, Action onClick)
        {
            var row = new Button(onClick);
            row.text = text;
            row.style.height = 24;
            row.style.fontSize = 13;
            row.style.color = new Color(1f, 0.93f, 0.85f, 1f);
            row.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            row.style.borderTopWidth = 0; row.style.borderBottomWidth = 0;
            row.style.borderLeftWidth = 0; row.style.borderRightWidth = 0;
            row.style.unityTextAlign = TextAnchor.MiddleLeft;
            _list.Add(row);
            Rows[key] = row;
        }

        private static List<TerrainBlock> AllBlocks()
        {
            var seen = new HashSet<TerrainBlock>();
            var result = new List<TerrainBlock>();
            try
            {
                foreach (var b in Resources.FindObjectsOfTypeAll<TerrainBlock>())
                    if (b != null && seen.Add(b)) result.Add(b);
            }
            catch { }

            try
            {
                var cat = Resources.Load<TerrainCatalog>("TerrainCatalog");
                if (cat != null && cat.additionalBlocks != null)
                    foreach (var b in cat.additionalBlocks)
                        if (b != null && seen.Add(b)) result.Add(b);
            }
            catch { }

            return result;
        }

        private static void SelectBlock(TerrainBlock block)
        {
            if (_kind == Kind.Block && _block == block) { _kind = Kind.None; }
            else { _kind = Kind.Block; _block = block; }
            Arm();
            Highlight();
        }

        private static void SelectOre(byte id)
        {
            if (_kind == Kind.Ore && _ore == id) { _kind = Kind.None; }
            else { _kind = Kind.Ore; _ore = id; }
            Arm();
            Highlight();
        }

        private static void SelectGeyser(GeyserType type)
        {
            if (_kind == Kind.Geyser && _geyser == type) { _kind = Kind.None; }
            else { _kind = Kind.Geyser; _geyser = type; }
            Arm();
            Highlight();
        }

        private static void Arm()
        {
            _armedAt = Time.unscaledTime + 0.35f;
            Bootstrap.FileLog("sandbox: selected " + _kind + (_block != null ? " " + _block.name : ""));
        }

        private static void Clear()
        {
            _kind = Kind.None;
            _block = null;
            Highlight();
        }

        private static string CurrentKey()
        {
            switch (_kind)
            {
                case Kind.Block: return "b:" + (_block != null ? _block.name : "");
                case Kind.Ore: return "o:" + _ore;
                case Kind.Geyser: return "g:" + (int)_geyser;
                default: return null;
            }
        }

        private static void Highlight()
        {
            string key = CurrentKey();
            foreach (var kv in Rows)
            {
                bool on = key != null && kv.Key == key;
                kv.Value.style.backgroundColor = on ? new Color(0.62f, 0.27f, 0.36f, 1f) : new Color(0f, 0f, 0f, 0f);
                kv.Value.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        private static void HandleInput()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && _kind != Kind.None) { Clear(); return; }

            if (_kind == Kind.None) return;
            if (Time.unscaledTime < _armedAt) return;

            if (kb != null && kb.ctrlKey.isPressed)
            {
                float scroll = InputHandler.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    int next = Mathf.Clamp(_size + (scroll > 0f ? 1 : -1), MinSize, MaxSize);
                    if (next != _size) { _size = next; Bootstrap.FileLog("sandbox: size " + _size); }
                }
            }

            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.rightButton.wasPressedThisFrame) { Clear(); return; }
            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (InputHandler.IsFocussingUI()) return;

            var cam = Camera.main;
            if (cam == null) return;
            Vector3 w = cam.ScreenToWorldPoint(InputHandler.MousePosition);

            try
            {
                switch (_kind)
                {
                    case Kind.Block: PlaceBlock(new Vector2(w.x, w.y)); break;
                    case Kind.Ore: PlaceOre(new Vector2(w.x, w.y)); break;
                    case Kind.Geyser: PlaceGeyser(w); break;
                    case Kind.Erase: EraseOre(new Vector2(w.x, w.y)); break;
                    case Kind.EraseGeyser: EraseGeyser(w); break;
                }
            }
            catch (Exception e) { Bootstrap.FileLog("sandbox place error: " + e.Message); }
        }

        private static void PlaceBlock(Vector2 pos)
        {
            int placed;
            if (_block.IsBackground)
                placed = Services.Get<TerrainBackground>().SetBackground(pos, _block, _size);
            else
                placed = Services.Get<Terrain>().SetTerrain(pos, _block, _size);
            Bootstrap.FileLog("sandbox: " + _block.name + " " + _size + "x" + _size + " at " +
                              Mathf.RoundToInt(pos.x) + "," + Mathf.RoundToInt(pos.y) + " cells=" + placed);
        }

        private static readonly string[] OreSheets =
        {
            "Terrain/Ore/FleshOreTileSheet",
            "Terrain/Ore/MineralOreTileSheet",
            "Terrain/Ore/AlgaeOreTileSheet"
        };

        private static void PlaceOre(Vector2 pos)
        {
            TerrainBackground tb;
            if (!Services.TryGet<TerrainBackground>(out tb) || tb == null) return;

            var origin = tb.WorldToOreCell(pos);
            if (Time.unscaledTime < _nextPlace) return;
            _nextPlace = Time.unscaledTime + 0.15f;

            int half = (_size - 1) / 2;
            var worldCells = new List<int2>();
            for (int dx = -half; dx < _size - half; dx++)
            {
                for (int dy = -half; dy < _size - half; dy++)
                {
                    int x = origin.x + dx;
                    int y = origin.y + dy;
                    if (TerrainOre.Id(x, y) == _ore) continue;   // already there
                    TerrainOre.Set(x, y, _ore);
                    worldCells.Add(tb.CellToWorldCell(new Cell(x, y)));
                }
            }
            if (worldCells.Count == 0) return;

            var sheet = Resources.Load<OreTileSheetDefinition>(OreSheets[Mathf.Clamp(_ore - 1, 0, 2)]);
            if (sheet == null) { Bootstrap.FileLog("sandbox: ore sheet missing"); return; }

            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            var arr = new NativeArray<int2>(worldCells.Count, Allocator.Temp);
            for (int i = 0; i < worldCells.Count; i++) arr[i] = worldCells[i];
            OreTileSpawner.SpawnTiles(em, sheet, arr);
            arr.Dispose();

            Bootstrap.FileLog("sandbox: ore " + _ore + " " + _size + "x" + _size + " at " + origin.x + "," + origin.y);
        }

        private static void EraseOre(Vector2 pos)
        {
            TerrainBackground tb;
            if (!Services.TryGet<TerrainBackground>(out tb) || tb == null) return;

            var origin = tb.WorldToOreCell(pos);
            int half = (_size - 1) / 2;
            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            int cleared = 0;
            for (int dx = -half; dx < _size - half; dx++)
            {
                for (int dy = -half; dy < _size - half; dy++)
                {
                    int x = origin.x + dx;
                    int y = origin.y + dy;
                    if (TerrainOre.Id(x, y) == 0) continue;
                    TerrainOreTiles.ClearCell(em, new Cell(x, y));
                    cleared++;
                }
            }
            Bootstrap.FileLog("sandbox: erased " + cleared + " ore cells at " + origin.x + "," + origin.y);
        }

        private static readonly List<Entity> Geysers = new List<Entity>();

        private static void EraseGeyser(Vector3 world)
        {
            TerrainBackground tb;
            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            Entity best = Entity.Null;
            float bestDist = 4f;

            for (int i = Geysers.Count - 1; i >= 0; i--)
            {
                var e = Geysers[i];
                if (e == Entity.Null || !em.Exists(e)) { Geysers.RemoveAt(i); continue; }
                var t = em.GetComponentData<LocalTransform>(e);
                float d = Vector2.Distance(new Vector2(t.Position.x, t.Position.y), new Vector2(world.x, world.y));
                if (d < bestDist) { bestDist = d; best = e; }
            }

            if (best == Entity.Null) { Bootstrap.FileLog("sandbox: no geyser near cursor"); return; }
            em.DestroyEntity(best);
            Geysers.Remove(best);
            Bootstrap.FileLog("sandbox: geyser removed");
        }

        private static void PlaceGeyser(Vector3 world)
        {
            int itemId = TerrainGeysers.ItemIdOf(_geyser);
            List<Entity> modules = ItemToModuleSystem.GetModulesFromItem(itemId);
            if (modules == null || modules.Count == 0) { Bootstrap.FileLog("sandbox: no geyser prefab for " + _geyser); return; }

            var em = World.DefaultGameObjectInjectionWorld.EntityManager;
            Entity entity = em.Instantiate(modules[0]);
            em.SetComponentData(entity, LocalTransform.FromPosition(new float3(world.x, world.y, 0.35f)));
            Geysers.Add(entity);
            Bootstrap.FileLog("sandbox: geyser " + _geyser + " at " + Mathf.RoundToInt(world.x) + "," + Mathf.RoundToInt(world.y));
        }
    }
}
