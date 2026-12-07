using System;
using System.Collections.Generic;
using System.Reflection;
using Biofactory.Environment;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// The build menu collects recipes from BOTH CraftingModuleRecipes.availableRecipes
    /// and the whole data registry (BuildMenuUIController.CollectRecipes), so content
    /// that is not offered for this playthrough shows up as well. Hide every button
    /// whose recipe is not in availableRecipes - the codex still lists everything.
    ///
    /// Also intercepts the sandbox entries for ore and geysers: those are not terrain
    /// blocks, so pressing them arms a placement mode instead of starting a build.
    /// </summary>
    public static class MenuFilter
    {
        private static readonly FieldInfo RecipesField =
            typeof(BuildMenuUIController).GetField("recipes", BindingFlags.Instance | BindingFlags.NonPublic);
        private static PropertyInfo _rootProp;
        private static float _next;
        private static int _lastSignature = -1;
        private static readonly HashSet<int> Hooked = new HashSet<int>();
        private static readonly HashSet<int> Hidden = new HashSet<int>();

        private const string OrePrefix = "SandboxOre_";
        private const string GeyserPrefix = "SandboxGeyser_";

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                if (_rootProp == null)
                    _rootProp = typeof(PersistentWindow).GetProperty("Root", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (_rootProp == null) return;

                foreach (var c in UnityEngine.Object.FindObjectsOfType<BuildMenuUIController>())
                {
                    if (c == null) continue;
                    var recipes = RecipesField != null ? RecipesField.GetValue(c) as CraftingModuleRecipes : null;
                    if (recipes == null || recipes.availableRecipes == null) continue;
                    var root = _rootProp.GetValue(c) as VisualElement;
                    if (root == null || root.panel == null) continue;

                    int hidden = 0;
                    int total = 0, modButtons = 0, modVisible = 0;
                    foreach (var b in root.Query<Button>().ToList())
                    {
                        if (b == null) continue;
                        var recipe = b.userData as Recipe;
                        if (recipe == null) continue;
                        total++;
                        HookSandboxButton(b, recipe);
                        int key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b);
                        bool mine = Host.IsModRecipe(recipe);
                        if (mine)
                        {
                            modButtons++;
                            if (b.style.display.value != DisplayStyle.None) modVisible++;
                        }
                        // content that is not available in this build never makes it to the menu
                        bool restricted = recipe.requiredTech != null
                                          && (recipe.requiredTech.Teaser || recipe.requiredTech.NotInDemo);
                        if (!mine && restricted)
                        {
                            if (b.style.display.value != DisplayStyle.None) { b.style.display = DisplayStyle.None; Hidden.Add(key); hidden++; }
                            continue;
                        }
                        // never hide our own entries - they are inserted by the mod
                        if (mine || recipes.availableRecipes.Contains(recipe))
                        {
                            if (Hidden.Remove(key)) b.style.display = DisplayStyle.Flex;
                            continue;
                        }
                        if (b.style.display.value == DisplayStyle.None) continue;
                        b.style.display = DisplayStyle.None;
                        Hidden.Add(key);
                        hidden++;
                    }
                    if (hidden > 0) Host.Log("menu: hidden " + hidden + " recipes that are not in availableRecipes");
                    int signature = total * 31 + modVisible;
                    if (signature != _lastSignature)
                    {
                        _lastSignature = signature;
                        Host.Log("menu: recipe buttons=" + total + ", mod buttons=" + modButtons + ", visible mod=" + modVisible);
                        ProbeCollect(c);
                    }
                }
            }
            catch { }
        }

        /// <summary>Diagnostic: does the controller's own recipe collection see our items?</summary>
        private static void ProbeCollect(BuildMenuUIController controller)
        {
            try
            {
                var mi = typeof(BuildMenuUIController).GetMethod("CollectRecipes",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (mi == null) { Host.Log("menu: CollectRecipes not found"); return; }

                var list = mi.Invoke(controller, new object[] { ItemCategory.Terraforming }) as System.Collections.IEnumerable;
                if (list == null) { Host.Log("menu: collect returned null"); return; }

                int total = 0, mine = 0;
                foreach (var obj in list)
                {
                    var r = obj as Recipe;
                    if (r == null) continue;
                    total++;
                    if (Host.IsModRecipe(r)) mine++;
                }
                Host.Log("menu: terraforming recipes=" + total + ", ours=" + mine);
            }
            catch (Exception e) { Host.Log("menu: probe failed: " + e.Message); }
        }

        private static void HookSandboxButton(Button b, Recipe recipe)
        {
            try
            {
                if (recipe.output == null || recipe.output.Count == 0) return;
                var item = recipe.output[0].item;
                if (item == null) return;

                string name = item.name;
                bool ore = name.StartsWith(OrePrefix);
                bool geyser = name.StartsWith(GeyserPrefix);
                bool erase = name.StartsWith("SandboxErase_");
                bool eraseGeyser = name.StartsWith("SandboxEraseGeyser_");
                if (!ore && !geyser && !erase && !eraseGeyser) return;
                if (!Hooked.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b))) return;

                if (eraseGeyser)
                {
                    b.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        evt.StopPropagation();
                        Sandbox.ArmEraseGeyser();
                    }, TrickleDown.TrickleDown);
                    return;
                }

                if (erase)
                {
                    b.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        evt.StopPropagation();
                        Sandbox.ArmErase();
                    }, TrickleDown.TrickleDown);
                    return;
                }

                if (ore)
                {
                    byte value;
                    if (!byte.TryParse(name.Substring(OrePrefix.Length), out value)) return;
                    b.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        evt.StopPropagation();
                        Sandbox.ArmOre(value);
                    }, TrickleDown.TrickleDown);
                }
                else
                {
                    int kind;
                    if (!int.TryParse(name.Substring(GeyserPrefix.Length), out kind)) return;
                    var type = kind == 1 ? GeyserType.Water : GeyserType.Acid;
                    b.RegisterCallback<PointerDownEvent>(evt =>
                    {
                        evt.StopPropagation();
                        Sandbox.ArmGeyser(type);
                    }, TrickleDown.TrickleDown);
                }
            }
            catch { }
        }
    }
}
