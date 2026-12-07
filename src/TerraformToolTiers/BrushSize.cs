using System;
using System.Collections.Generic;
using System.Reflection;
using Biofactory.Presentation;
using Biofactory.Tools;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace TerraformToolTiers
{
    /// <summary>
    /// Ctrl + wheel resizes the active terraform brush (1x1 .. 8x8).
    ///
    /// The size is NOT stored on TerrainSystem: the system keeps a private
    /// "Item currentItem" and reads currentItem.brushSize every frame
    /// (preview, VFX, SetTerrain / SetTerrainID). The Item is a shared
    /// ScriptableObject asset, so writing to it would permanently shrink the
    /// 6x6 / 12x12 / 25x25 brushes we inject. Instead TerrainSystem is handed a
    /// private runtime clone whose brushSize we own; the registry asset stays
    /// untouched.
    /// </summary>
    public static class BrushResize
    {
        private const int MinSize = 1;
        private const int MaxSize = 8;
        private const string KeyPrefix = "qol.brush.";

        private static FieldInfo _currentItemField;
        private static readonly Dictionary<int, Item> Clones = new Dictionary<int, Item>();
        private static readonly Dictionary<int, int> Sizes = new Dictionary<int, int>();
        private static Item _applied;
        private static int _size = MinSize;
        private static CameraController _camera;
        private static float _savedZoomSpeed = -1f;
        private static float _nextResizeTime;
        private static Label _hint;
        private static float _hintUntil;

        public static void Tick()
        {
            try { TickInner(); }
            catch (Exception e) { Bootstrap.FileLog("brush error: " + e.Message); }
        }

        private static void TickInner()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return;

            TerrainSystem system;
            try { system = world.GetExistingSystemManaged<TerrainSystem>(); }
            catch { return; }
            if (system == null) return;

            if (_currentItemField == null)
                _currentItemField = typeof(TerrainSystem).GetField("currentItem", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_currentItemField == null) return;

            var item = _currentItemField.GetValue(system) as Item;
            var kb = Keyboard.current;
            bool ctrl = kb != null && kb.ctrlKey.isPressed;

            // Ctrl + wheel would also zoom the camera; mute the zoom while Ctrl is held.
            KeepZoom(ctrl && item != null);

            if (item == null) { _applied = null; HideHintIfDue(); return; }

            // "Dirt Background 2" must write to the background layer (see Cells.ApplyRouting).
            Cells.ApplyRouting(system, item);

            // Blocks and cells only (terrainBlock != null): dirt / flesh / bone blocks
            // and background cells. The dig brushes (terrainBlock == null) stay as they are.
            bool resizable = item.terrainBlock != null && item.brushSize >= MinSize && item.brushSize <= MaxSize;

            if (item != _applied)
            {
                if (resizable)
                {
                    var clone = GetClone(item);
                    if (clone != item)
                    {
                        _currentItemField.SetValue(system, clone);
                        item = clone;
                    }
                }
                _size = item.brushSize;
                _applied = item;
            }

            if (!resizable) { HideHintIfDue(); return; }

            if (!ctrl || InputHandler.IsFocussingUI()) { HideHintIfDue(); return; }

            float scroll = InputHandler.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) < 0.01f) { HideHintIfDue(); return; }

            // The scroll action may report the same value for a couple of frames;
            // debounce so one notch is exactly one step.
            if (Time.unscaledTime < _nextResizeTime) { HideHintIfDue(); return; }
            _nextResizeTime = Time.unscaledTime + 0.12f;

            int next = Mathf.Clamp(_size + (scroll > 0f ? 1 : -1), MinSize, MaxSize);
            if (next == _size) { HideHintIfDue(); return; }

            _size = next;
            item.brushSize = next;
            int id = item.GetID();
            Sizes[id] = next;
            SettingsValues.SetInt(KeyPrefix + id, next);

            _hintUntil = Time.unscaledTime + 1.4f;
            ShowHint(next);
            Bootstrap.FileLog("brush: " + next + "x" + next + " on " + item.name);
        }

        /// <summary>
        /// Returns the private clone for this item (created once, reused afterwards).
        /// The clone carries the size the player chose last time.
        /// </summary>
        private static Item GetClone(Item baseItem)
        {
            int id = baseItem.GetID();
            Item existing;
            if (Clones.TryGetValue(id, out existing) && existing != null)
            {
                _size = existing.brushSize;
                return existing;
            }

            try
            {
                var clone = UnityEngine.Object.Instantiate(baseItem);
                clone.name = baseItem.name + "_qol";
                int stored = Sizes.TryGetValue(id, out var s) ? s : SettingsValues.GetInt(KeyPrefix + id, baseItem.brushSize);
                clone.brushSize = Mathf.Clamp(stored, MinSize, MaxSize);
                Clones[id] = clone;
                _size = clone.brushSize;
                Bootstrap.FileLog("brush: clone " + clone.name + " size=" + clone.brushSize);
                return clone;
            }
            catch (Exception e)
            {
                Bootstrap.FileLog("brush clone failed: " + e.Message);
                _size = baseItem.brushSize;
                return baseItem;
            }
        }

        private static float _frozenZoom = -1f;
        private static UnityEngine.Camera _frozenCamera;

        /// <summary>Ctrl + wheel must resize the tool, never zoom the camera.</summary>
        public static void TickZoom()
        {
            try
            {
                var kb = Keyboard.current;
                bool ctrl = kb != null && kb.ctrlKey.isPressed;
                KeepZoom(ctrl);

                if (!ctrl)
                {
                    if (_frozenZoom >= 0f) ReleaseZoom();
                    _frozenZoom = -1f;
                    return;
                }
                if (_frozenZoom >= 0f) return;

                if (_camera == null) _camera = UnityEngine.Object.FindObjectOfType<CameraController>();
                _frozenCamera = _camera != null ? _camera.GetComponent<UnityEngine.Camera>() : null;
                if (_frozenCamera != null) _frozenZoom = _frozenCamera.orthographicSize;
            }
            catch { }
        }

        /// <summary>Runs after the camera update: keeps the zoom frozen while Ctrl is held.</summary>
        public static void LateTick()
        {
            if (_frozenZoom < 0f || _frozenCamera == null) return;
            try
            {
                if (!Mathf.Approximately(_frozenCamera.orthographicSize, _frozenZoom))
                    _frozenCamera.orthographicSize = _frozenZoom;
            }
            catch { }
        }

        /// <summary>Keep the camera's own target in sync so it does not jump when Ctrl is released.</summary>
        private static void ReleaseZoom()
        {
            try
            {
                if (_camera == null || _frozenCamera == null) return;
                var field = typeof(CameraController).GetField("_targetSize", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null) field.SetValue(_camera, _frozenCamera.orthographicSize);
            }
            catch { }
        }

        private static void KeepZoom(bool suppress)
        {
            if (_camera == null)
            {
                _camera = UnityEngine.Object.FindObjectOfType<CameraController>();
                if (_camera == null) return;
                _savedZoomSpeed = -1f;
            }
            if (suppress)
            {
                if (_savedZoomSpeed < 0f) _savedZoomSpeed = _camera.zoomSpeed;
                _camera.zoomSpeed = 0f;
            }
            else if (_savedZoomSpeed >= 0f)
            {
                _camera.zoomSpeed = _savedZoomSpeed;
                _savedZoomSpeed = -1f;
            }
        }

        private static void ShowHint(int size)
        {
            EnsureHint();
            if (_hint == null) return;
            _hint.text = size + "\u00d7" + size;
            _hint.style.display = DisplayStyle.Flex;
        }

        private static void HideHintIfDue()
        {
            if (_hint == null) return;
            if (_hint.style.display.value != DisplayStyle.Flex) return;
            if (Time.unscaledTime < _hintUntil) return;
            _hint.style.display = DisplayStyle.None;
        }

        private static void EnsureHint()
        {
            try
            {
                if (_hint != null && _hint.panel != null) return;
                _hint = null;
                foreach (var doc in UnityEngine.Object.FindObjectsOfType<UIDocument>())
                {
                    var root = doc != null ? doc.rootVisualElement : null;
                    if (root == null || root.Q("selection-tools") == null) continue;

                    var existing = root.Q<Label>("qol-brush-size");
                    if (existing != null) { _hint = existing; return; }

                    var label = new Label("");
                    label.name = "qol-brush-size";
                    label.pickingMode = PickingMode.Ignore;
                    label.style.position = Position.Absolute;
                    label.style.bottom = 28;
                    label.style.left = new Length(50f, LengthUnit.Percent);
                    label.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(0f, LengthUnit.Percent));
                    label.style.fontSize = 24;
                    label.style.unityFontStyleAndWeight = FontStyle.Bold;
                    label.style.color = new Color(1f, 0.93f, 0.85f, 1f);
                    label.style.backgroundColor = new Color(0.12f, 0.07f, 0.15f, 0.85f);
                    label.style.paddingLeft = 14; label.style.paddingRight = 14;
                    label.style.paddingTop = 4; label.style.paddingBottom = 4;
                    label.style.borderTopLeftRadius = 8; label.style.borderTopRightRadius = 8;
                    label.style.borderBottomLeftRadius = 8; label.style.borderBottomRightRadius = 8;
                    label.style.display = DisplayStyle.None;
                    root.Add(label);
                    _hint = label;
                    return;
                }
            }
            catch (Exception e) { Bootstrap.FileLog("brush hint error: " + e.Message); }
        }
    }
}
