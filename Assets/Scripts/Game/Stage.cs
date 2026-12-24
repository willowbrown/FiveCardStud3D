using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stud.Game
{
    /// <summary>Builds the card room, the table and the chairs out of generated meshes.</summary>
    public sealed class Stage
    {
        public const float TableY = 0.76f, TableA = 1.45f, TableB = 0.95f;

        // Where each player sits. Seat 0 is the human, nearest the camera.
        public static readonly Vector3[] Seats =
        {
            new Vector3(0, 0, -1.28f), new Vector3(-1.68f, 0, -0.55f), new Vector3(-1.45f, 0, 0.87f),
            new Vector3(0, 0, 1.32f), new Vector3(1.45f, 0, 0.87f), new Vector3(1.68f, 0, -0.55f)
        };

        public static readonly Vector3[] CardSpots =
        {
            new Vector3(0, TableY, -0.28f), new Vector3(-0.99f, TableY, -0.27f), new Vector3(-0.8f, TableY, 0.33f),
            new Vector3(0, TableY, 0.63f), new Vector3(0.8f, TableY, 0.33f), new Vector3(0.99f, TableY, -0.27f)
        };

        public static readonly Vector3 DeckSpot = new Vector3(-0.36f, TableY + 0.02f, 0.09f);
        public static readonly Vector3 PotSpot = new Vector3(0, TableY, 0.08f);

        private readonly GameAssets assets;

        public Stage(GameAssets assets) { this.assets = assets; }

        public Material Paint(Color color, float smoothness = 0.2f, float metallic = 0, Texture texture = null, bool cutout = false)
        {
            var m = new Material(cutout ? assets.cutout : assets.lit);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (texture != null) m.SetTexture("_BaseMap", texture);
            return m;
        }

        public void Build(Transform parent)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.38f, 0.36f);

            Light(parent, LightType.Directional, new Vector3(0, 4, -3), Quaternion.Euler(38, 18, 0), new Color(1f, 0.95f, 0.88f), 0.85f, 0, true);
            Light(parent, LightType.Point, new Vector3(0, 2.3f, 0), Quaternion.identity, new Color(1f, 0.82f, 0.56f), 2.2f, 5, false);
            Light(parent, LightType.Point, new Vector3(-2.6f, 2.0f, 1.8f), Quaternion.identity, new Color(0.55f, 0.65f, 1f), 1.6f, 6, false);

            var felt = Paint(Color.white, 0.05f, 0, Art.Noise(new Color(0.04f, 0.33f, 0.19f), 0.22f, 1, 3));
            var wood = Paint(Color.white, 0.55f, 0, Art.Noise(new Color(0.25f, 0.11f, 0.05f), 0.45f, 5, 11));
            var leather = Paint(Color.white, 0.42f, 0, Art.Noise(new Color(0.13f, 0.07f, 0.05f), 0.25f, 1, 5));
            var brass = Paint(new Color(0.85f, 0.65f, 0.28f), 0.75f, 0.9f);

            // Table: cloth, padded rail, brass trim, apron and pedestal.
            Add(parent, "Felt", Ring(0, 0, TableA, TableB, TableY, TableY), felt);
            Add(parent, "Trim", Tube(TableA - 0.14f, TableB - 0.14f, TableY + 0.001f, 0.006f), brass);
            Add(parent, "Rail", Tube(TableA + 0.02f, TableB + 0.02f, TableY + 0.01f, 0.065f), leather);
            Add(parent, "Apron", Ring(TableA + 0.04f, TableB + 0.04f, TableA - 0.06f, TableB - 0.06f, TableY, TableY - 0.13f), wood);
            Box(parent, "Column", new Vector3(0, 0.34f, 0), new Vector3(0.5f, 0.62f, 0.32f), wood);
            Box(parent, "Foot", new Vector3(0, 0.03f, 0), new Vector3(1.3f, 0.06f, 0.7f), wood);

            // Room.
            var carpet = Paint(Color.white, 0.02f, 0, Art.Noise(new Color(0.20f, 0.04f, 0.07f), 0.5f, 1, 21));
            carpet.SetTextureScale("_BaseMap", new Vector2(8, 8));
            Box(parent, "Floor", new Vector3(0, -0.05f, 1), new Vector3(14, 0.1f, 12), carpet);
            var wall = Paint(new Color(0.10f, 0.13f, 0.15f), 0.1f);
            Box(parent, "BackWall", new Vector3(0, 2, 4.2f), new Vector3(14, 4, 0.1f), wall);
            Box(parent, "LeftWall", new Vector3(-5.2f, 2, 1), new Vector3(0.1f, 4, 12), wall);
            Box(parent, "RightWall", new Vector3(5.2f, 2, 1), new Vector3(0.1f, 4, 12), wall);
            Box(parent, "Wainscot", new Vector3(0, 0.55f, 4.12f), new Vector3(10.4f, 1.1f, 0.06f), wood);
            Box(parent, "Rail2", new Vector3(0, 1.13f, 4.08f), new Vector3(10.4f, 0.06f, 0.1f), brass);
            var glow = assets.glow;
            for (int i = -2; i <= 2; i++)
            {
                Box(parent, "Frame", new Vector3(i * 1.7f, 2.05f, 4.11f), new Vector3(0.9f, 0.7f, 0.05f), brass);
                Box(parent, "Picture", new Vector3(i * 1.7f, 2.05f, 4.08f), new Vector3(0.8f, 0.6f, 0.02f),
                    Paint(Color.white, 0.2f, 0, Art.Noise(new Color(0.12f + 0.03f * (i + 2), 0.17f, 0.22f - 0.02f * (i + 2)), 0.9f, 1.6f, 40 + i)));
                Box(parent, "Sconce", new Vector3(i * 1.7f + 0.85f, 1.85f, 4.08f), new Vector3(0.07f, 0.2f, 0.07f), glow);
            }

            foreach (var seat in Seats) Chair(parent, seat, wood, leather);
        }

        private void Chair(Transform parent, Vector3 seat, Material wood, Material leather)
        {
            var chair = new GameObject("Chair").transform;
            chair.SetParent(parent, false);
            chair.localPosition = seat;
            chair.localRotation = Quaternion.LookRotation(-new Vector3(seat.x, 0, seat.z).normalized);
            Box(chair, "Seat", new Vector3(0, 0.43f, -0.04f), new Vector3(0.48f, 0.08f, 0.46f), leather);
            Box(chair, "Back", new Vector3(0, 0.74f, -0.29f), new Vector3(0.46f, 0.52f, 0.07f), leather);
            Box(chair, "Crest", new Vector3(0, 1.02f, -0.29f), new Vector3(0.5f, 0.05f, 0.09f), wood);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Box(chair, "Leg", new Vector3(x * 0.2f, 0.2f, -0.04f + z * 0.19f), new Vector3(0.05f, 0.4f, 0.05f), wood);
        }

        private static void Light(Transform parent, LightType type, Vector3 position, Quaternion rotation,
            Color color, float intensity, float range, bool shadows)
        {
            var light = new GameObject(type + " light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.SetPositionAndRotation(position, rotation);
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            if (range > 0) light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowBias = 0.02f;
        }

        public static GameObject Add(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        public static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var go = Add(parent, name, Cube(), material);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            return go;
        }

        private static Mesh cube;

        private static Mesh Cube()
        {
            if (cube != null) return cube;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            Vector3[] normals = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (var n in normals)
            {
                var a = new Vector3(n.y, n.z, n.x);
                var b = Vector3.Cross(n, a);
                int s = v.Count;
                v.Add((n - a - b) * 0.5f); v.Add((n + a - b) * 0.5f); v.Add((n + a + b) * 0.5f); v.Add((n - a + b) * 0.5f);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            return cube = Finish(v, uv, t);
        }

        /// <summary>A band between two ellipses; with both at the same height it is a flat disc or ring.</summary>
        private static Mesh Ring(float outerA, float outerB, float innerA, float innerB, float outerY, float innerY)
        {
            const int n = 96;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            bool disc = outerA == 0;
            for (int i = 0; i <= n; i++)
            {
                float angle = i * 2 * Mathf.PI / n, c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                var p0 = new Vector3(c * innerA, innerY, s * innerB);
                var p1 = disc ? new Vector3(0, outerY, 0) : new Vector3(c * outerA, outerY, s * outerB);
                v.Add(p0); v.Add(p1);
                if (disc) { uv.Add(new Vector2(p0.x, p0.z)); uv.Add(Vector2.zero); }
                else { uv.Add(new Vector2(i / (float)n * 6, 0)); uv.Add(new Vector2(i / (float)n * 6, 1)); }
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 2;
                if (disc) t.AddRange(new[] { a, a + 1, a + 2 });
                else t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            return Finish(v, uv, t);
        }

        /// <summary>A round bar bent into an ellipse.</summary>
        private static Mesh Tube(float a, float b, float y, float radius)
        {
            const int n = 96, m = 14;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float angle = i * 2 * Mathf.PI / n, c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                var centre = new Vector3(c * a, y, s * b);
                var outward = new Vector3(c * b, 0, s * a).normalized;
                for (int j = 0; j <= m; j++)
                {
                    float phi = j * 2 * Mathf.PI / m;
                    v.Add(centre + (outward * Mathf.Cos(phi) + Vector3.up * Mathf.Sin(phi)) * radius);
                    uv.Add(new Vector2(i / (float)n * 10, j / (float)m));
                }
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                {
                    int p = i * (m + 1) + j, q = p + m + 1;
                    t.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q });
                }
            return Finish(v, uv, t);
        }

        private static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>A short cylinder used for chips.</summary>
        public static Mesh Disc(float radius, float height)
        {
            const int n = 28;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            v.Add(new Vector3(0, height, 0));
            uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= n; i++)
            {
                float a = i * 2 * Mathf.PI / n;
                v.Add(new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius));
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < n; i++) t.AddRange(new[] { 0, i + 2, i + 1 });
            int side = v.Count;
            for (int i = 0; i <= n; i++)
            {
                float a = i * 2 * Mathf.PI / n;
                var p = new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
                v.Add(p); v.Add(p + Vector3.up * height);
                float u = 0.5f + Mathf.Cos(a) * 0.49f, w = 0.5f + Mathf.Sin(a) * 0.49f;
                uv.Add(new Vector2(u, w)); uv.Add(new Vector2(u, w));
            }
            for (int i = 0; i < n; i++)
            {
                int p = side + i * 2;
                t.AddRange(new[] { p, p + 1, p + 2, p + 1, p + 3, p + 2 });
            }
            return Finish(v, uv, t);
        }

        /// <summary>A flat card face lying on the table, readable from the camera side.</summary>
        public static Mesh Quad(float width, float depth)
        {
            float w = width / 2, d = depth / 2;
            var v = new List<Vector3> { new Vector3(-w, 0, -d), new Vector3(-w, 0, d), new Vector3(w, 0, d), new Vector3(w, 0, -d) };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            var t = new List<int> { 0, 1, 2, 0, 2, 3 };
            return Finish(v, uv, t);
        }
    }
}

