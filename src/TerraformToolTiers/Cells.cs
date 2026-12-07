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
    /// Adds the cell (background tile) types that the world generator paints on
    /// the floor but the build menu cannot place.
    ///
    /// The generator writes the floor layer with "BiomePatch1".."BiomePatch8" -
    /// the coloured floor cells - while the menu only offers "Dirt Tile" and
    /// "Flesh Tile". Those patch blocks live in the background grid but their
    /// asset flag isBackground is false, so TerrainSystem would route them to the
    /// solid layer. The flag is left alone (the grids are index-addressed and the
    /// catalog append order must not shift for existing saves); instead the
    /// routing flag of the live system is overridden while our tool is selected.
    /// Every new cell costs exactly what "Dirt Tile" costs.
    /// </summary>
    public static class Cells
    {
        private static readonly (string block, string guid, string ruName, string enName, string ruDesc, string enDesc)[] Extra = BuildSpecs();

        private static (string block, string guid, string ruName, string enName, string ruDesc, string enDesc)[] BuildSpecs()
        {
            var list = new (string, string, string, string, string, string)[8];
            for (int i = 1; i <= 8; i++)
            {
                list[i - 1] = (
                    "BiomePatch" + i,
                    "b7f3e0d2-1c11-4a51-9c40-8a0f1e0a02" + i.ToString("X2"),
                    "\u041a\u043b\u0435\u0442\u043a\u0430 \u0431\u0438\u043e\u043c\u0430 " + i,
                    "Biome Tile " + i,
                    "\u0426\u0432\u0435\u0442\u043d\u0430\u044f \u043a\u043b\u0435\u0442\u043a\u0430 \u043f\u043e\u043b\u0430 (\u043f\u0430\u0442\u0447 \u0431\u0438\u043e\u043c\u0430 " + i + ").",
                    "Coloured floor cell (biome patch " + i + ").");
            }
            return list;
        }

        private static readonly HashSet<TerrainBlock> ExtraBlocks = new HashSet<TerrainBlock>();
        private static FieldInfo _placesBackgroundField;

        public static bool IsExtraCell(TerrainBlock block)
        {
            return block != null && ExtraBlocks.Contains(block);
        }

        /// <summary>
        /// "Dirt Background 2" carries isBackground = false, so TerrainSystem would
        /// route it to the solid layer. Flipping that asset flag is not an option:
        /// the terrain grids are index-addressed and the catalog append order would
        /// shift for every save. Instead the routing flag of the live system is
        /// overridden while our cell tool is selected.
        /// </summary>
        public static void ApplyRouting(Biofactory.Tools.TerrainSystem system, Item item)
        {
            if (system == null || item == null || !IsExtraCell(item.terrainBlock)) return;
            if (_placesBackgroundField == null)
                _placesBackgroundField = typeof(Biofactory.Tools.TerrainSystem)
                    .GetField("_placesBackground", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_placesBackgroundField == null) return;
            try
            {
                if (!(bool)_placesBackgroundField.GetValue(system))
                {
                    _placesBackgroundField.SetValue(system, true);
                    Host.Log("cells: background routing for '" + item.terrainBlock.name + "'");
                }
            }
            catch (Exception e) { Host.Log("cells: routing failed: " + e.Message); }
        }

        /// <param name="setAnchor">recipe -> the recipe it should be listed after in the build menu</param>
        public static void Inject(DataRegistryManager manager, Action<string> log, Action<Recipe, Recipe> setAnchor)
        {
            try
            {
                var reg = manager.dataRegistry;
                if (reg == null || reg.items == null) return;

                Item template = reg.items.FirstOrDefault(i => i != null && i.terrainBlock != null
                                                              && i.terrainBlock.IsBackground && i.craftingRecipe != null);
                if (template == null) { log("cells: no cell template"); return; }

                foreach (var spec in Extra)
                {
                    try
                    {
                        TerrainBlock block = FindBlock(spec.block);
                        if (block == null) { log("cells: block not found '" + spec.block + "'"); continue; }
                        if (reg.items.Any(i => i != null && i.terrainBlock == block))
                        {
                            log("cells: already in registry '" + spec.block + "'");
                            continue;
                        }

                        int newId = IdAsset.FromGuid(spec.guid);
                        if (reg.items.Any(i => i != null && i.GetID() == newId)) continue;

                        // Routing is overridden on the live TerrainSystem instead of
                        // touching the shared TerrainBlock asset (see ApplyRouting).
                        ExtraBlocks.Add(block);

                        Item item = UnityEngine.Object.Instantiate(template);
                        item.name = "Cell_" + spec.block.Replace(' ', '_');
                        SetPrivate(item, "id", newId);
                        item.terrainBlock = block;
                        item.brushSize = 1;
                        item.itemCategory = template.itemCategory;
                        item.itemSubCategory = template.itemSubCategory;
                        item.modulePrefabs = new GameObject[0];

                        var nameTable = template.ItemName != null ? template.ItemName.TableReference : default;
                        var descTable = template.ItemDescription != null ? template.ItemDescription.TableReference : default;
                        string nameKey = "mod.cell." + newId + ".name";
                        string descKey = "mod.cell." + newId + ".desc";
                        Host.AddLocalizedEntry(nameTable, nameKey, spec.ruName, spec.enName);
                        Host.AddLocalizedEntry(descTable != default ? descTable : nameTable, descKey, spec.ruDesc, spec.enDesc);

                        item.ItemName = new LocalizedString(nameTable, nameKey);
                        item.ItemDescription = new LocalizedString(descTable != default ? descTable : nameTable, descKey);

                        if (template.craftingRecipe != null)
                        {
                            Recipe recipe = UnityEngine.Object.Instantiate(template.craftingRecipe);
                            recipe.name = "Recipe_Cell_" + spec.block.Replace(' ', '_');
                            SetPrivate(recipe, "id", IdAsset.FromGuid(spec.guid + "-recipe"));
                            recipe.output = new List<Ingredient> { new Ingredient { item = item, amount = 1 } };
                            var inputs = new List<Ingredient>();
                            if (template.craftingRecipe.input != null)
                                foreach (var ing in template.craftingRecipe.input)
                                    if (ing != null && ing.item != null)
                                        inputs.Add(new Ingredient { item = ing.item, amount = ing.amount });
                            recipe.input = inputs;

                            string recipeKey = "mod.cell." + newId + ".recipe";
                            Host.AddLocalizedEntry(nameTable, recipeKey, spec.ruName, spec.enName);
                            recipe.RecipeName = new LocalizedString(nameTable, recipeKey);
                            item.craftingRecipe = recipe;

                            int at = reg.recipes.IndexOf(template.craftingRecipe);
                            if (at >= 0) reg.recipes.Insert(at + 1, recipe); else reg.recipes.Add(recipe);
                            setAnchor(recipe, template.craftingRecipe);
                            log("cells: recipe '" + recipe.name + "' cost " +
                                string.Join(", ", inputs.Select(x => x.item.name + " x" + x.amount)));
                        }

                        reg.items.Add(item);
                        log("cells: added '" + item.name + "' id=" + newId + " block='" + block.name + "' bg=" + block.IsBackground);
                    }
                    catch (Exception e) { log("cells: failed '" + spec.block + "': " + e.Message); }
                }
            }
            catch (Exception e) { log("cells error: " + e.Message); }
        }

        private static TerrainBlock FindBlock(string name)
        {
            try
            {
                foreach (var b in Resources.FindObjectsOfTypeAll<TerrainBlock>())
                    if (b != null && b.name == name) return b;
            }
            catch { }

            try
            {
                var cat = Resources.Load<TerrainCatalog>("TerrainCatalog");
                if (cat != null && cat.additionalBlocks != null)
                    foreach (var b in cat.additionalBlocks)
                        if (b != null && b.name == name) return b;
            }
            catch { }

            return null;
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
