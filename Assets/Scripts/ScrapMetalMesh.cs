using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[ExecuteAlways]
public sealed class ScrapMetalMesh : MonoBehaviour
{
    [SerializeField, HideInInspector] private Mesh mesh;
    [SerializeField, HideInInspector] private Vector3 meshDimensions;
    [SerializeField, HideInInspector] private bool uniqueMesh;
    private sealed class SharedMesh
    {
        public Mesh Mesh;
        public int References;
    }
    private static readonly Dictionary<Vector3, SharedMesh> SharedMeshes = new Dictionary<Vector3, SharedMesh>();
    private static readonly Dictionary<Mesh, SharedMesh> MeshLeases = new Dictionary<Mesh, SharedMesh>();
    private static bool cacheInitialized;
    private const float TilesPerUnit = 0.25f;

    public static void Clip(Transform target, List<Plane> planes)
    {
        Vector3 dimensions = target.lossyScale;
        var faces = new List<List<Vector3>>();
        for (int axis = 0; axis < 3; axis++)
        for (int sign = -1; sign <= 1; sign += 2)
        {
            int a = (axis + 1) % 3, b = (axis + 2) % 3;
            Vector3 normal = Vector3.zero;
            normal[axis] = sign;
            var face = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 point = Vector3.zero;
                point[axis] = dimensions[axis] * sign * 0.5f;
                point[a] = dimensions[a] * (i < 2 ? -0.5f : 0.5f);
                point[b] = dimensions[b] * (i == 0 || i == 3 ? -0.5f : 0.5f);
                face.Add(point);
            }
            if (Vector3.Dot(Vector3.Cross(face[1] - face[0], face[2] - face[0]), normal) < 0f)
                face.Reverse();
            faces.Add(face);
        }
        bool changed = false;
        foreach (Plane plane in planes)
        {
            var clipped = new List<List<Vector3>>();
            var rim = new List<Vector3>();
            foreach (List<Vector3> face in faces)
            {
                var polygon = new List<Vector3>();
                for (int i = 0; i < face.Count; i++)
                {
                    Vector3 from = face[i], to = face[(i + 1) % face.Count];
                    float start = plane.GetDistanceToPoint(from), end = plane.GetDistanceToPoint(to);
                    bool inside = start <= 0.00001f, nextInside = end <= 0.00001f;
                    if (inside) polygon.Add(from);
                    else changed = true;
                    if (inside == nextInside) continue;
                    Vector3 intersection = Vector3.LerpUnclamped(from, to, start / (start - end));
                    polygon.Add(intersection);
                    if (!rim.Exists(point => (point - intersection).sqrMagnitude < 0.00000001f))
                        rim.Add(intersection);
                }
                if (polygon.Count >= 3) clipped.Add(polygon);
            }
            if (rim.Count >= 3)
            {
                Vector3 center = Vector3.zero;
                foreach (Vector3 point in rim) center += point;
                center /= rim.Count;
                Vector3 u = (rim[0] - center).normalized;
                Vector3 v = Vector3.Cross(plane.normal, u);
                rim.Sort((a, b) => Mathf.Atan2(Vector3.Dot(a - center, v), Vector3.Dot(a - center, u))
                    .CompareTo(Mathf.Atan2(Vector3.Dot(b - center, v), Vector3.Dot(b - center, u))));
                clipped.Add(rim);
            }
            faces = clipped;
        }
        if (!changed) return;
        if (faces.Count > 0)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach (List<Vector3> face in faces)
            {
                for (int i = face.Count - 1; i >= 0 && face.Count >= 3; i--)
                {
                    Vector3 before = face[(i + face.Count - 1) % face.Count];
                    Vector3 after = face[(i + 1) % face.Count];
                    Vector3 first = face[i] - before, second = after - face[i];
                    if (first.sqrMagnitude < 0.00000001f || second.sqrMagnitude < 0.00000001f ||
                        Vector3.Cross(first.normalized, second.normalized).sqrMagnitude < 0.00000001f)
                        face.RemoveAt(i);
                }
                if (face.Count < 3) continue;
                Vector3 normal = Vector3.Cross(face[1] - face[0], face[2] - face[0]).normalized;
                if (normal.sqrMagnitude < 0.5f) continue;
                Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 v = Vector3.Cross(normal, u);
                int start = vertices.Count;
                foreach (Vector3 point in face)
                {
                    vertices.Add(new Vector3(point.x / dimensions.x, point.y / dimensions.y, point.z / dimensions.z));
                    normals.Add(Vector3.Scale(normal, dimensions).normalized);
                    uvs.Add(new Vector2(Vector3.Dot(point, u), Vector3.Dot(point, v)) * TilesPerUnit);
                }
                for (int i = 1; i < face.Count - 1; i++)
                {
                    triangles.Add(start);
                    triangles.Add(start + i);
                    triangles.Add(start + i + 1);
                }
            }
            Mesh mesh = new Mesh { name = "Bevel-clipped scrap metal", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            GameObject replacement = new GameObject(target.name, typeof(MeshFilter), typeof(MeshRenderer));
            replacement.layer = target.gameObject.layer;
            replacement.transform.SetParent(target.parent, false);
            replacement.transform.SetLocalPositionAndRotation(target.localPosition, target.localRotation);
            replacement.transform.localScale = target.localScale;
            replacement.GetComponent<MeshFilter>().sharedMesh = mesh;
            replacement.GetComponent<MeshRenderer>().sharedMaterial = target.GetComponent<Renderer>().sharedMaterial;
            MeshCollider collider = replacement.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            collider.enabled = false;
            ScrapMetalMesh owner = replacement.AddComponent<ScrapMetalMesh>();
            owner.mesh = mesh;
            owner.uniqueMesh = true;
        }
        target.gameObject.SetActive(false);
        target.SetParent(null, true);
        UnityEngine.Rendering.CoreUtils.Destroy(target.gameObject);
    }

    public static void Apply(Transform target)
    {
        MeshFilter filter = target.GetComponent<MeshFilter>();
        if (filter == null) return;
        Vector3 dimensions = target.lossyScale;
        dimensions = new Vector3(Mathf.Abs(dimensions.x), Mathf.Abs(dimensions.y), Mathf.Abs(dimensions.z));
        if (Mathf.Min(dimensions.x, dimensions.y, dimensions.z) < 0.0001f)
        {
            Debug.LogError("Scrap metal requires non-zero dimensions.", target);
            return;
        }
        ScrapMetalMesh owner = target.GetComponent<ScrapMetalMesh>();
        if (owner == null) owner = target.gameObject.AddComponent<ScrapMetalMesh>();
        if (owner.mesh != null && owner.meshDimensions.Equals(dimensions))
        {
            filter.sharedMesh = owner.mesh;
            return;
        }
        EnsureCacheInitialized();
        owner.ReleaseMesh();
        if (!SharedMeshes.TryGetValue(dimensions, out SharedMesh shared))
        {
            shared = new SharedMesh { Mesh = CreateMesh(dimensions) };
            SharedMeshes.Add(dimensions, shared);
            MeshLeases.Add(shared.Mesh, shared);
        }
        shared.References++;
        owner.mesh = shared.Mesh;
        owner.meshDimensions = dimensions;
        filter.sharedMesh = shared.Mesh;
    }

    private static Mesh CreateMesh(Vector3 dimensions)
    {
        var vertices = new List<Vector3>(24);
        var normals = new List<Vector3>(24);
        var uvs = new List<Vector2>(24);
        var triangles = new List<int>(36);
        AddBox(dimensions);
        Mesh result = new Mesh { name = "Rectangular scrap metal", hideFlags = HideFlags.DontSave };
        result.SetVertices(vertices);
        result.SetNormals(normals);
        result.SetUVs(0, uvs);
        result.SetTriangles(triangles, 0);
        result.RecalculateBounds();
        result.RecalculateTangents();
        return result;

        void AddBox(Vector3 size)
        {
            Vector3 half = size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int a = (axis + 1) % 3;
                int b = (axis + 2) % 3;
                Vector3 normal = Vector3.zero;
                normal[axis] = sign;
                var face = new Vector3[4];
                for (int i = 0; i < 4; i++)
                {
                    face[i][axis] = half[axis] * sign;
                    face[i][a] = half[a] * (i < 2 ? -1 : 1);
                    face[i][b] = half[b] * (i == 0 || i == 3 ? -1 : 1);
                }
                AddFace(face, normal);
            }
        }

        void AddFace(Vector3[] face, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(face[1] - face[0], face[2] - face[0]), normal) < 0f)
                System.Array.Reverse(face);
            Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(normal, u);
            int start = vertices.Count;
            foreach (Vector3 point in face)
            {
                Vector3 position = point;
                vertices.Add(new Vector3(position.x / dimensions.x, position.y / dimensions.y, position.z / dimensions.z));
                normals.Add(Vector3.Scale(normal, dimensions).normalized);
                uvs.Add(new Vector2(Vector3.Dot(position, u), Vector3.Dot(position, v)) * TilesPerUnit);
            }
            for (int i = 1; i < face.Length - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + i);
                triangles.Add(start + i + 1);
            }
        }
    }

    private static void EnsureCacheInitialized()
    {
        if (cacheInitialized) return;
        cacheInitialized = true;
        // Rehydrate leases after an Editor domain reload, including disabled owners.
        foreach (ScrapMetalMesh owner in Resources.FindObjectsOfTypeAll<ScrapMetalMesh>())
        {
            if (owner.mesh == null || owner.uniqueMesh || !owner.gameObject.scene.IsValid()) continue;
            if (!MeshLeases.TryGetValue(owner.mesh, out SharedMesh lease))
            {
                lease = new SharedMesh { Mesh = owner.mesh };
                MeshLeases.Add(owner.mesh, lease);
                if (!SharedMeshes.ContainsKey(owner.meshDimensions)) SharedMeshes.Add(owner.meshDimensions, lease);
            }
            lease.References++;
        }
    }

    private void ReleaseMesh()
    {
        if (mesh == null) return;
        if (uniqueMesh)
        {
            UnityEngine.Rendering.CoreUtils.Destroy(mesh);
            mesh = null;
            uniqueMesh = false;
            return;
        }
        EnsureCacheInitialized();
        if (MeshLeases.TryGetValue(mesh, out SharedMesh shared))
        {
            shared.References--;
            if (shared.References == 0)
            {
                MeshLeases.Remove(mesh);
                if (SharedMeshes.TryGetValue(meshDimensions, out SharedMesh primary) && primary == shared)
                    SharedMeshes.Remove(meshDimensions);
                UnityEngine.Rendering.CoreUtils.Destroy(shared.Mesh);
            }
        }
        mesh = null;
    }

    private void OnDestroy() { ReleaseMesh(); }
}
