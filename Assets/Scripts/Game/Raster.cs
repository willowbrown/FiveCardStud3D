using System;
using UnityEngine;

namespace Stud.Game
{
    /// <summary>A small anti-aliased painter used for the cards, chips, table cloth and icon.</summary>
    public sealed class Raster
    {
        public readonly int Width, Height;
        public readonly Color32[] Pixels;   // row 0 is the top of the picture

        public Raster(int width, int height, Color32 background)
        {
            Width = width;
            Height = height;
            Pixels = new Color32[width * height];
            for (int i = 0; i < Pixels.Length; i++) Pixels[i] = background;
        }

        /// <summary>Paints every point for which inside() is true, within the given box.</summary>
        public void Fill(float x0, float y0, float x1, float y1, Func<float, float, bool> inside, Color32 color)
        {
            int left = Mathf.Max(0, Mathf.FloorToInt(x0)), right = Mathf.Min(Width - 1, Mathf.CeilToInt(x1));
            int top = Mathf.Max(0, Mathf.FloorToInt(y0)), bottom = Mathf.Min(Height - 1, Mathf.CeilToInt(y1));
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (inside(x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) hits++;
                    if (hits == 0) continue;

                    float a = hits / 9f * (color.a / 255f);
                    ref Color32 p = ref Pixels[y * Width + x];
                    float pa = p.a / 255f, outA = a + pa * (1 - a);
                    p = new Color32(
                        (byte)((color.r * a + p.r * pa * (1 - a)) / outA),
                        (byte)((color.g * a + p.g * pa * (1 - a)) / outA),
                        (byte)((color.b * a + p.b * pa * (1 - a)) / outA),
                        (byte)(outA * 255));
                }
        }

        public void Circle(float cx, float cy, float r, Color32 color) =>
            Fill(cx - r, cy - r, cx + r, cy + r, (x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r, color);

        public void RoundRect(float x0, float y0, float x1, float y1, float r, Color32 color) =>
            Fill(x0, y0, x1, y1, (x, y) =>
            {
                if (x < x0 || x > x1 || y < y0 || y > y1) return false;
                float dx = Mathf.Max(Mathf.Max(x0 + r - x, x - (x1 - r)), 0);
                float dy = Mathf.Max(Mathf.Max(y0 + r - y, y - (y1 - r)), 0);
                return dx * dx + dy * dy <= r * r;
            }, color);

        public void Line(float ax, float ay, float bx, float by, float thickness, Color32 color)
        {
            float h = thickness / 2, dx = bx - ax, dy = by - ay, len = dx * dx + dy * dy;
            Fill(Mathf.Min(ax, bx) - h, Mathf.Min(ay, by) - h, Mathf.Max(ax, bx) + h, Mathf.Max(ay, by) + h, (x, y) =>
            {
                float t = len > 0 ? Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / len) : 0;
                float ex = x - ax - t * dx, ey = y - ay - t * dy;
                return ex * ex + ey * ey <= h * h;
            }, color);
        }

        /// <summary>Suit symbol: 0 clubs, 1 diamonds, 2 hearts, 3 spades. size is half the symbol height.</summary>
        public void Suit(int suit, float cx, float cy, float size, Color32 color, bool upsideDown = false)
        {
            float flip = upsideDown ? -1 : 1;
            Fill(cx - size * 1.1f, cy - size * 1.1f, cx + size * 1.1f, cy + size * 1.1f, (px, py) =>
            {
                float x = (px - cx) / size * flip, y = (py - cy) / size * flip;
                switch (suit)
                {
                    case 1: return Mathf.Abs(x) / 0.76f + Mathf.Abs(y) <= 1;
                    case 2: return Heart(x, y);
                    case 3: return Heart(x * 1.04f, -(y + 0.16f) * 1.12f) || Stem(x, y);
                    default:
                        return Disc(x, y, 0, -0.5f, 0.45f) || Disc(x, y, -0.48f, 0.14f, 0.45f)
                            || Disc(x, y, 0.48f, 0.14f, 0.45f) || Disc(x, y, 0, 0, 0.22f) || Stem(x, y);
                }
            }, color);
        }

