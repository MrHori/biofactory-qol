using System;
using System.Collections.Generic;
using System.Reflection;
using Biofactory.Simulation;
using UnityEngine;
using System.Linq;

namespace TerraformToolTiers
{
    /// <summary>
    /// "Show hidden recipes": temporarily treats teaser/not-in-demo technologies as
    /// researched so their recipes become visible in the codex.
    /// Technologies without a picture (Not Playtest placeholders) are skipped.
    /// </summary>
    public static class CodexHidden
    {
        public const string Key = "qol.codexHidden";

        private static readonly List<Tech> Added = new List<Tech>();
        private static bool _applied;
        private static float _nextScan;
        private static readonly List<(CraftingModuleRecipes list, Recipe recipe, int index)> HiddenRecipes = new List<(CraftingModuleRecipes, Recipe, int)>();

        public static void Tick()
        {
            try
            {
                bool want = SettingsValues.GetInt(Key, 0) == 1;
                if (want && Time.unscaledTime >= _nextScan)
                {
                    _nextScan = Time.unscaledTime + 2f;
                    Apply();
                }
                else if (!want && _applied) Restore();
            }
            catch (Exception e) { Bootstrap.FileLog("codex hidden error: " + e.Message); }
        }

        private static void Apply()
        {
            var tree = FindTree();
            if (tree == null || tree.unlockedTech == null) return;
            // wait until the save is loaded: otherwise the tree looks empty and we would
            // "reveal" everything (and hide every recipe from the build menu)
            if (tree.unlockedTech.Count == 0) return;

            Tech[] all = tree.allTech;
            if (all == null || all.Length == 0) all = Resources.FindObjectsOfTypeAll<Tech>();
            if (all != null)
            {
                int before = Added.Count;
                foreach (var tech in all)
                {
                    if (tech == null) continue;
                    if (tree.unlockedTech.Contains(tech)) continue;
                    tree.unlockedTech.Add(tech);
                    Added.Add(tech);
                }
                if (Added.Count != before) Bootstrap.FileLog("codex: revealed " + Added.Count + " hidden technologies");
            }
            HideRecipesFromBuildMenu();
            _applied = true;
        }

        private static void Restore()
        {
            var tree = FindTree();
            if (tree != null && tree.unlockedTech != null)
            {
                foreach (var t in Added) tree.unlockedTech.Remove(t);
            }
            RestoreRecipesInBuildMenu();
            Added.Clear();
            _applied = false;
            Bootstrap.FileLog("codex: hidden technologies restored");
        }

        private static void HideRecipesFromBuildMenu()
        {
            try
            {
                if (Added.Count == 0) return;
                DataRegistryManager mgr;
                if (!Services.TryGet<DataRegistryManager>(out mgr) || mgr == null || mgr.dataRegistry == null) return;
                var recipes = mgr.dataRegistry.recipes;
                if (recipes == null) return;

                foreach (var cmr in Resources.FindObjectsOfTypeAll<CraftingModuleRecipes>())
                {
                    if (cmr == null || cmr.availableRecipes == null) continue;
                    for (int i = cmr.availableRecipes.Count - 1; i >= 0; i--)
                    {
                        var r = cmr.availableRecipes[i];
                        if (r == null) continue;
                        if (r.requiredTech == null || !Added.Contains(r.requiredTech)) continue;
                        HiddenRecipes.Add((cmr, r, i));
                        cmr.availableRecipes.RemoveAt(i);
                    }
                }
                Bootstrap.FileLog("codex: hidden recipes kept out of build menu (" + HiddenRecipes.Count + ")");
            }
            catch (Exception e) { Bootstrap.FileLog("codex hide recipes error: " + e.Message); }
        }

        private static void RestoreRecipesInBuildMenu()
        {
            try
            {
                foreach (var h in HiddenRecipes)
                {
                    if (h.list == null || h.list.availableRecipes == null) continue;
                    if (h.list.availableRecipes.Contains(h.recipe)) continue;
                    int at = Mathf.Clamp(h.index, 0, h.list.availableRecipes.Count);
                    h.list.availableRecipes.Insert(at, h.recipe);
                }
                if (HiddenRecipes.Count > 0) Bootstrap.FileLog("codex: build menu restored");
                HiddenRecipes.Clear();
            }
            catch (Exception e) { Bootstrap.FileLog("codex restore recipes error: " + e.Message); }
        }

        private static TechTree FindTree()
        {
            var all = Resources.FindObjectsOfTypeAll<TechTree>();
            return all != null && all.Length > 0 ? all[0] : null;
        }
    }
}
