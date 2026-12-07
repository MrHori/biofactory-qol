using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TerraformToolTiers
{
    /// <summary>
    /// Builds icons for the new tools: takes the vanilla terraforming tool art,
    /// wipes the baked-in tier digit and draws the actual brush size instead.
    /// </summary>
    public static class IconFactory
    {
        private static readonly List<UnityEngine.Object> Keep = new List<UnityEngine.Object>();

        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['0'] = new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" },
            ['1'] = new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" },
            ['2'] = new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" },
            ['3'] = new[] { "11111", "00010", "00100", "00010", "00001", "10001", "01110" },
            ['4'] = new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" },
            ['5'] = new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" },
            ['6'] = new[] { "00110", "01000", "10000", "11110", "10001", "10001", "01110" },
            ['7'] = new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" },
            ['8'] = new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" },
            ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" },
        };

        public static Texture2D MakeIcon(Texture2D source, int size, List<Texture2D> compare)
        {
            try
            {
                Bootstrap.FileLog($"MakeIcon size={size} source='{(source != null ? source.name : "null")}' compare={(compare != null ? compare.Count : -1)}");
                if (source == null) return source;
                var src = CopyPixels(source);
                if (src == null) return source;
                var rect = DetectDigitRect(source, compare, src.w, src.h);
                if (rect.width <= 0) { Bootstrap.FileLog($"icon {size}: digit rect not found"); return source; }

                FillRect(src.px, src.w, src.h, rect, SampleBackground(src, rect));

                string text = size.ToString();
                int pad = Mathf.Max(2, rect.height / 10);
                var area = new RectInt(rect.xMin - pad, rect.yMin - pad, rect.width + pad * 2, rect.height + pad * 2);
                DrawText(src.px, src.w, src.h, area, text, new Color32(255, 255, 255, 255), new Color32(20, 16, 16, 255));

                var tex = new Texture2D(src.w, src.h, TextureFormat.RGBA32, false);
                tex.SetPixels32(src.px);
                tex.Apply();
                tex.filterMode = source.filterMode;
                tex.wrapMode = source.wrapMode;
                Keep.Add(tex);
                Bootstrap.FileLog($"icon for {size}x{size} built, digit rect {rect.xMin},{rect.yMin} {rect.width}x{rect.height}");
                return tex;
            }
            catch (Exception e)
            {
                Bootstrap.FileLog("icon failed: " + e);
                return source;
            }
        }

        private class Pixels
        {
            public int w, h;
            public Color32[] px;
        }

        private static Pixels CopyPixels(Texture2D tex)
        {
            try
            {
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var tmp = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                tmp.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                tmp.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = tmp.GetPixels32();
                UnityEngine.Object.Destroy(tmp);
                long chk = 0;
                for (int i = 0; i < px.Length; i += 997) chk += px[i].r + px[i].g + px[i].b;
                Bootstrap.FileLog($"pixels {tex.width}x{tex.height} '{tex.name}' checksum={chk}");
                return new Pixels { w = tex.width, h = tex.height, px = px };
            }
            catch (Exception e)
            {
                Bootstrap.FileLog("CopyPixels failed: " + e.Message);
                return null;
            }
        }

        private static RectInt DetectDigitRect(Texture2D source, List<Texture2D> compare, int w, int h)
        {
            // Vanilla tools with brush 1..3 share the same artwork except the digit.
            var others = (compare ?? new List<Texture2D>()).Where(t => t != null && t != source).Take(3).ToList();
            Bootstrap.FileLog($"DetectDigitRect others={others.Count}");
            if (others.Count == 0) return new RectInt(0, 0, 0, 0);

            var basePx = CopyPixels(source);
            if (basePx == null) return new RectInt(0, 0, 0, 0);

            int xMin = int.MaxValue, yMin = int.MaxValue, xMax = -1, yMax = -1;
            foreach (var o in others)
            {
                var p = CopyPixels(o);
                if (p == null || p.w != w || p.h != h) continue;
                long c1 = 0, c2 = 0;
                for (int i = 0; i < p.px.Length; i += 997) { c1 += p.px[i].r + p.px[i].g + p.px[i].b; c2 += basePx.px[i].r + basePx.px[i].g + basePx.px[i].b; }
                Bootstrap.FileLog($"cmp '{o.name}' {c1} vs base {c2}");
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int idx = y * w + x;
                        var a = basePx.px[idx];
                        var b = p.px[idx];
                        int d = Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);
                        if (d > 60)
                        {
                            if (x < xMin) xMin = x;
                            if (y < yMin) yMin = y;
                            if (x > xMax) xMax = x;
                            if (y > yMax) yMax = y;
                        }
                    }
                }
            }
            if (xMax < 0) return new RectInt(0, 0, 0, 0);
            int pad = 2;
            xMin = Math.Max(0, xMin - pad); yMin = Math.Max(0, yMin - pad);
            xMax = Math.Min(w - 1, xMax + pad); yMax = Math.Min(h - 1, yMax + pad);
            return new RectInt(xMin, yMin, xMax - xMin + 1, yMax - yMin + 1);
        }

        private static Color32 SampleBackground(Pixels src, RectInt rect)
        {
            // median-ish colour of the ring just outside the digit box
            var ring = new List<Color32>();
            for (int x = Math.Max(0, rect.xMin - 4); x <= Math.Min(src.w - 1, rect.xMax + 4); x++)
            {
                AddPixel(ring, src, x, Math.Max(0, rect.yMin - 4));
                AddPixel(ring, src, x, Math.Min(src.h - 1, rect.yMax + 4));
            }
            for (int y = Math.Max(0, rect.yMin - 4); y <= Math.Min(src.h - 1, rect.yMax + 4); y++)
            {
                AddPixel(ring, src, Math.Max(0, rect.xMin - 4), y);
                AddPixel(ring, src, Math.Min(src.w - 1, rect.xMax + 4), y);
            }
            if (ring.Count == 0) return new Color32(40, 20, 20, 255);
            ring.Sort((a, b) => ((int)a.r + a.g + a.b).CompareTo((int)b.r + b.g + b.b));
            return ring[ring.Count / 2];
        }

        private static void AddPixel(List<Color32> list, Pixels src, int x, int y)
        {
            if (x < 0 || y < 0 || x >= src.w || y >= src.h) return;
            list.Add(src.px[y * src.w + x]);
        }

        private static void FillRect(Color32[] px, int w, int h, RectInt r, Color32 c)
        {
            for (int y = Math.Max(0, r.yMin); y < Math.Min(h, r.yMax); y++)
                for (int x = Math.Max(0, r.xMin); x < Math.Min(w, r.xMax); x++)
                    px[y * w + x] = c;
        }

        private static void DrawText(Color32[] px, int w, int h, RectInt area, string text, Color32 fg, Color32 outline)
        {
            const int glyphW = 5, glyphH = 7;
            int spacing = 1;
            int totalW = text.Length * glyphW + (text.Length - 1) * spacing;
            float scale = Mathf.Min((float)area.width / totalW, (float)area.height / glyphH);
            if (scale < 1f) scale = 1f;
            int drawW = Mathf.RoundToInt(totalW * scale);
            int drawH = Mathf.RoundToInt(glyphH * scale);
            int ox = area.xMin + (area.width - drawW) / 2;
            int oy = area.yMin + (area.height - drawH) / 2;

            // outline by drawing the glyph shifted in 8 directions
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    DrawGlyphs(px, w, h, text, ox + dx, oy + dy, scale, spacing, outline);
                }
            DrawGlyphs(px, w, h, text, ox, oy, scale, spacing, fg);
        }

        private static void DrawGlyphs(Color32[] px, int w, int h, string text, int ox, int oy, float scale, int spacing, Color32 color)
        {
            const int glyphW = 5, glyphH = 7;
            for (int i = 0; i < text.Length; i++)
            {
                if (!Glyphs.TryGetValue(text[i], out var rows)) continue;
                int gx = ox + Mathf.RoundToInt(i * (glyphW + spacing) * scale);
                for (int row = 0; row < glyphH; row++)
                {
                    // rows are top-to-bottom, texture rows are bottom-to-top
                    int py0 = oy + Mathf.RoundToInt((glyphH - 1 - row) * scale);
                    for (int col = 0; col < glyphW; col++)
                    {
                        if (rows[row][col] != '1') continue;
                        int px0 = gx + Mathf.RoundToInt(col * scale);
                        int px1 = gx + Mathf.RoundToInt((col + 1) * scale);
                        int py1 = oy + Mathf.RoundToInt((glyphH - row) * scale);
                        for (int y = py0; y < py1; y++)
                            for (int x = px0; x < px1; x++)
                            {
                                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                                px[y * w + x] = color;
                            }
                    }
                }
            }
        }

        public static Texture2D MakeTinted(Texture2D source, Color tint)
        {
            try
            {
                if (source == null) return source;
                var src = CopyPixels(source);
                if (src == null) return source;
                for (int i = 0; i < src.px.Length; i++)
                {
                    var c = src.px[i];
                    src.px[i] = new Color32(
                        (byte)Mathf.Clamp(c.r * tint.r, 0f, 255f),
                        (byte)Mathf.Clamp(c.g * tint.g, 0f, 255f),
                        (byte)Mathf.Clamp(c.b * tint.b, 0f, 255f),
                        c.a);
                }
                var tex = new Texture2D(src.w, src.h, TextureFormat.RGBA32, false);
                tex.SetPixels32(src.px);
                tex.Apply();
                tex.filterMode = source.filterMode;
                tex.wrapMode = source.wrapMode;
                Keep.Add(tex);
                Bootstrap.FileLog("tinted icon built from '" + source.name + "'");
                return tex;
            }
            catch (Exception e)
            {
                Bootstrap.FileLog("tint failed: " + e.Message);
                return source;
            }
        }
    }
}