        private static bool Disc(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
        private static bool Stem(float x, float y) => y > 0.2f && y <= 1 && Mathf.Abs(x) <= 0.07f + Mathf.Pow(Mathf.Max(0, y - 0.45f), 2) * 0.9f;

        private static bool Heart(float x, float y)
        {
            if (Disc(x, y, -0.45f, -0.4f, 0.52f) || Disc(x, y, 0.45f, -0.4f, 0.52f)) return true;
            return y >= -0.4f && y <= 0.95f && Mathf.Abs(x) <= 0.93f * (0.95f - y) / 1.1f;
        }

        // Card rank characters drawn as strokes on a 6 x 10 grid, so no font files are needed.
        private static string Strokes(char c)
        {
            switch (c)
            {
                case '0': return "1,0 5,0 6,2 6,8 5,10 1,10 0,8 0,2 1,0";
                case '1': return "1,2 3,0 3,10";
                case '2': return "0,2 1,0 5,0 6,2 6,3 0,10 6,10";
                case '3': return "0,0 6,0 3,4 5,4 6,6 6,8 5,10 1,10 0,8";
                case '4': return "4,10 4,0 0,7 6,7";
                case '5': return "6,0 0,0 0,4 4,4 6,6 6,8 4,10 0,10";
                case '6': return "5,0 2,1 0,5 0,8 1,10 5,10 6,8 6,6 5,5 1,5 0,6";
                case '7': return "0,0 6,0 2,10";
                case '8': return "1,0 5,0 6,1 6,4 5,5 1,5 0,4 0,1 1,0;1,5 0,6 0,9 1,10 5,10 6,9 6,6 5,5";
                case '9': return "6,4 5,5 1,5 0,4 0,2 1,0 5,0 6,2 6,5 4,9 1,10";
                case 'A': return "0,10 3,0 6,10;1,7 5,7";
                case 'J': return "2,0 6,0;5,0 5,8 4,10 1,10 0,8";
                case 'Q': return "1,0 5,0 6,2 6,7 4,9 1,9 0,7 0,2 1,0;3,6 6,10";
                case 'K': return "0,0 0,10;6,0 0,6;2,4 6,10";
                default: return "";
            }
        }

        public void Text(string text, float centerX, float top, float height, float thickness, Color32 color, bool upsideDown = false)
        {
            float unit = height / 10f, glyph = 6 * unit, gap = 2.2f * unit;
            float narrow = text == "10" ? 0.75f : 1f;
            float total = (text.Length * glyph + (text.Length - 1) * gap) * narrow;
            float x = centerX - total / 2;
            foreach (char c in text)
            {
                foreach (var path in Strokes(c).Split(';'))
                {
                    var pts = path.Split(' ');
                    for (int i = 1; i < pts.Length; i++)
                    {
                        var a = Point(pts[i - 1]);
                        var b = Point(pts[i]);
                        Line(a.x, a.y, b.x, b.y, thickness, color);
                    }
                }
                x += (glyph + gap) * narrow;
            }

            Vector2 Point(string s)
            {
                var parts = s.Split(',');
                var p = new Vector2(x + (parts[0][0] - '0') * unit * narrow,
                    top + (parts[1].Length == 2 ? 10 : parts[1][0] - '0') * unit);
                if (upsideDown) p = new Vector2(2 * centerX - p.x, 2 * top + height - p.y);
                return p;
            }
        }

        public Texture2D ToTexture(bool mipmaps = true)
        {
            var flipped = new Color32[Pixels.Length];
            for (int y = 0; y < Height; y++) Array.Copy(Pixels, y * Width, flipped, (Height - 1 - y) * Width, Width);
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, mipmaps)
            {
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8
            };
            texture.SetPixels32(flipped);
            texture.Apply();
            return texture;
        }
    }
}
