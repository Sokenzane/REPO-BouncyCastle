using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BouncyCastle
{
    // One immutable copy of each resource. Only moving meshes get per-castle buffers.
    internal static class Model
    {
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly List<Binding> tape = new List<Binding>();
        internal static Material Vinyl, Interior;
        struct Binding
        {
            public int Patch, Vertex, I, J, K;
            public float A, B, C, Offset;
        }

        static Stream Stream(string name) => typeof(Plugin).Assembly.GetManifestResourceStream("BouncyCastle." + name)
            ?? throw new FileNotFoundException(name);
        static BinaryReader Open(string name) => new BinaryReader(new GZipStream(Stream(name + ".bin.gz"), CompressionMode.Decompress));

        static Material Load(string asset)
        {
            using var atlas = Open(asset + "_atlas");
            using var r = Open(asset + "_mesh");
            if (Encoding.ASCII.GetString(atlas.ReadBytes(4)) != "BMA1" || Encoding.ASCII.GetString(r.ReadBytes(4)) != "BMV1")
                throw new InvalidDataException(asset);
            int size = atlas.ReadInt32();
            var tex = new Texture2D(size, size, TextureFormat.RGB24, true)
            {
                filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave
            };
            // The file holds the full-size image only; Apply builds the smaller mip levels.
            tex.SetPixelData(atlas.ReadBytes(size * size * 3), 0);
            tex.Apply(true, true);
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mat = new Material(primitive.GetComponent<Renderer>().sharedMaterial.shader)
                { mainTexture = tex, hideFlags = HideFlags.HideAndDontSave };
            Object.DestroyImmediate(primitive);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", .38f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0);
            if (asset == "room" && mat.HasProperty("_EmissionMap"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", new Color(.32f,.27f,.23f));
            }

            int count = r.ReadInt32();
            Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < count; i++)
            {
                string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                int n = r.ReadInt32(), len = r.ReadInt32();
                var positions = new Vector3[n];
                var normals = new Vector3[n];
                var uv = new Vector2[n];
                var indices = new int[len];
                for (int j = 0; j < n; j++)
                {
                    positions[j] = V(); normals[j] = V();
                    uv[j] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                for (int j = 0; j < len; j++) indices[j] = r.ReadInt32();
                meshes[name] = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave,
                    vertices = positions, normals = normals, uv = uv, triangles = indices };
            }
            return mat;
        }

        internal static Transform Child(Transform parent, string name, Vector3 pos = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        internal static Transform Draw(Transform parent, string name, Material material)
        {
            var t = Child(parent, name);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[name];
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return t;
        }

        internal static void BuildMiniature(Transform root)
        {
            Vinyl = Load("castle");
            Interior = Load("room");
            using var csv = new StreamReader(Stream("castle_patches.csv"));
            csv.ReadLine();
            while (csv.ReadLine() is string line)
            {
                var s = line.Split(',');
                float F(int index) => float.Parse(s[index], CultureInfo.InvariantCulture);
                tape.Add(new Binding { Patch = s[0] == "Patch0" ? 0 : 1, Vertex = int.Parse(s[1]),
                    I = int.Parse(s[2]), J = int.Parse(s[3]), K = int.Parse(s[4]),
                    A = F(5), B = F(6), C = F(7), Offset = F(8) });
            }
            var visual = Child(root, "Vinyl", Vector3.down * CastlePrefab.HalfHeight);
            Draw(visual, "Castle", Vinyl);
            Draw(visual, "Blower", Vinyl);
            Draw(visual, "Patch0", Vinyl).gameObject.SetActive(false);
            Draw(visual, "Patch1", Vinyl).gameObject.SetActive(false);
        }

        sealed class Buffer
        {
            public readonly Mesh Mesh;
            public readonly Vector3[] P, N;
            public readonly Transform Node;
            public Buffer(Transform t)
            {
                Node = t;
                var filter = t.GetComponent<MeshFilter>();
                Mesh = Object.Instantiate(filter.sharedMesh);
                Mesh.hideFlags = HideFlags.DontSave;
                Mesh.MarkDynamic();
                filter.sharedMesh = Mesh;
                P = Mesh.vertices; N = Mesh.normals;
            }
            public void Upload()
            {
                Mesh.vertices = P; Mesh.normals = N;
                Mesh.RecalculateBounds();
            }
        }

        internal sealed class Skin
        {
            readonly Buffer shell;
            readonly Vector3[] full, flat, normals, low;
            readonly Buffer[] patches;
            readonly Transform blower;
            readonly Bounds bounds;
            readonly Dent[] dents = new Dent[8];
            int next, shown = -1;
            float previous = -1;
            bool moving;
            struct Dent { public Vector3 Point; public float Time, Depth; }

            internal Skin(Transform parent, string name)
            {
                shell = new Buffer(parent.Find(name));
                var mesh = meshes[name];
                var deflated = meshes[name + "Flat"];
                full = mesh.vertices; normals = mesh.normals;
                flat = deflated.vertices; low = deflated.normals;
                var b = mesh.bounds;
                b.Encapsulate(deflated.bounds);
                b.Expand(.55f);
                bounds = b;
                if (name == "Castle")
                {
                    patches = new[] { new Buffer(parent.Find("Patch0")), new Buffer(parent.Find("Patch1")) };
                    blower = parent.Find("Blower");
                }
            }

            internal void Land(Vector3 local, float speed)
            {
                dents[next++ % dents.Length] = new Dent { Point = local, Time = Time.time, Depth = Mathf.Min(.23f, speed * .013f) };
                moving = true;
            }

            internal void Update(float air, int count = 0)
            {
                if (!moving && previous == air && shown == count) return;
                int start = previous == air ? full.Length : 0;
                for (int i = start; i < full.Length; i++)
                {
                    shell.P[i] = Vector3.Lerp(flat[i], full[i], air);
                    shell.N[i] = Vector3.Lerp(low[i], normals[i], air).normalized;
                }
                if (moving)
                {
                    moving = false;
                    for (int i = 0; i < 3360; i++) shell.P[i].y = Mathf.Lerp(flat[i].y, full[i].y, air);
                    foreach (var d in dents)
                    {
                        float age = Time.time - d.Time;
                        if (age >= .65f || d.Depth <= 0) continue;
                        moving = true;
                        float displacement = d.Depth * Mathf.Exp(-6 * age) * Mathf.Cos(22 * age);
                        for (int i = 0; i < 3360; i++)
                        {
                            float x = full[i].x - d.Point.x, z = full[i].z - d.Point.z;
                            float w = 1 - (x*x + z*z) * .46f;
                            if (w > 0) shell.P[i].y -= displacement * w * w;
                        }
                    }
                }
                previous = air; shown = count;
                shell.Mesh.vertices = shell.P;
                if (start == 0) shell.Mesh.normals = shell.N;
                shell.Mesh.bounds = bounds;
                if (patches == null) return;
                blower.localScale = new Vector3(1, .36f + .64f * air, 1);
                foreach (var t in tape)
                {
                    if (t.Patch >= count) continue;
                    var patch = patches[t.Patch];
                    var n = (shell.N[t.I]*t.A + shell.N[t.J]*t.B + shell.N[t.K]*t.C).normalized;
                    patch.P[t.Vertex] = shell.P[t.I]*t.A + shell.P[t.J]*t.B + shell.P[t.K]*t.C + t.Offset*n;
                    patch.N[t.Vertex] = n;
                }
                for (int i = 0; i < patches.Length; i++)
                {
                    patches[i].Node.gameObject.SetActive(i < count);
                    if (i < count) patches[i].Upload();
                }
            }

            internal void Dispose()
            {
                Object.Destroy(shell.Mesh);
                if (patches != null) foreach (var p in patches) Object.Destroy(p.Mesh);
            }
        }
    }
}
