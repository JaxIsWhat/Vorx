/*
 * Vorx  Modules/Categories/GoreAssets.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Vorx
 * https://github.com/JaxIsWhat/Vorx
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEngine;
using Vorx.Core;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Vorx.Modules.Categories
{
    /// <summary>
    /// Loads the embedded gore textures, audio clips, materials, and procedural gore meshes.
    /// Asset format and visual building blocks are adapted from Gore 2 (goreilla alfa 2.16.0)
    /// and extended with additional mesh factories and runtime tinting for Vorx's blood colors.
    /// </summary>
    public static class GoreAssets
    {
        private const string ResourcePrefix = "Vorx.Resources.Gore.";

        private static bool loadAttempted;
        private static bool loaded;
        private static Shader transparentShader;
        private static Shader solidShader;

        public static Material[] Splats;
        public static Material[] Pools;
        public static Material[] Stains;
        public static Material[] Streaks;
        public static Material Fur;
        public static Material Face;
        public static Material Drop;
        public static Material Mist;
        public static Material Flesh;
        public static Material Bone;
        public static Material Trickle;
        public static Material Print;
        public static Material Smear;
        public static Material Gut;
        public static Material Organ;
        public static Texture2D ScreenTexture;

        public static AudioClip Tear;
        public static AudioClip Splat;
        public static AudioClip Snap;
        public static AudioClip DripSound;

        public static Mesh StrandMesh;
        public static Mesh MeatMesh;
        public static Mesh LimbMesh;
        public static Mesh BallMesh;
        public static Mesh VertebraMesh;
        public static Mesh ProcessMesh;
        public static Mesh BoneMesh;
        public static Mesh ChunkMesh;
        public static Mesh BrokenShaftMesh;
        public static Mesh MarrowMesh;
        public static Mesh SkullMesh;
        public static Mesh HeartMesh;
        public static Mesh LiverMesh;
        public static Mesh LungMesh;
        public static Mesh KidneyMesh;
        public static Mesh StomachMesh;
        public static Mesh RibMesh;

        public static Color BloodTint { get; private set; } = Color.white;
        public static bool IsLoaded => loaded;

        public static float Hash01(int seed, int salt)
        {
            unchecked
            {
                uint x = (uint)seed * 747796405u + (uint)salt * 2891336453u + 0x9E3779B9u;
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                x ^= x >> 16;
                return (x & 0xFFFFFFu) / 16777216f;
            }
        }

        public static float Range(int seed, int salt, float min, float max) =>
            min + (max - min) * Hash01(seed, salt);

        public static int RangeInt(int seed, int salt, int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                return minInclusive;
            int span = maxExclusive - minInclusive;
            return minInclusive + (int)(Hash01(seed, salt) * span) % span;
        }

        public static bool EnsureLoaded()
        {
            if (loaded)
                return true;
            if (loadAttempted)
                return false;

            loadAttempted = true;
            try
            {
                transparentShader = PickShader("Sprites/Default", "UI/Default", "Unlit/Transparent",
                    "Universal Render Pipeline/2D/Sprite-Unlit-Default");
                solidShader = PickShader("Universal Render Pipeline/Unlit", "Unlit/Texture", "Standard") ?? transparentShader;
                if (transparentShader == null || solidShader == null)
                {
                    Logs.LogError("Gore assets could not find a usable shader.");
                    return false;
                }

                Splats = new Material[4];
                for (int i = 0; i < Splats.Length; i++)
                    Splats[i] = LoadMaterial(transparentShader, "splat" + i, false);
                Pools = new Material[2];
                for (int i = 0; i < Pools.Length; i++)
                    Pools[i] = LoadMaterial(transparentShader, "pool" + i, false);
                Stains = new Material[3];
                for (int i = 0; i < Stains.Length; i++)
                    Stains[i] = LoadMaterial(transparentShader, "stain" + i, false);
                Streaks = new Material[2];
                for (int i = 0; i < Streaks.Length; i++)
                    Streaks[i] = LoadMaterial(transparentShader, "streak" + i, false);

                Trickle = LoadMaterial(transparentShader, "run", false);
                Print = LoadMaterial(transparentShader, "print", false);
                Smear = LoadMaterial(transparentShader, "smear", false);
                Face = LoadMaterial(transparentShader, "face", false);
                Mist = LoadMaterial(transparentShader, "mist", false);
                Drop = LoadMaterial(transparentShader, "drop", false);
                Fur = LoadMaterial(solidShader, "fur", false);
                Flesh = LoadMaterial(solidShader, "flesh", true);
                Gut = LoadMaterial(solidShader, "gut", true);
                Organ = LoadMaterial(solidShader, "organ", false);
                Bone = LoadMaterial(solidShader, "bone", false);
                ScreenTexture = LoadTexture("screen", false);

                Tear = LoadClip("tear");
                Splat = LoadClip("splat");
                Snap = LoadClip("snap");
                DripSound = LoadClip("drip");

                EnsureMeshes();
                BloodTint = Color.white;
                loaded = true;
                return true;
            }
            catch (Exception exception)
            {
                Logs.LogError("Could not load embedded gore assets: " + exception);
                loaded = false;
                return false;
            }
        }

        private static Shader PickShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    Shader shader = Shader.Find(names[i]);
                    if (shader != null && shader.isSupported)
                        return shader;
                }
                catch { }
            }
            return null;
        }

        private static byte[] ReadResource(string fileName)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            Stream stream = assembly.GetManifestResourceStream(ResourcePrefix + fileName);
            if (stream == null)
            {
                string[] names = assembly.GetManifestResourceNames();
                for (int i = 0; i < names.Length; i++)
                {
                    if (names[i].EndsWith(".Gore." + fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        stream = assembly.GetManifestResourceStream(names[i]);
                        break;
                    }
                }
            }
            if (stream == null)
                throw new FileNotFoundException("Missing embedded gore resource: " + fileName);

            using (stream)
            using (MemoryStream memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }

        private static Texture2D LoadTexture(string name, bool clamp)
        {
            byte[] data = ReadResource(name + ".tex");
            if (data.Length < 8)
                throw new InvalidDataException("Gore texture is truncated: " + name);

            int size = BitConverter.ToInt32(data, 0);
            if (size <= 0 || size > 2048)
                throw new InvalidDataException("Gore texture has an invalid size: " + name);

            byte[] raw;
            using (MemoryStream compressed = new MemoryStream(data, 4, data.Length - 4))
            using (DeflateStream deflate = new DeflateStream(compressed, CompressionMode.Decompress))
            using (MemoryStream output = new MemoryStream())
            {
                deflate.CopyTo(output);
                raw = output.ToArray();
            }

            int pixelCount = size * size;
            if (raw.Length < pixelCount * 4)
                throw new InvalidDataException("Gore texture pixel data is truncated: " + name);

            Color32[] pixels = new Color32[pixelCount];
            for (int i = 0; i < pixelCount; i++)
                pixels[i] = new Color32(raw[i * 4], raw[i * 4 + 1], raw[i * 4 + 2], raw[i * 4 + 3]);

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.name = "VorxGore_" + name;
            texture.SetPixels32(pixels);
            texture.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            texture.Apply(true, true);
            return texture;
        }

        private static AudioClip LoadClip(string name)
        {
            byte[] data = ReadResource(name + ".pcm");
            int sampleCount = data.Length / 2;
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
                samples[i] = BitConverter.ToInt16(data, i * 2) / 32768f;

            AudioClip clip = AudioClip.Create("VorxGore_" + name, sampleCount, 1, 22050, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static Material LoadMaterial(Shader shader, string name, bool clamp)
        {
            Texture2D texture = LoadTexture(name, clamp);
            Material material = new Material(shader);
            material.name = "VorxGore_" + name;
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap"))
                material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_Cull"))
                material.SetFloat("_Cull", 0f);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", Color.white);
            return material;
        }

        public static void SetMaterialColor(Material material, Color color)
        {
            if (material == null)
                return;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            try { material.color = color; } catch { }
        }

        public static void ApplyBloodTint(Color bloodColor)
        {
            if (!loaded)
                return;

            Color baseColor = new Color(0.62f, 0.025f, 0.025f, 1f);
            Color tint = new Color(
                Mathf.Clamp(bloodColor.r / baseColor.r, 0f, 6f),
                Mathf.Clamp(bloodColor.g / baseColor.g, 0f, 6f),
                Mathf.Clamp(bloodColor.b / baseColor.b, 0f, 6f),
                1f);
            BloodTint = tint;

            if (Splats != null)
                for (int i = 0; i < Splats.Length; i++)
                    SetMaterialColor(Splats[i], tint);
            if (Pools != null)
                for (int i = 0; i < Pools.Length; i++)
                    SetMaterialColor(Pools[i], tint);
            if (Stains != null)
                for (int i = 0; i < Stains.Length; i++)
                    SetMaterialColor(Stains[i], tint);
            if (Streaks != null)
                for (int i = 0; i < Streaks.Length; i++)
                    SetMaterialColor(Streaks[i], tint);
            SetMaterialColor(Trickle, tint);
            SetMaterialColor(Print, tint);
            SetMaterialColor(Smear, tint);
        }

        public static void ApplyBodyTint(Color fur, Color face, Color bone)
        {
            if (!loaded)
                return;
            SetMaterialColor(Fur, fur);
            SetMaterialColor(Face, face);
            SetMaterialColor(Bone, bone);
        }

        public static Color ScreenTint
        {
            get
            {
                Color tint = BloodTint;
                return new Color(Mathf.Clamp01(tint.r), Mathf.Clamp01(tint.g), Mathf.Clamp01(tint.b), 1f);
            }
        }

        public static GameObject CreatePiece(string name, Mesh mesh, Material material, Transform parent)
        {
            if (mesh == null)
                return null;
            GameObject piece = new GameObject(name);
            piece.layer = 2;
            if (parent != null)
                piece.transform.SetParent(parent, false);
            MeshFilter filter = piece.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return piece;
        }

        public static GameObject CreateBrokenBone(Transform parent)
        {
            if (!EnsureLoaded())
                return null;
            GameObject bone = CreatePiece("VorxGoreBrokenBone", BrokenShaftMesh, Bone, parent);
            if (bone == null)
                return null;
            GameObject marrow = CreatePiece("VorxGoreMarrow", MarrowMesh, Flesh, bone.transform);
            if (marrow != null)
                marrow.transform.localPosition = new Vector3(0f, 0.031f, 0f);
            return bone;
        }

        public static GameObject CreateOrgan(int kind, Transform parent)
        {
            if (!EnsureLoaded())
                return null;
            switch (kind)
            {
                case 0:
                    return CreatePiece("VorxGoreHeart", HeartMesh, Organ, parent);
                case 1:
                    return CreatePiece("VorxGoreLiver", LiverMesh, Organ, parent);
                case 2:
                    return CreatePiece("VorxGoreLung", LungMesh, Gut, parent);
                case 3:
                    return CreatePiece("VorxGoreKidney", KidneyMesh, Organ, parent);
                default:
                    return CreatePiece("VorxGoreStomach", StomachMesh, Gut, parent);
            }
        }

        private static void EnsureMeshes()
        {
            if (StrandMesh != null)
                return;

            StrandMesh = Lathe(new[] { 0f, 0.3f, 0.5f, 0.7f, 1f }, new[] { 1f, 0.55f, 0.4f, 0.6f, 0.9f }, 6, 0.25f);
            MeatMesh = Lathe(new[] { -0.03f, 0f, 0.03f, 0.055f }, new[] { 0.05f, 0.065f, 0.045f, 0.004f }, 14, 0.45f);
            LimbMesh = Lathe(new[] { -0.17f, -0.15f, -0.02f, 0.12f, 0.19f, 0.22f }, new[] { 0.055f, 0.065f, 0.055f, 0.045f, 0.055f, 0.002f }, 12, 0.04f);
            BallMesh = Lathe(new[] { -0.13f, -0.11f, -0.05f, 0.03f, 0.1f, 0.135f }, new[] { 0.06f, 0.095f, 0.13f, 0.13f, 0.09f, 0.002f }, 14, 0.03f);
            VertebraMesh = Lathe(new[] { -0.012f, -0.009f, 0f, 0.009f, 0.012f }, new[] { 0.001f, 0.022f, 0.017f, 0.022f, 0.001f }, 12, 0.05f);
            ProcessMesh = Lathe(new[] { 0f, 0.012f, 0.034f }, new[] { 0.009f, 0.007f, 0.002f }, 7, 0.1f);
            BoneMesh = Lathe(new[] { -0.11f, -0.095f, -0.06f, 0f, 0.06f, 0.095f, 0.11f }, new[] { 0.001f, 0.032f, 0.015f, 0.013f, 0.015f, 0.032f, 0.001f }, 10, 0f);
            ChunkMesh = Lathe(new[] { -0.035f, -0.02f, 0f, 0.022f, 0.035f }, new[] { 0.001f, 0.03f, 0.038f, 0.026f, 0.001f }, 9, 0.35f);

            BrokenShaftMesh = BrokenShaft();
            MarrowMesh = Blob(6, 8, d => new Vector3(d.x * 0.0085f, d.y * 0.004f, d.z * 0.0085f));
            SkullMesh = Blob(12, 16, d => d * (1f + 0.02f * Mathf.Sin(d.x * 7f + d.y * 5f)));
            HeartMesh = Blob(12, 14, d =>
            {
                float taper = 0.62f + 0.38f * d.y;
                float dip = d.y > 0.4f ? 0.012f * Mathf.Max(0f, 1f - Mathf.Abs(d.x) * 4f) : 0f;
                return new Vector3(d.x * 0.042f * taper + 0.006f * d.y, d.y * 0.052f - dip, d.z * 0.034f * taper);
            });
            LiverMesh = Blob(12, 16, d => new Vector3(d.x * 0.085f, d.y * 0.036f * (0.62f + 0.38f * d.x) + 0.012f * d.x * d.x, d.z * 0.05f));
            LungMesh = Blob(12, 14, d => new Vector3(d.x * 0.038f * (1f - 0.35f * d.y) * (d.x > 0f ? 0.6f : 1f), d.y * 0.088f, d.z * 0.05f * (1f - 0.25f * d.y)));
            KidneyMesh = Blob(10, 12, d => new Vector3(d.x * 0.02f + 0.012f * (1f - d.y * d.y) - 0.006f, d.y * 0.034f, d.z * 0.017f));
            StomachMesh = Blob(12, 14, d => new Vector3(d.x * 0.036f + 0.028f * d.y * d.y, d.y * 0.062f, d.z * 0.034f * (0.75f + 0.25f * d.y)));

            Vector3[] ribPath = new Vector3[9];
            float[] ribRadius = new float[9];
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f * 2f - 1f;
                ribPath[i] = new Vector3(t * 0.5f, 0.16f * (1f - t * t), 0f);
                ribRadius[i] = 0.062f + 0.012f * t;
            }
            RibMesh = Tube(ribPath, ribRadius, 7);
        }

        private static Mesh Lathe(float[] height, float[] radius, int segments, float jitter)
        {
            int rings = height.Length;
            int columns = segments + 1;
            Vector3[] vertices = new Vector3[rings * columns];
            Vector2[] uv = new Vector2[rings * columns];
            Color[] colors = new Color[rings * columns];
            int[] triangles = new int[(rings - 1) * segments * 6];
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < columns; j++)
                {
                    int index = i * columns + j;
                    float angle = j * Mathf.PI * 2f / segments;
                    float r = radius[i] * (j == segments ? 1f : 1f + Random.Range(-jitter, jitter));
                    vertices[index] = j == segments
                        ? vertices[i * columns]
                        : new Vector3(Mathf.Cos(angle) * r, height[i], Mathf.Sin(angle) * r);
                    uv[index] = new Vector2((float)j / segments, (float)i / (rings - 1));
                    colors[index] = Color.white;
                }
            }
            int t = 0;
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int seg = 0; seg < segments; seg++)
                {
                    int a = ring * columns + seg;
                    int b = a + columns;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                }
            }
            return Build(vertices, uv, colors, triangles);
        }

        private static Mesh Tube(Vector3[] path, float[] radius, int sides)
        {
            Vector3[] vertices = new Vector3[path.Length * (sides + 1)];
            Vector2[] uv = new Vector2[vertices.Length];
            TubePoints(path, radius, sides, vertices);
            for (int i = 0; i < path.Length; i++)
            {
                for (int j = 0; j <= sides; j++)
                    uv[i * (sides + 1) + j] = new Vector2((float)j / sides, (float)i / 6f);
            }
            return Build(vertices, uv, White(vertices.Length), Grid(path.Length - 1, sides));
        }

        public static void TubePoints(Vector3[] path, float[] radius, int sides, Vector3[] into)
        {
            Vector3 normal = Vector3.right;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 tangent = path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)];
                tangent = tangent.sqrMagnitude < 1e-12f ? Vector3.up : tangent.normalized;
                normal -= tangent * Vector3.Dot(normal, tangent);
                if (normal.sqrMagnitude < 0.0001f)
                    normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) > 0.9f ? Vector3.right : Vector3.up);
                normal = normal.normalized;
                Vector3 binormal = Vector3.Cross(normal, tangent);
                for (int j = 0; j <= sides; j++)
                {
                    float angle = Mathf.PI * 2f * j / sides;
                    into[i * (sides + 1) + j] = path[i] + (normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle)) * radius[i];
                }
            }
        }

        private static Mesh BrokenShaft()
        {
            float[] rings = { -0.05f, 0f, 0.03f, 0.045f, 0.03f };
            float[] radii = { 0.013f, 0.0125f, 0.0135f, 0.0125f, 0.0085f };
            int sides = 12;
            int columns = sides + 1;
            Vector3[] vertices = new Vector3[rings.Length * columns];
            Vector2[] uv = new Vector2[vertices.Length];
            for (int i = 0; i < rings.Length; i++)
            {
                for (int j = 0; j <= sides; j++)
                {
                    int side = j % sides;
                    float angle = Mathf.PI * 2f * side / sides;
                    float jag = i == 3 ? 0.022f * Mathf.Abs(Mathf.Sin(side * 2.3f + 0.6f)) - (side % 3 == 0 ? 0.012f : 0f) : 0f;
                    int index = i * columns + j;
                    vertices[index] = new Vector3(Mathf.Cos(angle) * radii[i], rings[i] + jag, Mathf.Sin(angle) * radii[i]);
                    uv[index] = new Vector2((float)j / sides, i / 4f);
                }
            }
            return Build(vertices, uv, White(vertices.Length), Grid(rings.Length - 1, sides));
        }

        private static Mesh Blob(int rows, int cols, Func<Vector3, Vector3> bend)
        {
            Vector3[] vertices = new Vector3[(rows + 1) * (cols + 1)];
            Vector2[] uv = new Vector2[vertices.Length];
            for (int i = 0; i <= rows; i++)
            {
                for (int j = 0; j <= cols; j++)
                {
                    float phi = Mathf.PI * i / rows;
                    float theta = Mathf.PI * 2f * j / cols;
                    Vector3 direction = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), -Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    int index = i * (cols + 1) + j;
                    vertices[index] = bend(direction);
                    uv[index] = new Vector2((float)j / cols, (float)i / rows);
                }
            }
            return Build(vertices, uv, White(vertices.Length), Grid(rows, cols));
        }

        private static int[] Grid(int rows, int cols)
        {
            int[] triangles = new int[rows * cols * 6];
            int t = 0;
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    int a = i * (cols + 1) + j;
                    int b = a + cols + 1;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                }
            }
            return triangles;
        }

        private static Color[] White(int count)
        {
            Color[] colors = new Color[count];
            for (int i = 0; i < count; i++)
                colors[i] = Color.white;
            return colors;
        }

        public static Mesh Build(Vector3[] vertices, Vector2[] uv, Color[] colors, int[] triangles)
        {
            Mesh mesh = new Mesh
            {
                vertices = vertices,
                uv = uv,
                colors = colors,
                triangles = triangles
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
