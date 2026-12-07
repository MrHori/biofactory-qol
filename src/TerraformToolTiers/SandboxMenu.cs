using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Biofactory.Environment;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace TerraformToolTiers
{
    /// <summary>
    /// Sandbox mode: every TerrainBlock (solid blocks, floor cells and the biome
    /// patches) becomes a normal entry of the build menu, so it is placed with the
    /// usual tool, Ctrl+wheel resizing included. Only active when the new game was
    /// started with the sandbox checkbox.
    /// </summary>
    public static class SandboxMenu
    {
        public static void Inject(DataRegistryManager manager, Action<string> log, Action<Recipe, Recipe> setAnchor)
        {
            try
            {
                if (!SandboxState.Enabled) return;

                var reg = manager.dataRegistry;
                if (reg == null || reg.items == null || reg.recipes == null) return;

                Item template = reg.items.FirstOrDefault(i => i != null && i.terrainBlock != null
                                                              && i.terrainBlock.IsBackground && i.craftingRecipe != null);
                if (template == null) { log("sandbox: no template item"); return; }

                int added = 0;
                Recipe sandboxAnchor = Cells.LastCellRecipe != null ? Cells.LastCellRecipe : template.craftingRecipe;
                foreach (var block in AllBlocks())
                {
                    try
                    {
                        if (block == null) continue;
                        if (!IsSandboxBlock(block)) continue;
                        if (reg.items.Any(i => i != null && i.terrainBlock == block)) continue;

                        int id = IdAsset.FromGuid(GuidOf("sandbox:" + block.name));
                        if (reg.items.Any(i => i != null && i.GetID() == id)) continue;

                        Item item = UnityEngine.Object.Instantiate(template);
                        item.name = "Sandbox_" + block.name.Replace(' ', '_');
                        SetPrivate(item, "id", id);
                        item.terrainBlock = block;
                        item.brushSize = 1;
                        var icon = BlockIcon(block);
                        if (icon != null) item.ItemTexture = icon;
                        item.itemCategory = template.itemCategory;
                        item.itemSubCategory = template.itemSubCategory;
                        item.modulePrefabs = new GameObject[0];

                        var nameTable = template.ItemName != null ? template.ItemName.TableReference : default;
                        var descTable = template.ItemDescription != null ? template.ItemDescription.TableReference : default;
                        string nameKey = "mod.sandbox." + id + ".name";
                        string descKey = "mod.sandbox." + id + ".desc";
                        Host.AddLocalizedEntry(nameTable, nameKey, block.name, block.name);
                        string descRu = (block.IsBackground || block.name.StartsWith("BiomePatch") || block.name.StartsWith("Dirt Background"))
                            ? "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0441\u0442\u0430\u0432\u0438\u0442 \u0446\u0432\u0435\u0442\u043d\u0443\u044e \u043a\u043b\u0435\u0442\u043a\u0443 \u043f\u043e\u043b\u0430 (" + block.name + "). \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e."
                            : "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0441\u0442\u0430\u0432\u0438\u0442 \u0431\u043b\u043e\u043a \u0442\u0435\u0440\u0440\u0435\u0439\u043d\u0430 (" + block.name + "). \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.";
                        string descEn = "Sandbox: places terrain block " + block.name + ". Free.";
                        Host.AddLocalizedEntry(descTable != default ? descTable : nameTable, descKey, descRu, descEn);

                        item.ItemName = new LocalizedString(nameTable, nameKey);
                        item.ItemDescription = new LocalizedString(descTable != default ? descTable : nameTable, descKey);

                        if (block.IsBackground || block.name.StartsWith("BiomePatch") || block.name.StartsWith("Dirt Background"))
                            Cells.RegisterBackground(block);

                        Recipe recipe = UnityEngine.Object.Instantiate(template.craftingRecipe);
                        recipe.name = "Recipe_Sandbox_" + block.name.Replace(' ', '_');
                        SetPrivate(recipe, "id", IdAsset.FromGuid(GuidOf("sandbox-recipe:" + block.name)));
                        recipe.output = new List<Ingredient> { new Ingredient { item = item, amount = 1 } };
                        recipe.input = new List<Ingredient>();   // sandbox: free
                        if (false && template.craftingRecipe.input != null)
                            foreach (var ing in template.craftingRecipe.input)
                                if (ing != null && ing.item != null)
                                    recipe.input.Add(new Ingredient { item = ing.item, amount = ing.amount });

                        string recipeKey = "mod.sandbox." + id + ".recipe";
                        Host.AddLocalizedEntry(nameTable, recipeKey, block.name, block.name);
                        recipe.RecipeName = new LocalizedString(nameTable, recipeKey);
                        item.craftingRecipe = recipe;

                        reg.items.Add(item);
                        reg.recipes.Add(recipe);
                        setAnchor(recipe, sandboxAnchor);
                        sandboxAnchor = recipe;
                        added++;
                        log("sandbox: menu item '" + block.name + "' id=" + id + " bg=" + block.IsBackground);
                    }
                    catch (Exception e) { log("sandbox: item failed for '" + (block != null ? block.name : "?") + "': " + e.Message); }
                }
                if (added > 0) log("sandbox: " + added + " entries added to the build menu");

                _specialAnchor = sandboxAnchor;
                AddSpecial(manager, template, "SandboxOre_1", "\u0420\u0443\u0434\u0430 \u043f\u043b\u043e\u0442\u0438", "Flesh ore",
                    "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0441\u0442\u0430\u0432\u0438\u0442 \u0436\u0438\u043b\u0443 \u0440\u0443\u0434\u044b \u043f\u043b\u043e\u0442\u0438. \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.",
                    "Sandbox: places a flesh ore vein. Free.", OreIcon(1), log, setAnchor);
                AddSpecial(manager, template, "SandboxOre_2", "\u041c\u0438\u043d\u0435\u0440\u0430\u043b\u044c\u043d\u0430\u044f \u0440\u0443\u0434\u0430", "Mineral ore",
                    "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0441\u0442\u0430\u0432\u0438\u0442 \u0436\u0438\u043b\u0443 \u043c\u0438\u043d\u0435\u0440\u0430\u043b\u044c\u043d\u043e\u0439 \u0440\u0443\u0434\u044b. \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.",
                    "Sandbox: places a mineral ore vein. Free.", OreIcon(2), log, setAnchor);
                AddSpecial(manager, template, "SandboxOre_3", "\u0412\u043e\u0434\u043e\u0440\u043e\u0441\u043b\u0438", "Algae",
                    "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0441\u0442\u0430\u0432\u0438\u0442 \u0436\u0438\u043b\u0443 \u0432\u043e\u0434\u043e\u0440\u043e\u0441\u043b\u0435\u0439. \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.",
                    "Sandbox: places an algae vein. Free.", OreIcon(3), log, setAnchor);
                AddSpecial(manager, template, "SandboxGeyser_0", "\u041a\u0438\u0441\u043b\u043e\u0442\u043d\u044b\u0439 \u0433\u0435\u0439\u0437\u0435\u0440", "Acid geyser",
                    "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0441\u0442\u0430\u0432\u0438\u0442 \u043a\u0438\u0441\u043b\u043e\u0442\u043d\u044b\u0439 \u0433\u0435\u0439\u0437\u0435\u0440. \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.",
                    "Sandbox: spawns an acid geyser. Free.", ItemIcon(reg, "Liquid Geyser"), log, setAnchor);
                AddSpecial(manager, template, "SandboxGeyser_1", "\u0412\u043e\u0434\u043d\u044b\u0439 \u0433\u0435\u0439\u0437\u0435\u0440", "Water geyser",
                    "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0441\u0442\u0430\u0432\u0438\u0442 \u0432\u043e\u0434\u043d\u044b\u0439 \u0433\u0435\u0439\u0437\u0435\u0440. \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.",
                    "Sandbox: spawns a water geyser. Free.", ItemIcon(reg, "Water Geyser"), log, setAnchor);
                AddSpecial(manager, template, "SandboxErase_0", "\u0423\u0434\u0430\u043b\u0438\u0442\u044c \u0440\u0443\u0434\u0443", "Erase ore",
                    "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0443\u0431\u0438\u0440\u0430\u0435\u0442 \u0440\u0443\u0434\u0443 \u0432 \u0442\u043e\u0447\u043a\u0435 (\u043f\u043b\u043e\u0449\u0430\u0434\u044c \u2014 Ctrl+\u043a\u043e\u043b\u0435\u0441\u043e). \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.",
                    "Sandbox: clears ore under the cursor. Free.", null, log, setAnchor);
                AddSpecial(manager, template, "SandboxEraseGeyser_0", "\u0423\u0434\u0430\u043b\u0438\u0442\u044c \u0433\u0435\u0439\u0437\u0435\u0440", "Erase geyser",
                    "\u041f\u0435\u0441\u043e\u0447\u043d\u0438\u0446\u0430: \u0443\u0431\u0438\u0440\u0430\u0435\u0442 \u0433\u0435\u0439\u0437\u0435\u0440 \u043f\u043e\u0434 \u043a\u0443\u0440\u0441\u043e\u0440\u043e\u043c. \u0411\u0435\u0441\u043f\u043b\u0430\u0442\u043d\u043e.",
                    "Sandbox: removes the geyser under the cursor. Free.", null, log, setAnchor);

                // sandbox means everything is free
                int freed = 0;
                foreach (var r in reg.recipes)
                {
                    if (r == null || r.input == null || r.input.Count == 0) continue;
                    r.input = new List<Ingredient>();
                    freed++;
                }
                if (freed > 0) log("sandbox: " + freed + " recipes made free");
            }
            catch (Exception e) { log("sandbox error: " + e.Message); }
        }

        /// <summary>
        /// Ore and geysers are not terrain blocks: they get a menu entry whose click is
        /// intercepted (see MenuFilter) and turned into a placement mode.
        /// </summary>
        private static void AddSpecial(DataRegistryManager manager, Item template, string key,
                                       string ru, string en, string ruDesc, string enDesc, Texture2D icon,
                                       Action<string> log, Action<Recipe, Recipe> setAnchor)
        {
            try
            {
                var reg = manager.dataRegistry;
                int id = IdAsset.FromGuid(GuidOf(key));
                if (reg.items.Any(i => i != null && i.GetID() == id)) return;

                Item item = UnityEngine.Object.Instantiate(template);
                item.name = key;
                SetPrivate(item, "id", id);
                item.terrainBlock = null;
                item.modulePrefabs = new GameObject[0];
                item.brushSize = 1;
                item.itemCategory = template.itemCategory;
                item.itemSubCategory = template.itemSubCategory;
                if (icon != null) item.ItemTexture = icon;

                var nameTable = template.ItemName != null ? template.ItemName.TableReference : default;
                var descTable = template.ItemDescription != null ? template.ItemDescription.TableReference : default;
                string nameKey = "mod.sandbox.special." + id;
                Host.AddLocalizedEntry(nameTable, nameKey, ru, en);
                Host.AddLocalizedEntry(descTable != default ? descTable : nameTable, nameKey + ".desc", ruDesc, enDesc);
                item.ItemName = new LocalizedString(nameTable, nameKey);
                item.ItemDescription = new LocalizedString(descTable != default ? descTable : nameTable, nameKey + ".desc");

                Recipe recipe = UnityEngine.Object.Instantiate(template.craftingRecipe);
                recipe.name = "Recipe_" + key;
                SetPrivate(recipe, "id", IdAsset.FromGuid(GuidOf(key + "-recipe")));
                recipe.output = new List<Ingredient> { new Ingredient { item = item, amount = 1 } };
                recipe.input = new List<Ingredient>();   // sandbox: free
                recipe.RecipeName = new LocalizedString(nameTable, nameKey);
                item.craftingRecipe = recipe;

                reg.items.Add(item);
                reg.recipes.Add(recipe);
                setAnchor(recipe, _specialAnchor != null ? _specialAnchor : template.craftingRecipe);
                _specialAnchor = recipe;
                log("sandbox: special entry '" + key + "'");
            }
            catch (Exception e) { log("sandbox: special failed '" + key + "': " + e.Message); }
        }

        private static readonly string[] OreSheets =
        {
            "Terrain/Ore/FleshOreTileSheet",
            "Terrain/Ore/MineralOreTileSheet",
            "Terrain/Ore/AlgaeOreTileSheet"
        };

        /// <summary>Icon for an ore entry: the ore tile sheet texture.</summary>
        private static Texture2D OreIcon(int id)
        {
            try
            {
                var sheet = Resources.Load<OreTileSheetDefinition>(OreSheets[Mathf.Clamp(id - 1, 0, OreSheets.Length - 1)]);
                if (sheet == null) return null;
                var field = typeof(OreTileSheetDefinition).GetField("texture",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                return field != null ? field.GetValue(sheet) as Texture2D : null;
            }
            catch { return null; }
        }

        private static Texture2D ItemIcon(DataRegistryScriptableObject reg, string name)
        {
            try
            {
                var item = reg.items.FirstOrDefault(i => i != null && i.name == name);
                return item != null ? item.ItemTexture : null;
            }
            catch { return null; }
        }

        /// <summary>Icon for a terrain block: cut the sprite out of the terrain atlas.</summary>
        public static Texture2D BlockIcon(TerrainBlock block)
        {
            try
            {
                var sprite = block != null ? block.Texture : null;
                if (sprite == null || sprite.texture == null) return null;
                var source = sprite.texture;
                var rect = sprite.textureRect;
                int w = Mathf.Max(1, Mathf.RoundToInt(rect.width));
                int h = Mathf.Max(1, Mathf.RoundToInt(rect.height));
                try
                {
                    var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    copy.SetPixels(source.GetPixels(Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), w, h));
                    copy.Apply();
                    return copy;
                }
                catch { return source; }
            }
            catch { return null; }
        }

        private static Recipe _specialAnchor;

        private static bool IsSandboxBlock(TerrainBlock block)
        {
            // skip decorative/technical blocks that would only clutter the menu
            if (block.IsIndestructible) return false;
            string n = block.name;
            if (n.StartsWith("BiomePatch") || n.StartsWith("Dirt Background") || n.StartsWith("Flesh Tile Background")) return true;
            if (n == "Dirt" || n == "Dirt2" || n == "Stone" || n == "Flesh" || n == "Bone") return true;
            if (n.StartsWith("Flesh1") || n.StartsWith("Flesh2") || n.StartsWith("Flesh3") || n.StartsWith("Flesh4")) return true;
            return false;
        }

        private static string GuidOf(string text)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] bytes = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text));
                return new Guid(bytes).ToString();
            }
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
    }
}
