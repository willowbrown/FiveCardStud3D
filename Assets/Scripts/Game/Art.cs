using System.Collections.Generic;
using Stud.Core;
using UnityEngine;

namespace Stud.Game
{
    public static class Art
    {
        public const int CardW = 250, CardH = 350;
        private static readonly Dictionary<int, Texture2D> faces = new Dictionary<int, Texture2D>();
        private static Texture2D back;

        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Paper = new Color32(250, 248, 240, 255);
        private static readonly Color32 Edge = new Color32(120, 115, 100, 255);
        private static readonly Color32 Red = new Color32(186, 20, 38, 255);
        private static readonly Color32 Black = new Color32(22, 22, 28, 255);
        private static readonly Color32 Gold = new Color32(212, 170, 72, 255);

        // Pip positions (column -1..1, row -1..1) for the cards 2 to 10.
        private static readonly string[] Pips =
        {
            "0,-1 0,1", "0,-1 0,0 0,1", "-1,-1 1,-1 -1,1 1,1", "-1,-1 1,-1 0,0 -1,1 1,1",
            "-1,-1 1,-1 -1,0 1,0 -1,1 1,1", "-1,-1 1,-1 -1,0 1,0 0,-.5 -1,1 1,1",
            "-1,-1 1,-1 -1,0 1,0 0,-.5 0,.5 -1,1 1,1",
            "-1,-1 1,-1 -1,-.33 1,-.33 0,0 -1,.33 1,.33 -1,1 1,1",
            "-1,-1 1,-1 -1,-.33 1,-.33 0,-.66 0,.66 -1,.33 1,.33 -1,1 1,1"
        };

        public static Texture2D CardFace(Card card)
        {
            if (faces.TryGetValue(card.Id, out var cached)) return cached;

            var r = NewCard();
            var ink = card.Suit == 1 || card.Suit == 2 ? Red : Black;
            string rank = Card.RankText(card.Rank);

            // Large corner indices keep the cards readable on a phone.
            r.Text(rank, 42, 20, 62, 11, ink);
            r.Suit(card.Suit, 42, 114, 24, ink);
            r.Text(rank, CardW - 42, CardH - 82, 62, 11, ink, true);
            r.Suit(card.Suit, CardW - 42, CardH - 114, 24, ink, true);

            if (card.Rank == 14)
            {
                r.Suit(card.Suit, 125, 175, 66, ink);
            }
            else if (card.Rank > 10)
            {
                r.RoundRect(68, 70, 182, 280, 10, Gold);
                r.RoundRect(74, 76, 176, 274, 7, new Color32(245, 232, 196, 255));
                // crown
                r.Fill(88, 92, 162, 134, (x, y) =>
                {
                    float t = (x - 88) / 74f, peak = Mathf.Abs(Mathf.Repeat(t * 4, 2) - 1);
                    return t >= 0 && t <= 1 && y <= 134 && y >= 94 + (1 - peak) * 22;
                }, Gold);
                r.Text(rank, 125, 148, 66, 14, ink);
                r.Suit(card.Suit, 125, 244, 22, ink);
            }
            else
            {
                foreach (var spot in Pips[card.Rank - 2].Split(' '))
                {
                    var p = spot.Split(',');
                    float col = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
                    float row = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
                    r.Suit(card.Suit, 125 + col * 40, 175 + row * 108, 21, ink, row > 0);
                }
            }
            return faces[card.Id] = r.ToTexture();
        }

        public static Texture2D CardBack()
        {
            if (back != null) return back;
            var r = NewCard();
            var deep = new Color32(108, 14, 34, 255);
            r.RoundRect(14, 14, CardW - 14, CardH - 14, 12, deep);
            r.Fill(22, 22, CardW - 22, CardH - 22,
                (x, y) => x > 22 && x < CardW - 22 && y > 22 && y < CardH - 22
                          && (Mathf.Repeat(x + y, 26) < 3 || Mathf.Repeat(x - y, 26) < 3), Gold);
            r.Circle(125, 175, 56, Gold);
            r.Circle(125, 175, 49, deep);
            r.Suit(3, 125, 175, 34, Gold);
            return back = r.ToTexture();
        }

        private static Raster NewCard()
        {
            var r = new Raster(CardW, CardH, Clear);
            r.RoundRect(0, 0, CardW, CardH, 18, Edge);
            r.RoundRect(3, 3, CardW - 3, CardH - 3, 16, Paper);
            return r;
        }

        public static Texture2D ChipTop(Color32 color)
        {
            var r = new Raster(128, 128, color);
            var white = new Color32(235, 232, 225, 255);
            r.Fill(0, 0, 128, 128, (x, y) =>
            {
                float dx = x - 64, dy = y - 64, d = Mathf.Sqrt(dx * dx + dy * dy);
                return d > 46 && Mathf.Repeat(Mathf.Atan2(dy, dx) * 6 / (2 * Mathf.PI), 1) < 0.4f;
            }, white);
            r.Circle(64, 64, 38, white);
            r.Circle(64, 64, 33, color);
            r.Suit(3, 64, 64, 18, white);
            return r.ToTexture();
        }

        /// <summary>Grainy texture used for felt, carpet, leather and wood.</summary>
        public static Texture2D Noise(Color baseColor, float amount, float stretch, int seed, int size = 256)
        {
            var pixels = new Color[size * size];
            var random = new System.Random(seed);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float grain = (float)random.NextDouble() - 0.5f;
                    float wave = Mathf.PerlinNoise(x / (size / 6f) * (1f / stretch) + seed, y / (size / 6f) * stretch) - 0.5f;
                    float k = 1 + amount * (grain * 0.6f + wave * 1.4f);
                    pixels[y * size + x] = new Color(baseColor.r * k, baseColor.g * k, baseColor.b * k, 1);
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Mirror, anisoLevel = 8 };
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
