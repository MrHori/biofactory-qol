using System;
using Biofactory.Simulation;
using UnityEngine;

namespace TerraformToolTiers
{
    /// <summary>
    /// Sandbox worlds start with the whole tech tree and every quest unlocked.
    /// The check repeats, because the game rebuilds its tech state while the world loads.
    /// </summary>
    public static class SandboxUnlock
    {
        private static float _next;
        private static int _left = 3;
        private static int _lastLogged = -1;

        public static void Reset()
        {
            _next = 0f;
            _left = 3;
            _lastLogged = -1;
        }

        public static void Tick()
        {
            if (_left <= 0) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 4f;
            _left--;
            if (!SandboxState.Enabled) return;

            try
            {
                var tree = Services.Get<TechTree>();
                if (tree == null)
                {
                    tree = UnityEngine.Object.FindObjectOfType<TechTree>();
                    if (tree == null) return;
                }
                if (tree.allTech == null || tree.allTech.Length == 0) return;
                if (tree.unlockedTech == null) return;

                int added = 0;
                int skipped = 0;
                int removed = 0;
                foreach (var tech in tree.allTech)
                {
                    if (tech == null) continue;
                    // only techs available in the current build
                    if (tech.Teaser || tech.NotInDemo)
                    {
                        skipped++;
                        // clean up states left by older builds
                        if (tree.unlockedTech.Contains(tech)) { tree.unlockedTech.Remove(tech); removed++; }
                        continue;
                    }
                    if (tree.unlockedTech.Contains(tech)) continue;
                    tree.unlockedTech.Add(tech);
                    added++;
                }

                if (added > 0 || removed > 0)
                {
                    try { tree.OnUpdateTechTree?.Invoke(); } catch { }
                    Host.Log("sandbox: progression " + added + " entries (" + tree.unlockedTech.Count + "/" + tree.allTech.Length
                             + ", skipped " + skipped + ", removed " + removed + ")");
                }
                else if (tree.unlockedTech.Count != _lastLogged)
                {
                    _lastLogged = tree.unlockedTech.Count;
                    Host.Log("sandbox: techs " + tree.unlockedTech.Count + "/" + tree.allTech.Length);
                }

                var quests = Services.Get<QuestManager>();
                if (quests != null && added > 0)
                {
                    try { quests.FinishAllQuests(); } catch (Exception e) { Host.Log("sandbox: quests: " + e.Message); }
                }
            }
            catch (Exception e) { Host.Log("sandbox unlock error: " + e.Message); }
        }
    }
}
