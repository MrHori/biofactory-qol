using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UIElements;
using Biofactory.Environment;
using Biofactory.Simulation;
using Biofactory.Presentation;

namespace TerraformToolTiers
{
    public static class Bootstrap
    {
        internal static string LogPath = "TerraformTiers.log";

        internal static void FileLog(string msg)
        {
            try { System.IO.File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine); }
            catch { }
        }

        public static void Init()
        {
            try
            {
                LogPath = System.IO.Path.Combine(Application.persistentDataPath, "TerraformTiers.log");
                // the codex always follows the real unlock rules: no "show everything" switch
                try { SettingsValues.SetInt(CodexHidden.Key, 0); } catch { }
                if (Host.Instance != null) return;
                var go = new GameObject("TerraformTiersHost");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<Host>();
                FileLog("bootstrap ok");
            }
            catch (Exception e) { FileLog("bootstrap FAILED: " + e); }
        }
    }

    public class Host : MonoBehaviour
    {
        public static Host Instance;
        private bool _injected;
        private static bool _blobDone;
        private float _nextUiRefresh;

        internal static void Log(string msg)
        {
            Bootstrap.FileLog(msg);
            try { Debug.Log("[TerraformTiers] " + msg); } catch { }
        }

        private static readonly (int size, string guid, string ru, string en)[] Tiers =
        {
            (6,  "b7f3e0d2-1c11-4a51-9c40-8a0f1e0a0001", "\u0418\u043d\u0441\u0442\u0440\u0443\u043c\u0435\u043d\u0442 \u0442\u0435\u0440\u0440\u0430\u0444\u043e\u0440\u043c\u0438\u0440\u043e\u0432\u0430\u043d\u0438\u044f (6\u00d76)", "Terraforming Tool (6\u00d76)"),
            (12, "b7f3e0d2-1c11-4a51-9c40-8a0f1e0a0002", "\u0418\u043d\u0441\u0442\u0440\u0443\u043c\u0435\u043d\u0442 \u0442\u0435\u0440\u0440\u0430\u0444\u043e\u0440\u043c\u0438\u0440\u043e\u0432\u0430\u043d\u0438\u044f (12\u00d712)", "Terraforming Tool (12\u00d712)"),
            (25, "b7f3e0d2-1c11-4a51-9c40-8a0f1e0a0003", "\u0418\u043d\u0441\u0442\u0440\u0443\u043c\u0435\u043d\u0442 \u0442\u0435\u0440\u0440\u0430\u0444\u043e\u0440\u043c\u0438\u0440\u043e\u0432\u0430\u043d\u0438\u044f (25\u00d725)", "Terraforming Tool (25\u00d725)"),
        };

        private void Awake() { Instance = this; }

        private void LateUpdate()
        {
            BrushResize.LateTick();
        }

        private void Update()
        {
            PatchCamera();
            UiTools.Tick();
            QoLSettings.Tick();
            ClipboardKeeper.Tick();
            CodexTheme.Tick();
            ResourcePanel.Tick();
            BrushResize.TickZoom();
            BrushResize.Tick();
            WorldSizeExtra.Tick();
            MenuFilter.Tick();
            Sandbox.Tick();
            SandboxState.Tick();
            SandboxUnlock.Tick();

            if (!_injected)
            {
                try
                {
                    if (Services.TryGet<DataRegistryManager>(out var mgr) && mgr != null && mgr.dataRegistry != null)
                    {
                        Inject(mgr);
                        _injected = true;
                        DumpTerrain();
                    }
                }
                catch (Exception e) { Log("inject error: " + e); _injected = true; }
                return;
            }

            if (!_blobDone)
            {
                try
                {
                    if (DataRegistryAccess.TryGet(out _)) { RebuildBlob(); _blobDone = true; }
                }
                catch (Exception e) { Log("blob error: " + e); _blobDone = true; }
            }

            if (Time.time >= _nextUiRefresh)
            {
                _nextUiRefresh = Time.time + 2f;
                TrySandboxMenu();
                EnsureMenuRecipes();
            if (Time.time < 300f) RefreshUi();
            }
        }

        private static bool _sandboxInjected;
        private static string _sandboxWorld;
        private static object _lastRegistry;

        private static float _nextSandboxDiag;

        /// <summary>Sandbox items need the save name, which is only known once the world is loaded.</summary>
        private static void TrySandboxMenu()
        {
            try
            {
                bool regOk = Services.TryGet<DataRegistryManager>(out var mgr) && mgr != null && mgr.dataRegistry != null;
                if (Time.unscaledTime >= _nextSandboxDiag)
                {
                    _nextSandboxDiag = Time.unscaledTime + 5f;
                    Log("sandbox diag: registry=" + regOk + " save='" + SandboxState.SaveName + "' enabled=" + SandboxState.Enabled + " injected=" + _sandboxInjected);
                }
                if (!regOk) return;

                // another world means another registry and another sandbox decision
                string world = SandboxState.SaveName;
                if (world != _sandboxWorld || !ReferenceEquals(mgr.dataRegistry, _lastRegistry))
                {
                    _sandboxWorld = world;
                    _lastRegistry = mgr.dataRegistry;
                    _sandboxInjected = false;
                    SandboxUnlock.Reset();
                    Log("sandbox: new world instance '" + world + "', re-checking");
                }

                if (_sandboxInjected) return;
                if (!SandboxState.Enabled) return;

                SandboxMenu.Inject(mgr, Log, (recipe, anchor) =>
                {
                    ModRecipes.Add(recipe);
                    if (anchor != null) Anchors[recipe] = anchor;
                });
                _sandboxInjected = true;
                _menuRecipesDone = false;   // re-run the menu injection with the new entries
                _blobDone = false;          // the blob was built before these items existed
                Log("sandbox: menu injection done");
            }
            catch (Exception e) { Log("sandbox menu error: " + e.Message); _sandboxInjected = true; }
        }

        private static bool _menuRecipesDone;

        private static void EnsureMenuRecipes()
        {
            if (_menuRecipesDone || BaseRecipe == null || ModRecipes.Count == 0) return;
            try
            {
                bool any = false;
                foreach (var cmr in Resources.FindObjectsOfTypeAll<CraftingModuleRecipes>())
                {
                    if (cmr == null || cmr.availableRecipes == null) continue;
                    if (!cmr.availableRecipes.Contains(BaseRecipe)) continue;
                    var ordered = ModRecipes
                        .Where(r => r != null && !cmr.availableRecipes.Contains(r))
                        .OrderBy(r => Anchors.ContainsKey(r) ? 1 : 0)
                        .ThenBy(r => r.output.Count > 0 && r.output[0].item != null ? r.output[0].item.brushSize : 0)
                        .ToList();
                    int at = cmr.availableRecipes.IndexOf(BaseRecipe) + 1;
                    foreach (var r in ordered)
                    {
                        Recipe anchor;
                        if (Anchors.TryGetValue(r, out anchor) && anchor != null && cmr.availableRecipes.Contains(anchor))
                            cmr.availableRecipes.Insert(cmr.availableRecipes.IndexOf(anchor) + 1, r);
                        else
                            cmr.availableRecipes.Insert(at++, r);
                        any = true;
                    }
                    ReorderCells(cmr);
                }
                if (any)
                {
                    _menuRecipesDone = true;
                    Log("menu: mod recipes registered (" + ModRecipes.Count + ")");
                    RefreshUi();
                }
            }
            catch (Exception e) { Log("menu error: " + e.Message); }
        }

        internal static bool IsModRecipe(Recipe recipe)
        {
            return recipe != null && ModRecipes.Contains(recipe);
        }

        private static void ReorderCells(CraftingModuleRecipes cmr)
        {
            try
            {
                var flesh = Cells.FleshTileRecipe;
                var anchor = Cells.CellGroupAnchor;
                if (flesh == null || anchor == null || flesh == anchor) return;
                int from = cmr.availableRecipes.IndexOf(flesh);
                int to = cmr.availableRecipes.IndexOf(anchor);
                if (from < 0 || to < 0) return;

                // Right after the bone block: "... Block of bone | Cell of flesh | Cell of dirt | biome cells"
                int target = Mathf.Clamp(to, 0, cmr.availableRecipes.Count);
                if (from < target) target--;
                if (from == target) return;

                cmr.availableRecipes.RemoveAt(from);
                cmr.availableRecipes.Insert(target, flesh);
                Log("menu: flesh tile moved in front of the cells");
            }
            catch (Exception e) { Log("menu reorder error: " + e.Message); }
        }

        private static void RefreshUi()
        {
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<BuildMenuUIController>())
                {
                    if (c == null) continue;
                    var m = c.GetType().GetMethod("RefreshRecipeLists", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    m?.Invoke(c, null);
                }
            }
            catch { }
        }

        private static readonly List<Recipe> ModRecipes = new List<Recipe>();
        private static readonly Dictionary<Recipe, Recipe> Anchors = new Dictionary<Recipe, Recipe>();
        private static Recipe BaseRecipe;

        private static void Inject(DataRegistryManager manager)
        {
            var reg = manager.dataRegistry;
            if (reg == null || reg.items == null) return;

            Item baseItem = reg.items
                .Where(i => i != null && i.itemCategory == ItemCategory.Terraforming && i.brushSize > 1)
                .OrderByDescending(i => i.brushSize)
                .FirstOrDefault();
            if (baseItem == null) { Log("base tool not found"); return; }

            int baseSize = Mathf.Max(1, baseItem.brushSize);
            if (reg.recipes == null) reg.recipes = new List<Recipe>();

            var tableRef = baseItem.ItemName != null ? baseItem.ItemName.TableReference : default;
            var descTableRef = baseItem.ItemDescription != null ? baseItem.ItemDescription.TableReference : default;
            BaseRecipe = baseItem.craftingRecipe;
            int baseRecipeIdx = baseItem.craftingRecipe != null ? reg.recipes.IndexOf(baseItem.craftingRecipe) : -1;

            foreach (var tier in Tiers)
            {
                int newId = IdAsset.FromGuid(tier.guid);
                if (reg.items.Any(i => i != null && i.GetID() == newId)) continue;

                Item item = UnityEngine.Object.Instantiate(baseItem);
                item.name = "TerraformTool_" + tier.size + "x" + tier.size;
                SetPrivate(item, "id", newId);
                item.brushSize = tier.size;
                item.itemCategory = ItemCategory.Terraforming;
                item.itemSubCategory = baseItem.itemSubCategory;
                item.modulePrefabs = new GameObject[0];
                item.terrainBlock = null;

                string nameKey = "mod.terraform." + tier.size + ".name";
                string descKey = "mod.terraform." + tier.size + ".desc";
                string descRu = "\u0418\u043d\u0441\u0442\u0440\u0443\u043c\u0435\u043d\u0442-\u043a\u0438\u0441\u0442\u044c " + tier.size + " \u043d\u0430 " + tier.size + " \u0434\u043b\u044f \u0432\u044b\u0435\u043c\u043a\u0438 \u0433\u0440\u0443\u043d\u0442\u0430.\n\u041f\u043e\u0437\u0432\u043e\u043b\u044f\u0435\u0442 \u0440\u0430\u0441\u0448\u0438\u0440\u044f\u0442\u044c \u043c\u0435\u0441\u0442\u043e \u0434\u043b\u044f \u0432\u044b\u0440\u0430\u0449\u0438\u0432\u0430\u043d\u0438\u044f.";
                string descEn = "A " + tier.size + "x" + tier.size + " brush tool for digging out soil.\nLets you expand the growing area.";

                AddLocalizedEntry(tableRef, nameKey, tier.ru, tier.en);
                AddLocalizedEntry(descTableRef != default ? descTableRef : tableRef, descKey, descRu, descEn);

                item.ItemName = new LocalizedString(tableRef, nameKey);
                item.ItemDescription = new LocalizedString(descTableRef != default ? descTableRef : tableRef, descKey);

                if (baseItem.craftingRecipe != null)
                {
                    var recipe = UnityEngine.Object.Instantiate(baseItem.craftingRecipe);
                    recipe.name = "Recipe_TerraformTool_" + tier.size + "x" + tier.size;
                    SetPrivate(recipe, "id", IdAsset.FromGuid(tier.guid + "-recipe"));
                    recipe.output = new List<Ingredient> { new Ingredient { item = item, amount = 1 } };
                    float ratio = (float)(tier.size * tier.size) / (baseSize * baseSize);
                    var inputs = new List<Ingredient>();
                    foreach (var ing in recipe.input)
                    {
                        if (ing == null || ing.item == null) continue;
                        inputs.Add(new Ingredient { item = ing.item, amount = Mathf.Max(1, Mathf.RoundToInt(ing.amount * ratio)) });
                    }
                    recipe.input = inputs;
                    string recipeNameKey = "mod.terraform." + tier.size + ".recipe";
                    AddLocalizedEntry(tableRef, recipeNameKey, tier.ru, tier.en);
                    recipe.RecipeName = new LocalizedString(tableRef, recipeNameKey);
                    item.craftingRecipe = recipe;
                    if (baseRecipeIdx >= 0) { reg.recipes.Insert(baseRecipeIdx + 1, recipe); baseRecipeIdx++; }
                    else reg.recipes.Add(recipe);
                    ModRecipes.Add(recipe);
                    Log("recipe " + tier.size + ": " + string.Join(", ", inputs.Select(x => x.item.name + " x" + x.amount)));
                }

                reg.items.Add(item);
                Log("added item " + tier.size + "x" + tier.size + " id=" + newId);
            }

            Cells.Inject(manager, Log, (recipe, anchor) =>
            {
                ModRecipes.Add(recipe);
                if (anchor != null) Anchors[recipe] = anchor;
            });

            RebuildManagedDictionaries(manager);
            Log("registry now " + reg.items.Count + " items");
        }

        private static void RebuildManagedDictionaries(DataRegistryManager manager)
        {
            var reg = manager.dataRegistry;
            var itemsDict = new Dictionary<int, Item>();
            var itemsByName = new Dictionary<string, Item>();
            var recipesDict = new Dictionary<int, Recipe>();
            foreach (var it in reg.items)
            {
                if (it == null) continue;
                itemsDict[it.GetID()] = it;
                if (!itemsByName.ContainsKey(it.name)) itemsByName[it.name] = it;
            }
            foreach (var r in reg.recipes) { if (r != null) recipesDict[r.GetID()] = r; }
            SetPrivate(manager, "itemsDict", itemsDict);
            SetPrivate(manager, "itemsByName", itemsByName);
            SetPrivate(manager, "recipesDict", recipesDict);
        }

        /// <summary>
        /// One-shot diagnostic: what terrain blocks exist and which of them are
        /// reachable from the build menu (item + recipe).
        /// </summary>
        private static void DumpTerrain()
        {
            try
            {
                var mgr = Services.Get<DataRegistryManager>();
                var reg = mgr != null ? mgr.dataRegistry : null;
                if (reg == null) { Log("dump: no registry"); return; }
                Log("dump: items=" + reg.items.Count + " recipes=" + reg.recipes.Count);

                foreach (var it in reg.items)
                {
                    if (it == null || it.terrainBlock == null) continue;
                    var r = it.craftingRecipe;
                    string cost = "";
                    if (r != null && r.input != null)
                        cost = string.Join(", ", r.input.Where(x => x != null && x.item != null)
                                                       .Select(x => x.item.name + " x" + x.amount));
                    Log("dump: terrain item '" + it.name + "' id=" + it.GetID()
                        + " cat=" + it.itemCategory + " brush=" + it.brushSize
                        + " block='" + it.terrainBlock.name + "' bg=" + it.terrainBlock.IsBackground
                        + " recipe=" + (r != null ? r.name : "-") + " in=[" + cost + "]");
                }

                foreach (var b in Resources.FindObjectsOfTypeAll<TerrainBlock>())
                {
                    if (b == null) continue;
                    Log("dump: block '" + b.name + "' bg=" + b.IsBackground
                        + " mine=" + b.CanBeMined + " indestr=" + b.IsIndestructible + " norefund=" + b.NoRefund);
                }

                var cat = Resources.Load<TerrainCatalog>("TerrainCatalog");
                if (cat == null) { Log("dump: no TerrainCatalog"); return; }
                if (cat.additionalBlocks == null) { Log("dump: catalog empty"); return; }
                foreach (var b in cat.additionalBlocks)
                    if (b != null) Log("dump: catalog block '" + b.name + "' bg=" + b.IsBackground);
            }
            catch (Exception e) { Log("dump error: " + e.Message); }
        }

        private static void SetPrivate(object target, string field, object value)
        {
            var f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null)
            {
                var t = target.GetType();
                while (t != null && f == null)
                {
                    f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                    t = t.BaseType;
                }
            }
            if (f == null) throw new MissingFieldException(target.GetType().Name, field);
            f.SetValue(target, value);
        }

        internal static void AddLocalizedEntry(TableReference tableRef, string key, string ru, string en)
        {
            try
            {
                var db = LocalizationSettings.StringDatabase;
                if (db == null) return;
                foreach (var locale in LocalizationSettings.AvailableLocales.Locales)
                {
                    var table = db.GetTable(tableRef, locale);
                    if (table == null) continue;
                    string text = locale.Identifier.Code != null && locale.Identifier.Code.StartsWith("ru") ? ru : en;
                    try
                    {
                        var entry = table.GetEntry(key);
                        if (entry == null) table.AddEntry(key, text);
                        else entry.Value = text;
                    }
                    catch { try { table.AddEntry(key, text); } catch { } }
                }
            }
            catch (Exception e) { Log("localization failed: " + e.Message); }
        }

        private void RebuildBlob()
        {
            var manager = Services.Get<DataRegistryManager>();
            if (manager == null || manager.dataRegistry == null) return;
            var reg = manager.dataRegistry;
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return;
            var em = world.EntityManager;
            var query = em.CreateEntityQuery(ComponentType.ReadOnly<DataRegistrySingletonComponent>());
            if (query.CalculateEntityCount() != 1) { query.Dispose(); return; }
            var entity = query.GetSingletonEntity();
            var comp = em.GetComponentData<DataRegistrySingletonComponent>(entity);
            query.Dispose();

            var builder = new BlobBuilder(Allocator.Temp);
            ref var root = ref builder.ConstructRoot<DataRegistryBlob>();

            var items = builder.Allocate(ref root.items, reg.items.Count);
            for (int i = 0; i < reg.items.Count; i++) items[i] = new ItemData(reg.items[i]);

            var recipes = builder.Allocate(ref root.recipes, reg.recipes.Count);
            for (int i = 0; i < reg.recipes.Count; i++)
            {
                var r = reg.recipes[i];
                ref var rd = ref recipes[i];
                rd.recipeID = r.GetID();
                rd.recipeCategory = r.RecipeCategory;
                rd.recipeDuration = r.recipeDuration;
                rd.moduleProducingThisRecipeID = r.moduleProducingThisRecipe != null ? r.moduleProducingThisRecipe.GetID() : 0;
                rd.energyProduced = r.energyProduced;
                int inCount = r.input != null ? r.input.Count : 0;
                var inArr = builder.Allocate(ref rd.inputIngredients, inCount);
                for (int j = 0; j < inCount; j++) inArr[j] = new IngredientData(r.input[j]);
                int outCount = r.output != null ? r.output.Count : 0;
                var outArr = builder.Allocate(ref rd.outputIngredients, outCount);
                for (int j = 0; j < outCount; j++) outArr[j] = new IngredientData(r.output[j]);
            }

            int sheetCount = reg.spriteSheets != null ? reg.spriteSheets.Count : 0;
            var sheets = builder.Allocate(ref root.spriteSheets, sheetCount);
            for (int i = 0; i < sheetCount; i++)
            {
                var s = reg.spriteSheets[i];
                sheets[i].spriteSheetID = s.GetID();
                sheets[i].textureSize = new int2(s.textureSize.x, s.textureSize.y);
                sheets[i].moduleSize = new int2(s.moduleSize.x, s.moduleSize.y);
                sheets[i].moduleOffset = new int2(s.moduleOffset.x, s.moduleOffset.y);
                int animCount = s.animations != null ? s.animations.Count : 0;
                var anims = builder.Allocate(ref sheets[i].animations, animCount);
                for (int a = 0; a < animCount; a++)
                {
                    var an = s.animations[a];
                    int frameCount = an.frames != null ? an.frames.Count : 0;
                    var frames = builder.Allocate(ref anims[a].frames, frameCount);
                    for (int f = 0; f < frameCount; f++)
                    {
                        var fr = an.frames[f];
                        frames[f] = new SpriteFrameData
                        {
                            spriteIndex = fr.spriteIndex,
                            matrix = fr.matrix,
                            bounds = new float4(fr.bounds.x, fr.bounds.y, fr.bounds.width, fr.bounds.height),
                            offsets = fr.offsets,
                            rotate = fr.rotate,
                            origin = fr.origin
                        };
                    }
                }
            }

            var itemsById = builder.AllocateHashMap(ref root.itemsById, reg.items.Count);
            for (int i = 0; i < reg.items.Count; i++) itemsById.TryAdd(reg.items[i].GetID(), i);
            var recipesById = builder.AllocateHashMap(ref root.recipesById, reg.recipes.Count);
            for (int i = 0; i < reg.recipes.Count; i++) recipesById.TryAdd(reg.recipes[i].GetID(), i);
            var sheetsById = builder.AllocateHashMap(ref root.spriteSheetsById, Mathf.Max(1, sheetCount));
            for (int i = 0; i < sheetCount; i++) sheetsById.TryAdd(reg.spriteSheets[i].GetID(), i);

            var newBlob = builder.CreateBlobAssetReference<DataRegistryBlob>(Allocator.Persistent);
            builder.Dispose();
            comp.dataRegistry = newBlob;
            em.SetComponentData(entity, comp);
            Log("blob rebuilt: " + reg.items.Count + " items, " + reg.recipes.Count + " recipes");
        }


        private static bool _cursorApplied;
        private static Texture2D _cursorTex;

        private static void PatchCursor()
        {
            if (_cursorApplied) return;
            try
            {
                var cfg = Resources.Load<SoftwareCursorConfig>("SoftwareCursorConfig");
                if (cfg == null) return;
                if (_cursorTex == null)
                {
                    var path = System.IO.Path.Combine(Application.persistentDataPath, "cursor.png");
                    if (!System.IO.File.Exists(path)) return;
                    var bytes = System.IO.File.ReadAllBytes(path);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!tex.LoadImage(bytes)) return;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    _cursorTex = tex;
                }
                var field = typeof(SoftwareCursorConfig).GetField("defaultCursor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field == null) { Log("cursor: field not found"); _cursorApplied = true; return; }
                var orig = field.GetValue(cfg) as Texture2D;
                if (orig != null) Log("cursor: vanilla size " + orig.width + "x" + orig.height);
                try
                {
                    var spike = Resources.FindObjectsOfTypeAll<SoftwareCursorSpike>();
                    foreach (var sp in spike)
                    {
                        var fx = typeof(SoftwareCursorSpike).GetField("_lastDpiScaleX", BindingFlags.Instance | BindingFlags.NonPublic);
                        var fy = typeof(SoftwareCursorSpike).GetField("_lastDpiScaleY", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (fx != null && fy != null) Log("cursor: dpi " + fx.GetValue(sp) + " x " + fy.GetValue(sp));
                    }
                }
                catch { }
                field.SetValue(cfg, _cursorTex);
                _cursorApplied = true;
                Log("cursor: custom applied (" + _cursorTex.width + "x" + _cursorTex.height + ")");
            }
            catch (Exception e) { Log("cursor error: " + e.Message); _cursorApplied = true; }
        }


        private static bool _cameraPatched;
        private static bool _boundsLogged;
        private static float _nextCamCheck;

        private static void PatchCamera()
        {
            try
            {
                if (Time.time < _nextCamCheck) return;
                _nextCamCheck = Time.time + 2f;
                var cam = UnityEngine.Object.FindObjectOfType<CameraController>();
                if (cam == null) return;
                cam.minZoom = 0.5f;
                cam.maxZoom = 500f;
                cam.moveSpeed = 1f;
                var terrainField = typeof(CameraController).GetField("_terrain", BindingFlags.Instance | BindingFlags.NonPublic);
                if (terrainField != null && terrainField.GetValue(cam) != null)
                {
                    terrainField.SetValue(cam, null);
                    if (!_boundsLogged) { _boundsLogged = true; Log("camera: map bounds clamp disabled"); }
                }
                if (!_cameraPatched) { _cameraPatched = true; Log("camera: zoom " + cam.minZoom + ".." + cam.maxZoom); }
            }
            catch (Exception e) { Log("camera error: " + e.Message); }
        }
    }

    public static class UiTools
    {
        private static readonly HashSet<int> Patched = new HashSet<int>();
        private static readonly Dictionary<int, VisualElement[]> Bars = new Dictionary<int, VisualElement[]>();
        private static string _lang = "";

        private static string CurrentLang()
        {
            try
            {
                var loc = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale;
                return loc != null ? loc.Identifier.Code : "en";
            }
            catch { return "en"; }
        }

        private static bool IsRu => (CurrentLang() ?? "en").StartsWith("ru");

        private static void UpdateLabels()
        {
            foreach (var kv in Bars)
            {
                var bar = kv.Value[0];
                if (bar == null) continue;
                var buttons = new List<Button>();
                foreach (var child in bar.Children())
                    if (child is Button b) buttons.Add(b);
                if (buttons.Count >= 2)
                {
                    buttons[0].text = IsRu ? "\u0421\u043e\u0440\u0442\u0438\u0440\u043e\u0432\u0430\u0442\u044c" : "Sort";
                    buttons[1].text = IsRu ? "\u041e\u0447\u0438\u0441\u0442\u0438\u0442\u044c" : "Clear";
                }
            }
        }
        private static PropertyInfo _rootProp;
        private static float _nextTick;

        public static void Tick()
        {
            if (Time.time < _nextTick) return;
            _nextTick = Time.time + 0.5f;
            try
            {
                HideHints();
                foreach (var c in UnityEngine.Object.FindObjectsOfType<InventoryUIController>())
                {
                    if (c == null || !c.IsOpen) continue;
                    int id = c.GetInstanceID();
                    if (!Patched.Contains(id) && AddButtons(c, id)) Patched.Add(id);
                }
                Reposition();
            }
            catch { }
        }

        private static void HideHints()
        {
            try
            {
                var go = GameObject.Find("ControlsHints");
                if (go != null && go.activeSelf) go.SetActive(false);

                foreach (var d in UnityEngine.Object.FindObjectsOfType<UIDocument>())
                {
                    var r = d != null ? d.rootVisualElement : null;
                    if (r == null) continue;

                    var side = r.Q("controls-side");
                    if (side != null && side.style.display.value != DisplayStyle.None)
                        side.style.display = DisplayStyle.None;

                    var barPanel = r.Q("controls-bar-panel");
                    if (barPanel != null && barPanel.style.display.value != DisplayStyle.None)
                        barPanel.style.display = DisplayStyle.None;


                    var selTools = r.Q("selection-tools");
                    if (selTools != null && selTools.style.display.value != DisplayStyle.None)
                        selTools.style.display = DisplayStyle.None;

                    foreach (var g in r.Query<VisualElement>(className: "input-glyph").ToList())
                    {
                        if (g != null && g.style.display.value != DisplayStyle.None)
                            g.style.display = DisplayStyle.None;
                    }
                }
            }
            catch { }
        }

        private static bool AddButtons(InventoryUIController c, int id)
        {
            if (_rootProp == null)
                _rootProp = typeof(PersistentWindow).GetProperty("Root", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (_rootProp == null) return false;
            var root = _rootProp.GetValue(c) as VisualElement;
            if (root == null) return false;
            var slots = root.Q("slot-container");
            if (slots == null) return false;

            var bar = new VisualElement();
            bar.style.position = Position.Absolute;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.right = 8;
            bar.style.top = 8;
            bar.Add(MakeButton("\u0421\u043e\u0440\u0442\u0438\u0440\u043e\u0432\u0430\u0442\u044c", SortInventory));
            bar.Add(MakeButton("\u041e\u0447\u0438\u0441\u0442\u0438\u0442\u044c", ClearInventory));
            root.Add(bar);
            Bars[id] = new[] { bar, root, slots };
            Bootstrap.FileLog("inventory: buttons added");
            return true;
        }

        private static void Reposition()
        {
            foreach (var kv in Bars)
            {
                var bar = kv.Value[0];
                var slots = kv.Value[2];
                if (bar == null || slots == null) continue;
                var r = slots.worldBound;
                if (r.width <= 0f) continue;
                float w = bar.resolvedStyle.width;
                if (float.IsNaN(w) || w <= 0f) w = 300f;
                bar.style.left = Mathf.Max(r.xMin, r.xMin + r.width - w - 8f);
                bar.style.top = r.yMax + 6f;
                var lang = CurrentLang();
                if (lang != _lang) { _lang = lang; UpdateLabels(); }
            }
        }

        private static Button MakeButton(string text, Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.style.marginRight = 6;
            b.style.paddingLeft = 10; b.style.paddingRight = 10;
            b.style.paddingTop = 4; b.style.paddingBottom = 4;
            b.style.fontSize = 14;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.color = new Color(1f, 0.93f, 0.85f, 1f);
            b.style.backgroundColor = new Color(0.62f, 0.27f, 0.36f, 1f);
            b.style.borderTopWidth = 2; b.style.borderBottomWidth = 2;
            b.style.borderLeftWidth = 2; b.style.borderRightWidth = 2;
            b.style.borderTopColor = new Color(0.45f, 0.16f, 0.24f, 1f);
            b.style.borderBottomColor = new Color(0.45f, 0.16f, 0.24f, 1f);
            b.style.borderLeftColor = new Color(0.45f, 0.16f, 0.24f, 1f);
            b.style.borderRightColor = new Color(0.45f, 0.16f, 0.24f, 1f);
            b.style.borderTopLeftRadius = 8; b.style.borderTopRightRadius = 8;
            b.style.borderBottomLeftRadius = 8; b.style.borderBottomRightRadius = 8;
            return b;
        }

        public static void SortInventory()
        {
            try
            {
                var inv = Services.Get<Inventory>();
                var slots = inv.GetAllSlots();
                var amounts = new Dictionary<int, int>();
                foreach (var sl in slots)
                {
                    if (sl.amount <= 0 || sl.itemID == 0) continue;
                    amounts.TryGetValue(sl.itemID, out var cur);
                    amounts[sl.itemID] = cur + sl.amount;
                }
                var merged = new List<ItemSlot>();
                foreach (var kv in amounts.OrderBy(k => k.Key))
                {
                    int left = kv.Value;
                    while (left > 0)
                    {
                        int take = Mathf.Min(left, Inventory.GLOBAL_MAX_STACK_SIZE);
                        merged.Add(new ItemSlot { itemID = kv.Key, amount = take });
                        left -= take;
                    }
                }
                var result = new ItemSlot[slots.Length];
                for (int i = 0; i < result.Length; i++) result[i] = i < merged.Count ? merged[i] : ItemSlot.EMPTY;
                inv.ApplySlots(result);
                Bootstrap.FileLog("inventory: sorted " + merged.Count + " stacks");
            }
            catch (Exception e) { Bootstrap.FileLog("sort error: " + e.Message); }
        }

        public static void ClearInventory()
        {
            try
            {
                var inv = Services.Get<Inventory>();
                var slots = inv.GetAllSlots();
                inv.ApplySlots(new ItemSlot[slots.Length]);
                Bootstrap.FileLog("inventory: cleared");
            }
            catch (Exception e) { Bootstrap.FileLog("clear error: " + e.Message); }
        }
    }
}
