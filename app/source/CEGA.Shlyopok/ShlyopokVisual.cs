using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cega.Shlyopok
{
    // A renderer only. NeedyCats keeps its own animator, physics, audio and network object.
    public sealed class ShlyopokVisual : MonoBehaviour
    {
        private GameObject visual;
        private Mesh mesh;
        private SkinnedMeshRenderer original;
        private SkinnedMeshRenderer replacement;
        private bool originalEnabled;

        internal void Show(SkinnedMeshRenderer source, ShlyopokAssets assets)
        {
            if (visual != null) return;
            original = source;
            originalEnabled = source.enabled;
            Transform[] bones = source.bones;
            if (bones == null || bones.Length == 0) throw new InvalidOperationException("NeedyCats skeleton is missing");
            Dictionary<string, int> names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Matrix4x4[] bindposes = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) throw new InvalidOperationException("NeedyCats skeleton contains a missing bone");
                if (!names.ContainsKey(bones[i].name)) names.Add(bones[i].name, i);
                bindposes[i] = bones[i].worldToLocalMatrix * source.transform.localToWorldMatrix;
            }
            string[] spineNames = { "spine_01", "spine_03", "spine_04", "spine_05", "neck", "head" };
            float[] spineZ = { -.1472f, -.0734f, .0025f, .0808f, .1549f, .2032f };
            int[] spine = Array.ConvertAll(spineNames, delegate(string name) { return RequireBone(names, name); });
            int[] tail = { spine[0], RequireBone(names, "tail_01"), RequireBone(names, "tail_02"), RequireBone(names, "tail_03") };
            float[] tailT = { 0f, .22f, .60f, 1f };
            int[] feet = { RequireBone(names, "foot_b.L"), RequireBone(names, "foot_b.R"),
                           RequireBone(names, "foot_f.L"), RequireBone(names, "foot_f.R") };
            BoneWeight[] weights = new BoneWeight[assets.Vertices.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                if (i >= assets.BodyVertexCount)
                {
                    float t = ((i - assets.BodyVertexCount) / 21) / 64f;
                    weights[i] = SortWeights(BlendChain(tail, tailT, t));
                    continue;
                }
                Vector3 p = assets.Vertices[i];
                BoneWeight w = BlendChain(spine, spineZ, p.z);
                float foot = .45f * Mathf.Clamp01((.085f - p.y) / .055f) * Mathf.Clamp01(Mathf.Abs(p.x) / .025f);
                if (foot > 0f)
                {
                    w.weight0 *= 1f - foot;
                    w.weight1 *= 1f - foot;
                    w.boneIndex2 = feet[(p.z > .015f ? 2 : 0) + (p.x < 0f ? 0 : 1)];
                    w.weight2 = foot;
                }
                weights[i] = SortWeights(w);
            }
            try
            {
                Material coat = assets.GetMaterial(source.sharedMaterial);
                mesh = new Mesh();
                mesh.name = "CEGA Shlyopok V6";
                mesh.vertices = assets.Vertices;
                mesh.normals = assets.Normals;
                mesh.uv = assets.UV;
                mesh.triangles = assets.Triangles;
                mesh.bindposes = bindposes;
                mesh.boneWeights = weights;
                mesh.RecalculateBounds();
                visual = new GameObject("CEGA Shlyopok visual");
                visual.transform.SetParent(source.transform, false);
                SkinnedMeshRenderer skin = visual.AddComponent<SkinnedMeshRenderer>();
                replacement = skin;
                skin.sharedMesh = mesh;
                skin.bones = bones;
                skin.rootBone = source.rootBone;
                skin.sharedMaterial = coat;
                Bounds bounds = mesh.bounds;
                bounds.Expand(.4f);
                skin.localBounds = bounds;
                skin.enabled = originalEnabled;
                source.enabled = false;
            }
            catch
            {
                Clear();
                throw;
            }
        }

        // GrabbableObject.EnableItemMeshes also enables the original skinned renderer.
        internal void SetItemMeshesEnabled(bool enabled)
        {
            if (visual == null || original == null || replacement == null) return;
            originalEnabled = enabled;
            original.enabled = false;
            replacement.enabled = enabled;
        }

        private static int RequireBone(Dictionary<string, int> bones, string name)
        {
            int index;
            if (!bones.TryGetValue(name, out index)) throw new InvalidOperationException("Missing NeedyCats bone " + name);
            return index;
        }

        private static BoneWeight BlendChain(int[] bones, float[] points, float value)
        {
            int upper = 1;
            while (upper < points.Length - 1 && value > points[upper]) upper++;
            float t = Mathf.InverseLerp(points[upper - 1], points[upper], value);
            BoneWeight w = new BoneWeight();
            w.boneIndex0 = bones[upper - 1]; w.weight0 = 1f - t;
            w.boneIndex1 = bones[upper]; w.weight1 = t;
            return w;
        }

        private static BoneWeight SortWeights(BoneWeight w)
        {
            if (w.weight1 > w.weight0) w = Swap01(w);
            if (w.weight2 > w.weight1)
            {
                int index = w.boneIndex1; float weight = w.weight1;
                w.boneIndex1 = w.boneIndex2; w.weight1 = w.weight2;
                w.boneIndex2 = index; w.weight2 = weight;
            }
            if (w.weight1 > w.weight0) w = Swap01(w);
            return w;
        }

        private static BoneWeight Swap01(BoneWeight w)
        {
            int index = w.boneIndex0; float weight = w.weight0;
            w.boneIndex0 = w.boneIndex1; w.weight0 = w.weight1;
            w.boneIndex1 = index; w.weight1 = weight;
            return w;
        }

        internal void Clear()
        {
            if (original != null) original.enabled = originalEnabled;
            if (visual != null)
            {
                visual.SetActive(false);
                UnityEngine.Object.Destroy(visual);
                visual = null;
                replacement = null;
            }
            if (mesh != null) { UnityEngine.Object.Destroy(mesh); mesh = null; }
        }

        private void OnDestroy() { Clear(); }
    }
}
