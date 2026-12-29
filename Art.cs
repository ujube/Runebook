using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Runebook
{
    // Görseller art/art.html'den üretilir ve DLL'in içine gömülür.
    static class Art
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D Texture(string name)
        {
            Texture2D t;
            if (Cache.TryGetValue(name, out t) && t != null) return t;
            using (var stream = typeof(Art).Assembly.GetManifestResourceStream(name + ".png"))
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                t = new Texture2D(2, 2, TextureFormat.RGBA32, name.StartsWith("tex_"));
                ImageConversion.LoadImage(t, memory.ToArray());
            }
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            return Cache[name] = t;
        }

        public static Sprite Sprite(string name, float pixelsPerUnit = 100f)
        {
            var t = Texture(name);
            return UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
        }

        public static Vector2[] Rectangle(float width, float depth)
        {
            float x = width / 2, z = depth / 2;
            return new[] { new Vector2(-x, -z), new Vector2(x, -z), new Vector2(x, z), new Vector2(-x, z) };
        }

        // Dışbükey taslaktan üst kenarı pahlı bir levha; doku üstten bakışla kaplanır.
        public static Mesh Slab(Vector2[] outline, float height, float topScale)
        {
            Vector2 min = outline.Aggregate(Vector2.Min), max = outline.Aggregate(Vector2.Max);
            var verts = new List<Vector3>();
            System.Func<int, float, float, Vector3> at = (i, y, s) =>
            {
                var p = outline[i % outline.Length] * s;
                return new Vector3(p.x, y, p.y);
            };
            System.Action<Vector3, Vector3, Vector3> face = (a, b, c) =>
            {
                bool outward = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3 - Vector3.up * height / 2) > 0;
                verts.Add(a); verts.Add(outward ? b : c); verts.Add(outward ? c : b);
            };
            float edge = height * 0.7f;
            for (int i = 0; i < outline.Length; i++)
            {
                face(Vector3.up * height, at(i, height, topScale), at(i + 1, height, topScale));
                face(Vector3.zero, at(i, 0, 1), at(i + 1, 0, 1));
                face(at(i, 0, 1), at(i + 1, 0, 1), at(i + 1, edge, 1));
                face(at(i, 0, 1), at(i + 1, edge, 1), at(i, edge, 1));
                face(at(i, edge, 1), at(i + 1, edge, 1), at(i + 1, height, topScale));
                face(at(i, edge, 1), at(i + 1, height, topScale), at(i, height, topScale));
            }
            var mesh = new Mesh();
            mesh.vertices = verts.ToArray();
            mesh.uv = verts.Select(v => new Vector2((v.x - min.x) / (max.x - min.x), (v.z - min.y) / (max.y - min.y))).ToArray();
            mesh.triangles = Enumerable.Range(0, verts.Count).ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
