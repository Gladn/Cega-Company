using System;
using UnityEngine;

namespace Cega.Shlyopok
{
    // Retains the prefab's animator, audio, colliders and network identity.
    public sealed class ShlyopokVisual : MonoBehaviour
    {
        private MeshFilter filter;
        private MeshRenderer renderer;
        private Mesh originalMesh;
        private Material[] originalMaterials;

        internal bool Apply(MeshFilter target, ShlyopokAssets assets)
        {
            if (filter != null) return true;
            MeshRenderer targetRenderer = target.GetComponent<MeshRenderer>();
            if (targetRenderer == null || target.sharedMesh == null || targetRenderer.sharedMaterial == null)
                throw new InvalidOperationException("Maxwell renderer is unavailable");

            // Resolve all resources before modifying the instance.
            Mesh mesh = assets.GetMesh();
            Material coat = assets.GetMaterial(targetRenderer.sharedMaterial);
            originalMesh = target.sharedMesh;
            originalMaterials = targetRenderer.sharedMaterials;
            filter = target;
            renderer = targetRenderer;
            try
            {
                renderer.sharedMaterials = new Material[] { coat };
                filter.sharedMesh = mesh;
                return true;
            }
            catch
            {
                Restore();
                throw;
            }
        }

        private void Restore()
        {
            if (filter != null) filter.sharedMesh = originalMesh;
            if (renderer != null && originalMaterials != null) renderer.sharedMaterials = originalMaterials;
            filter = null;
            renderer = null;
            originalMesh = null;
            originalMaterials = null;
        }

        private void OnDestroy() { Restore(); }
    }
}
