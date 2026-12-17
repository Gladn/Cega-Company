using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CEGACompany
{
    internal sealed class PhantomVisual : IDisposable
    {
        internal readonly GameObject Root;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Camera viewer;

        PhantomVisual(Camera viewer, int layer)
        {
            this.viewer = viewer;
            Root = Node("CEGA Horror Visual", layer);
            Root.SetActive(false);
        }

        static GameObject Node(string name, int layer)
        {
            var node = new GameObject(name);
            node.hideFlags = HideFlags.DontSave;
            node.layer = layer;
            return node;
        }

        static Mesh SourceMesh(Renderer renderer)
        {
            var skin = renderer as SkinnedMeshRenderer;
            if (skin != null) return skin.sharedMesh;
            if (!(renderer is MeshRenderer)) return null;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            return filter == null ? null : filter.sharedMesh;
        }

        static bool Usable(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled || SourceMesh(renderer) == null) return false;
            foreach (Material material in renderer.sharedMaterials)
                if (material != null && material.shader != null && material.shader.isSupported) return true;
            return false;
        }

        internal static Renderer[] FindMeshes(GameObject template)
        {
            if (template == null) return null;
            Renderer[] renderers = template.GetComponentsInChildren<Renderer>(true);
            var found = new List<Renderer>();
            foreach (Renderer renderer in renderers)
            {
                if (!Usable(renderer)) continue;
                found.Add(renderer);
                if (found.Count == 16) break;
            }
            return found.Count == 0 ? null : found.ToArray();
        }

        internal static PhantomVisual Create(Renderer[] sources, Camera viewer, int layer, int effect, Vector3 spot)
        {
            if (sources == null || viewer == null) return null;
            var visual = new PhantomVisual(viewer, layer);
            try
            {
                if (!visual.Build(sources, effect, spot)) { visual.Dispose(); return null; }
                Camera.onPreCull += visual.BeforeCull;
                RenderPipelineManager.beginCameraRendering += visual.BeforeSrpCamera;
                visual.Root.SetActive(true);
                return visual;
            }
            catch { visual.Dispose(); throw; }
        }

        bool Build(Renderer[] sources, int effect, Vector3 spot)
        {
            var model = Node("Snapshot", Root.layer).transform;
            model.SetParent(Root.transform, false);
            if (effect == HorrorEvents.Shadow) model.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Renderer reference = Array.Find(sources, Usable);
            if (reference == null) return false;
            Matrix4x4 origin = Matrix4x4.TRS(reference.transform.position,
                Quaternion.Euler(0f, reference.transform.rotation.eulerAngles.y, 0f), Vector3.one).inverse;
            bool hasBounds = false;
            Bounds bounds = new Bounds();
            var dark = new Dictionary<Material, Material>();
            foreach (Renderer source in sources)
            {
                if (!Usable(source)) continue;
                Mesh mesh = SourceMesh(source);
                var skin = source as SkinnedMeshRenderer;
                if (skin != null && source.gameObject.activeInHierarchy)
                {
                    var baked = new Mesh();
                    owned.Add(baked);
                    skin.BakeMesh(baked);
                    if (baked.vertexCount != 0) mesh = baked;
                }
                Matrix4x4 matrix = origin * source.transform.localToWorldMatrix;
                var part = Node("Mesh", Root.layer).transform;
                part.SetParent(model, false);
                part.localPosition = matrix.GetColumn(3);
                part.localRotation = matrix.rotation;
                part.localScale = matrix.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var copy = part.gameObject.AddComponent<MeshRenderer>();
                Material[] materials = source.sharedMaterials;
                if (effect == HorrorEvents.Shadow || effect == HorrorEvents.Silhouette)
                {
                    for (int i = 0; i < materials.Length; i++)
                    {
                        Material sourceMaterial = materials[i];
                        if (sourceMaterial == null) continue;
                        Material tint;
                        if (!dark.TryGetValue(sourceMaterial, out tint))
                        {
                            tint = new Material(sourceMaterial);
                            owned.Add(tint);
                            dark.Add(sourceMaterial, tint);
                            Color color = new Color(0.025f, 0.025f, 0.03f, 1f);
                            if (tint.HasProperty("_BaseColor")) tint.SetColor("_BaseColor", color);
                            if (tint.HasProperty("_Color")) tint.SetColor("_Color", color);
                        }
                        materials[i] = tint;
                    }
                }
                copy.sharedMaterials = materials;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.receiveShadows = false;
                Bounds local = mesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 size = local.extents;
                    Vector3 point = part.TransformPoint(local.center + new Vector3(
                        (corner & 1) == 0 ? -size.x : size.x,
                        (corner & 2) == 0 ? -size.y : size.y,
                        (corner & 4) == 0 ? -size.z : size.z));
                    if (hasBounds) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                }
            }
            if (!hasBounds || bounds.size.sqrMagnitude < 0.0001f) return false;
            float height = effect == HorrorEvents.Item ? 0.45f : effect == HorrorEvents.Monster ? 2f : 1.65f;
            float scale = height / Mathf.Max(0.1f, effect == HorrorEvents.Item ? bounds.size.magnitude :
                effect == HorrorEvents.Shadow ? bounds.size.z : bounds.size.y);
            model.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Root.transform.localScale = new Vector3(scale, effect == HorrorEvents.Shadow ? scale * 0.06f : scale, scale);
            Root.transform.position = spot + Vector3.up * 0.025f;
            Vector3 direction = viewer.transform.position - spot;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f) Root.transform.rotation = Quaternion.LookRotation(direction);
            return true;
        }

        void BeforeCull(Camera camera)
        {
            if (Root != null && Root.activeSelf != (camera == viewer)) Root.SetActive(camera == viewer);
        }

        void BeforeSrpCamera(ScriptableRenderContext context, Camera camera) { BeforeCull(camera); }

        internal bool IsVisibleToPlayer()
        {
            return viewer != null && viewer.isActiveAndEnabled;
        }

        internal bool LookedAt()
        {
            if (viewer == null || Root == null) return false;
            Vector3 point = viewer.WorldToViewportPoint(Root.transform.position + Vector3.up * 0.8f);
            return point.z > 0f && Mathf.Abs(point.x - 0.5f) < 0.12f && Mathf.Abs(point.y - 0.5f) < 0.2f;
        }

        public void Dispose()
        {
            Camera.onPreCull -= BeforeCull;
            RenderPipelineManager.beginCameraRendering -= BeforeSrpCamera;
            if (Root != null) { Root.SetActive(false); UnityEngine.Object.Destroy(Root); }
            foreach (UnityEngine.Object asset in owned) UnityEngine.Object.Destroy(asset);
            owned.Clear();
        }
    }
}
