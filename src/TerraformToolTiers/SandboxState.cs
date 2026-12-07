using System;
using System.IO;
using Unity.Entities;
using UnityEngine;

namespace TerraformToolTiers
{
    /// <summary>
    /// Sandbox mode belongs to one save: a marker file is written into the save folder
    /// once the game has actually created the save, and the flag is re-evaluated
    /// whenever another world is loaded.
    ///
    /// A freshly created world has no SaveFile yet (the game only fills it after a
    /// save), so the name is resolved from several sources in order: the save system,
    /// the world we just created with the checkbox, lastSave.txt and finally the
    /// newest *.sav on disk.
    /// </summary>
    public static class SandboxState
    {
        private const string FileName = "qol_sandbox.flag";

        private static string _currentPath;
        private static string _saveName;
        private static bool _enabled;
        private static float _next;

        private static string _pendingName;
        private static float _pendingUntil;

        private static string _forcedName;
        private static float _forcedUntil;

        public static string SavesRoot
        {
            get { return Path.Combine(Application.persistentDataPath, "saves"); }
        }

        public static string SaveName { get { return _saveName; } }

        public static bool Enabled { get { return _enabled; } }

        /// <summary>Called on "Start game" with the sandbox checkbox: this world is a sandbox one.</summary>
        public static void Mark(string saveName)
        {
            if (string.IsNullOrEmpty(saveName)) { Host.Log("sandbox: no save name to mark"); return; }
            _pendingName = saveName;
            _pendingUntil = Time.unscaledTime + 300f;
            _forcedName = saveName;
            _forcedUntil = Time.unscaledTime + 600f;
            Host.Log("sandbox: world '" + saveName + "' will be sandbox");
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;

            FinishPending();
            ResolveCurrentSave();
        }

        private static void FinishPending()
        {
            if (_pendingName == null) return;
            if (Time.unscaledTime > _pendingUntil) { _pendingName = null; return; }

            try
            {
                string dir = Path.Combine(SavesRoot, _pendingName);
                if (!Directory.Exists(dir)) return;
                if (Directory.GetFiles(dir, "*.sav").Length == 0) return;

                File.WriteAllText(Path.Combine(dir, FileName), "1");
                Host.Log("sandbox: marker written for '" + _pendingName + "'");
                _pendingName = null;
                _currentPath = null;
            }
            catch (Exception e) { Host.Log("sandbox: marker failed: " + e.Message); _pendingName = null; }
        }

        private static void ResolveCurrentSave()
        {
            try
            {
                string name = NameFromSaveSystem();
                if (string.IsNullOrEmpty(name)) name = NameFromForced();
                if (string.IsNullOrEmpty(name)) name = NameFromLastSave();
                if (string.IsNullOrEmpty(name)) name = NameFromNewestFile();
                if (string.IsNullOrEmpty(name)) return;

                string dir = Path.Combine(SavesRoot, name);
                if (!Directory.Exists(dir)) return;

                // a world we just created with the checkbox counts as sandbox even before
                // the marker file exists
                bool forced = name == _forcedName && Time.unscaledTime < _forcedUntil;
                bool enabled = forced || File.Exists(Path.Combine(dir, FileName));

                if (dir == _currentPath && enabled == _enabled) return;

                _currentPath = dir;
                _saveName = name;
                _enabled = enabled;
                Host.Log("sandbox: save '" + name + "' sandbox=" + _enabled + (forced ? " (new)" : ""));
            }
            catch (Exception e) { Host.Log("sandbox: resolve failed: " + e.Message); }
        }

        private static string NameFromSaveSystem()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return null;
            var sys = world.GetExistingSystemManaged<SaveAndLoadSystem>();
            if (sys == null) return null;
            var save = sys.GetCurrentLoadedSave();
            if (!string.IsNullOrEmpty(save.FactoryName)) return save.FactoryName;
            return !string.IsNullOrEmpty(save.SaveName) ? save.SaveName : null;
        }

        private static string NameFromForced()
        {
            if (_forcedName == null || Time.unscaledTime > _forcedUntil) return null;
            return Directory.Exists(Path.Combine(SavesRoot, _forcedName)) ? _forcedName : null;
        }

        private static string NameFromLastSave()
        {
            try
            {
                string file = Path.Combine(SavesRoot, "lastSave.txt");
                if (!File.Exists(file)) return null;
                string json = File.ReadAllText(file);
                int i = json.IndexOf("\"FactoryName\":\"", StringComparison.Ordinal);
                if (i < 0) return null;
                i += "\"FactoryName\":\"".Length;
                int end = json.IndexOf('"', i);
                if (end <= i) return null;
                string name = json.Substring(i, end - i);
                return Directory.Exists(Path.Combine(SavesRoot, name)) ? name : null;
            }
            catch { return null; }
        }

        private static string NameFromNewestFile()
        {
            try
            {
                string best = null;
                DateTime bestTime = DateTime.MinValue;
                foreach (var dir in Directory.GetDirectories(SavesRoot))
                {
                    foreach (var file in Directory.GetFiles(dir, "*.sav"))
                    {
                        var t = File.GetLastWriteTimeUtc(file);
                        if (t > bestTime) { bestTime = t; best = dir; }
                    }
                }
                if (best == null) return null;
                if ((DateTime.UtcNow - bestTime).TotalHours > 6) return null;
                return Path.GetFileName(best);
            }
            catch { return null; }
        }
    }
}
