using System.IO;
using Stud.Core;
using Stud.Game;
using UnityEditor;
using UnityEngine;

/// <summary>Paints the game icon: a royal flush fanned over a poker table with a chip.</summary>
public static class IconArt
{
    private const int Size = 1024;

    public static void Create()
    {
        Directory.CreateDirectory("Assets/Icon");
        var background = Background();
        var front = new Color[Size * Size];
        Foreground(front, 1f);

        var full = (Color[])background.Clone();
        for (int i = 0; i < full.Length; i++) full[i] = Over(full[i], front[i]);
        Save("Assets/Icon/AppIcon.png", full);

        // Android adaptive icons crop the edges, so their artwork is drawn smaller.
        var small = new Color[Size * Size];
        Foreground(small, 0.68f);
        Save("Assets/Icon/AdaptiveBack.png", background);
        Save("Assets/Icon/AdaptiveFront.png", small);
    }

    private static Color[] Background()
    {
        var pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = (x - 512) / 720f, dy = (y - 420) / 720f;
                pixels[y * Size + x] = Color.Lerp(new Color(0.07f, 0.55f, 0.33f), new Color(0.01f, 0.09f, 0.07f),
                    Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * Size + x].a = 1;
            }
        return pixels;
    }

    private static void Foreground(Color[] target, float scale)
    {
        // Five cards fanned around a point below the icon.
        var pivot = new Vector2(512, 1180);
        for (int i = 0; i < 5; i++)
        {
            var card = Art.CardFace(new Card(10 + i, 3));
            float angle = (i - 2) * 11f;
            Stamp(target, card, pivot, angle, new Vector2(0, -690), new Vector2(330, 462), scale);
        }

        var chip = new Raster(520, 520, new Color32(0, 0, 0, 0));
        var gold = new Color32(236, 190, 70, 255);
        var red = new Color32(176, 22, 44, 255);
        var white = new Color32(245, 240, 228, 255);
        chip.Circle(260, 260, 258, new Color32(0, 0, 0, 110));
        chip.Circle(260, 260, 244, gold);
        chip.Circle(260, 260, 226, red);
        chip.Fill(0, 0, 520, 520, (x, y) =>
        {
            float dx = x - 260, dy = y - 260, d = Mathf.Sqrt(dx * dx + dy * dy);
            return d > 170 && d < 226 && Mathf.Repeat(Mathf.Atan2(dy, dx) * 8 / (2 * Mathf.PI), 1) < 0.38f;
        }, white);
        chip.Circle(260, 260, 165, gold);
        chip.Circle(260, 260, 150, new Color32(20, 20, 28, 255));
        chip.Suit(3, 260, 264, 100, gold);
        var texture = chip.ToTexture(false);
        Stamp(target, texture, new Vector2(512, 728), 0, Vector2.zero, new Vector2(500, 500), scale);
        Object.DestroyImmediate(texture);
    }

    /// <summary>Draws a texture, rotated about a pivot. Coordinates run down from the top left.</summary>
    private static void Stamp(Color[] target, Texture2D source, Vector2 pivot, float degrees, Vector2 centre, Vector2 size, float scale)
    {
        float cos = Mathf.Cos(degrees * Mathf.Deg2Rad), sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
        var middle = new Vector2(512, 512);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var sum = new Color(0, 0, 0, 0);
                float weight = 0;
                for (int s = 0; s < 4; s++)
                {
                    var p = new Vector2(x + 0.25f + 0.5f * (s % 2), y + 0.25f + 0.5f * (s / 2));
                    p = (p - middle) / scale + middle - pivot;
                    var local = new Vector2(p.x * cos + p.y * sin, -p.x * sin + p.y * cos) - centre;
                    float u = local.x / size.x + 0.5f, v = local.y / size.y + 0.5f;
                    if (u < 0 || u > 1 || v < 0 || v > 1) continue;
                    var c = source.GetPixelBilinear(u, 1 - v);
                    sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                    weight += c.a;
                }
                if (weight <= 0) continue;
                var colour = new Color(sum.r / weight, sum.g / weight, sum.b / weight, sum.a / 4);
                // Textures are stored bottom row first.
                int index = (Size - 1 - y) * Size + x;
                target[index] = Over(target[index], colour);
            }
    }

    private static Color Over(Color under, Color over)
    {
        float a = over.a + under.a * (1 - over.a);
        if (a <= 0) return new Color(0, 0, 0, 0);
        var c = (over * over.a + under * under.a * (1 - over.a)) / a;
        c.a = a;
        return c;
    }

    private static void Save(string path, Color[] pixels)
    {
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
    }
}
