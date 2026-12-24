using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class ScrapRenderBatch : MonoBehaviour
{
    private Transform structure;
    private GameObject batches;
    private readonly List<Mesh> meshes = new List<Mesh>();

    public void Initialize(Transform source)
    {
        if (source == null) throw new System.ArgumentNullException(nameof(source));
        if (!source.IsChildOf(transform)) throw new System.ArgumentException("Render sources must belong to this scrap.", nameof(source));
        structure = source;
        Rebuild();
    }

    public void Rebuild()
    {
        Clear();
        if (structure == null) return;
        var groups = new Dictionary<(Vector3Int, Material), List<CombineInstance>>();
        foreach (MeshFilter source in structure.GetComponentsInChildren<MeshFilter>())
        {
            MeshRenderer renderer = source.GetComponent<MeshRenderer>();
            if (renderer == null || source.sharedMesh == null) continue;
            Matrix4x4 matrix = FallingScrapSpawner.AssemblyLocalMatrix(source.transform, transform);
            Vector3 position = Vector3.Scale(matrix.MultiplyPoint3x4(source.sharedMesh.bounds.center), transform.lossyScale);
            var cell = new Vector3Int(Mathf.FloorToInt(position.x / 24f),
                Mathf.FloorToInt(position.y / 24f), Mathf.FloorToInt(position.z / 24f));
            var key = (cell, renderer.sharedMaterial);
            if (!groups.TryGetValue(key, out List<CombineInstance> group))
                groups.Add(key, group = new List<CombineInstance>());
            group.Add(new CombineInstance { mesh = source.sharedMesh, transform = matrix });
            renderer.enabled = false;
        }
        batches = new GameObject("Scrap render batches");
        batches.transform.SetParent(transform, false);
        foreach (var group in groups)
        {
            Mesh mesh = new Mesh { name = "Scrap spatial render batch", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(group.Value.ToArray(), true, true);
            meshes.Add(mesh);
            GameObject batch = new GameObject("Metal batch", typeof(MeshFilter), typeof(MeshRenderer));
            batch.transform.SetParent(batches.transform, false);
            batch.GetComponent<MeshFilter>().sharedMesh = mesh;
            batch.GetComponent<MeshRenderer>().sharedMaterial = group.Key.Item2;
        }
    }

    private void Clear()
    {
        if (batches != null)
        {
            batches.SetActive(false);
            CoreUtils.Destroy(batches);
        }
        foreach (Mesh mesh in meshes) CoreUtils.Destroy(mesh);
        meshes.Clear();
    }

    private void OnDestroy() => Clear();
}
