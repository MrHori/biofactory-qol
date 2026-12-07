using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Biofactory.Tools;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Keeps the copy/cut blueprint in a file so the clipboard survives restarts.
    /// Adds a "Clear buffer" button to the copy tool panel.
    /// </summary>
    public static class ClipboardKeeper
    {
        private const string FileName = "clipboard.bin";
        private const int Version = 1;

        private static FieldInfo _blueprintField;
        private static object _lastBlueprint;
        private static bool _suppressRestore;
        private static bool _errorLogged;
        private static VisualElement _button;
        private static int _saveStamp = -1;

        private static string FilePath
        {
            get { return System.IO.Path.Combine(Application.persistentDataPath, FileName); }
        }

        public static void Tick()
        {
            try
            {
                var world = World.DefaultGameObjectInjectionWorld;
                if (world == null || !world.IsCreated) return;

                CopyToolSystem system = null;
                try { system = world.GetExistingSystemManaged<CopyToolSystem>(); } catch { }
                if (system == null) return;

                if (_blueprintField == null)
                    _blueprintField = typeof(CopyToolSystem).GetField("_blueprint", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_blueprintField == null) return;

                var current = _blueprintField.GetValue(system);

                if (current != null)
                {
                    if (!ReferenceEquals(current, _lastBlueprint))
                    {
                        _lastBlueprint = current;
                        Save(current);
                    }
                }
                else if (!_suppressRestore)
                {
                    var restored = Load();
                    if (restored != null)
                    {
                        _blueprintField.SetValue(system, restored);
                        _lastBlueprint = restored;
                        Bootstrap.FileLog("clipboard: restored " + FilePath);
                    }
                }

                HandlePasteHotkey(system);
                BlueprintLibrary.EnsureUi();
            }
            catch (Exception e)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Bootstrap.FileLog("clipboard error: " + e.Message);
                }
            }
        }

        private static void Save(object blueprint)
        {
            try
            {
                var type = blueprint.GetType();
                var dataField = type.GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic);
                var countProp = type.GetProperty("EntityCount", BindingFlags.Instance | BindingFlags.Public);
                if (dataField == null) return;
                var data = dataField.GetValue(blueprint) as byte[];
                if (data == null || data.Length == 0) return;
                int count = countProp != null ? (int)countProp.GetValue(blueprint) : 0;

                using (var fs = new FileStream(FilePath, FileMode.Create, FileAccess.Write))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write(Version);
                    bw.Write(count);
                    bw.Write(data.Length);
                    bw.Write(data);
                }
                _suppressRestore = false;
                _saveStamp++;
                Bootstrap.FileLog("clipboard: saved " + count + " entities (" + data.Length + " bytes)");
                BlueprintLibrary.PushRecent(data, count);
            }
            catch (Exception e) { Bootstrap.FileLog("clipboard save error: " + e.Message); }
        }

        private static object Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                byte[] data;
                int count;
                using (var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read))
                using (var br = new BinaryReader(fs))
                {
                    if (br.ReadInt32() != Version) return null;
                    count = br.ReadInt32();
                    int len = br.ReadInt32();
                    if (len <= 0 || len > 16 * 1024 * 1024) return null;
                    data = br.ReadBytes(len);
                }
                if (data == null || data.Length == 0) return null;

                var type = typeof(Blueprint);
                var blueprint = Activator.CreateInstance(type, true);
                type.GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(blueprint, data);
                var backing = type.GetField("<EntityCount>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (backing != null) backing.SetValue(blueprint, count);
                return blueprint;
            }
            catch (Exception e)
            {
                Bootstrap.FileLog("clipboard load error: " + e.Message);
                return null;
            }
        }

        public static void ClearBuffer()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
                _lastBlueprint = null;
                _suppressRestore = true;

                var world = World.DefaultGameObjectInjectionWorld;
                if (world != null && world.IsCreated)
                {
                    var system = world.GetExistingSystemManaged<CopyToolSystem>();
                    if (system != null && _blueprintField != null)
                    {
                        _blueprintField.SetValue(system, null);
                        var modeField = typeof(CopyToolSystem).GetField("_mode", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (modeField != null) modeField.SetValue(system, Enum.ToObject(modeField.FieldType, 0));
                    }
                }
                Bootstrap.FileLog("clipboard: cleared");
            }
            catch (Exception e) { Bootstrap.FileLog("clipboard clear error: " + e.Message); }
        }

        public static object CreateBlueprint(byte[] data, int count)
        {
            var type = typeof(Blueprint);
            var bp = Activator.CreateInstance(type, true);
            type.GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(bp, data);
            var backing = type.GetField("<EntityCount>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            if (backing != null) backing.SetValue(bp, count);
            return bp;
        }

        public static void SetBlueprint(CopyToolSystem system, object bp)
        {
            if (_blueprintField == null)
                _blueprintField = typeof(CopyToolSystem).GetField("_blueprint", BindingFlags.Instance | BindingFlags.NonPublic);
            _blueprintField?.SetValue(system, bp);
            _lastBlueprint = bp;
            _suppressRestore = false;
        }

        public static void EnterPaste(CopyToolSystem system)
        {
            var stateField = typeof(CopyToolSystem).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic);
            if (stateField != null) stateField.SetValue(system, Enum.ToObject(stateField.FieldType, 2));

            var cam = Camera.main;
            if (cam == null) return;
            var w = cam.ScreenToWorldPoint(InputHandler.MousePosition);
            var cell = new Unity.Mathematics.int2(Mathf.RoundToInt(w.x), Mathf.RoundToInt(w.y));
            system.AimPaste(cell);
            typeof(CopyToolSystem).GetMethod("SpawnGhosts", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(system, null);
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

        private static void HandlePasteHotkey(CopyToolSystem system)
        {
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb == null) return;
                if (!kb.ctrlKey.isPressed || !kb.vKey.wasPressedThisFrame) return;
                if (InputHandler.IsFocussingUI()) return;
                if (_blueprintField == null || _blueprintField.GetValue(system) == null) return;

                var cam = Camera.main;
                if (cam == null) return;
                var w = cam.ScreenToWorldPoint(InputHandler.MousePosition);
                var cell = new Unity.Mathematics.int2(Mathf.RoundToInt(w.x), Mathf.RoundToInt(w.y));

                // AimPaste alone only sets the anchor: the tool must be in Pasting state
                // and the ghost entities must exist.
                var stateField = typeof(CopyToolSystem).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic);
                if (stateField != null)
                    stateField.SetValue(system, Enum.ToObject(stateField.FieldType, 2));

                system.AimPaste(cell);

                var spawn = typeof(CopyToolSystem).GetMethod("SpawnGhosts", BindingFlags.Instance | BindingFlags.NonPublic);
                spawn?.Invoke(system, null);

                Bootstrap.FileLog("clipboard: paste at " + cell.x + "," + cell.y + " ghosts=" + system.Ghosts.Count);
            }
            catch (Exception e) { Bootstrap.FileLog("clipboard paste error: " + e.Message); }
        }
    }
}
