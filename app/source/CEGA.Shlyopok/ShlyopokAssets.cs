using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Cega.Shlyopok
{
    // The V6 mesh and photo atlas are embedded in the plugin. No runtime downloads.
    internal sealed class ShlyopokAssets
    {
        internal Vector3[] Vertices, Normals;
        internal Vector2[] UV;
        internal int[] Triangles;
        internal int BodyVertexCount;
        private Texture2D texture;
        private Material material;
        private Mesh mesh;

        internal static Stream Resource(string name)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null) throw new InvalidDataException("Missing resource " + name);
            return stream;
        }

        internal ShlyopokAssets()
        {
            using (BinaryReader reader = new BinaryReader(Resource("CEGA.Shlyopok.mesh")))
            {
                if (new string(reader.ReadChars(4)) != "SHLP" || reader.ReadInt32() != 1)
                    throw new InvalidDataException("Invalid Shlyopok mesh header");
                int count = reader.ReadInt32(), indices = reader.ReadInt32();
                BodyVertexCount = reader.ReadInt32();
                if (count != 9230 || indices != 53760 || BodyVertexCount != 7865)
                    throw new InvalidDataException("Invalid Shlyopok mesh dimensions");
                Vertices = new Vector3[count]; Normals = new Vector3[count]; UV = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    float x = reader.ReadSingle(), y = reader.ReadSingle(), z = reader.ReadSingle();
                    float nx = reader.ReadSingle(), ny = reader.ReadSingle(), nz = reader.ReadSingle();
                    // Convert V6 into its front/up coordinates, then Maxwell's animated mesh space.
                    Vertices[i] = ShlyopokSpace.Point((z + .001137f) * 1.85f, (y + .003938f) * 2.55f - .0008f, -x * 2.65f + .29525f);
                    Vector3 normal = new Vector3(nz / 1.85f, ny / 2.55f, -nx / 2.65f).normalized;
                    Normals[i] = ShlyopokSpace.Normal(normal.x, normal.y, normal.z);
                    UV[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                }
                Triangles = new int[indices];
                for (int i = 0; i < indices; i++)
                {
                    int index = reader.ReadInt32();
                    if (index < 0 || index >= count) throw new InvalidDataException("Invalid Shlyopok triangle");
                    Triangles[i] = index;
                }
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new InvalidDataException("Unexpected Shlyopok mesh data");
            }
            byte[] image;
            using (Stream input = Resource("CEGA.Shlyopok.atlas"))
            using (MemoryStream copy = new MemoryStream())
            {
                input.CopyTo(copy);
                image = copy.ToArray();
            }
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
            texture.name = "CEGA Shlyopok V6 coat";
            if (!ImageConversion.LoadImage(texture, image, true))
            {
                UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException("Could not decode Shlyopok coat");
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
        }

        internal Mesh GetMesh()
        {
            if (mesh != null) return mesh;
            Mesh created = new Mesh();
            try
            {
                created.name = "CEGA Shlyopok V6";
                created.vertices = Vertices;
                created.normals = Normals;
                created.uv = UV;
                created.triangles = Triangles;
                created.RecalculateBounds();
                mesh = created;
                return mesh;
            }
            catch { UnityEngine.Object.Destroy(created); throw; }
        }

        internal Material GetMaterial(Material original)
        {
            if (material != null) return material;
            if (original == null) throw new InvalidOperationException("Maxwell material is unavailable");
            if (!original.HasProperty("_BaseColorMap") && !original.HasProperty("_MainTex") && !original.HasProperty("_BaseMap"))
                throw new InvalidOperationException("Maxwell material has no supported color texture");
            material = new Material(original);
            material.name = "CEGA Shlyopok coat";
            foreach (string key in new string[] { "_BaseColorMap", "_MainTex", "_BaseMap" })
                if (material.HasProperty(key))
                {
                    material.SetTexture(key, texture);
                    material.SetTextureScale(key, Vector2.one);
                    material.SetTextureOffset(key, Vector2.zero);
                }
            foreach (string key in new string[] { "_BaseColor", "_Color" })
                if (material.HasProperty(key)) material.SetColor(key, Color.white);
            foreach (string key in new string[] { "_NormalMap", "_MaskMap", "_DetailMap", "_BumpMap", "_MetallicGlossMap",
                "_OcclusionMap", "_DetailNormalMap", "_DetailAlbedoMap", "_EmissiveColorMap" })
                if (material.HasProperty(key)) material.SetTexture(key, null);
            foreach (string keyword in new string[] { "_NORMALMAP", "_MASKMAP", "_DETAIL_MAP", "_NORMALMAP_TANGENT_SPACE",
                "_BENTNORMALMAP", "_EMISSION", "_EMISSIVE_COLOR_MAP", "_METALLICGLOSSMAP", "_OCCLUSIONMAP" })
                material.DisableKeyword(keyword);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            foreach (string key in new string[] { "_Smoothness", "_SmoothnessRemapMax" })
                if (material.HasProperty(key)) material.SetFloat(key, .12f);
            if (material.HasProperty("_SmoothnessRemapMin")) material.SetFloat("_SmoothnessRemapMin", 0f);
            if (material.HasProperty("_EmissiveColor")) material.SetColor("_EmissiveColor", Color.black);
            return material;
        }

        internal void Dispose()
        {
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (material != null) UnityEngine.Object.Destroy(material);
            if (texture != null) UnityEngine.Object.Destroy(texture);
        }
    }
}
