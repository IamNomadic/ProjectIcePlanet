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
    private static readonly Stack<List<Vector3>> ClipPolygons = new Stack<List<Vector3>>();

    private static List<Vector3> RentPolygon() => ClipPolygons.Count > 0 ? ClipPolygons.Pop() : new List<Vector3>(8);

    private static void ReturnPolygon(List<Vector3> polygon)
    {
        polygon.Clear();
        ClipPolygons.Push(polygon);
    }

    public static void Clip(Transform target, List<Plane> planes)
    {
        Vector3 dimensions = target.lossyScale;
        Vector3 half = dimensions * 0.5f;
        bool needsCut = false;
        foreach (Plane plane in planes)
        {
            float radius = Mathf.Abs(plane.normal.x * half.x) + Mathf.Abs(plane.normal.y * half.y) +
                Mathf.Abs(plane.normal.z * half.z);
            if (plane.distance > radius + 0.00001f)
            {
                RemoveTarget();
                return;
            }
            if (plane.distance + radius > 0.00001f) needsCut = true;
        }
        if (!needsCut) return;
        var faces = new List<List<Vector3>>(32);
        var clipped = new List<List<Vector3>>(32);
        ScrapMetalMesh existing = target.GetComponent<ScrapMetalMesh>();
        if (existing != null && existing.uniqueMesh && existing.mesh != null)
            ReadClippedFaces(existing.mesh, dimensions, faces);
        else
        {
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int a = (axis + 1) % 3, b = (axis + 2) % 3;
                Vector3 normal = Vector3.zero;
                normal[axis] = sign;
                var face = RentPolygon();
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
        }
        bool changed = false;
        foreach (Plane plane in planes)
        {
            float radius = Mathf.Abs(plane.normal.x * half.x) + Mathf.Abs(plane.normal.y * half.y) +
                Mathf.Abs(plane.normal.z * half.z);
            if (plane.distance + radius <= 0.00001f) continue;
            clipped.Clear();
            var rim = RentPolygon();
            foreach (List<Vector3> face in faces)
            {
                bool insideFace = true, outsideFace = true;
                foreach (Vector3 point in face)
                {
                    bool inside = plane.GetDistanceToPoint(point) <= 0.00001f;
                    insideFace &= inside;
                    outsideFace &= !inside;
                }
                if (insideFace) { clipped.Add(face); continue; }
                if (outsideFace) { changed = true; ReturnPolygon(face); continue; }
                var polygon = RentPolygon();
                for (int i = 0; i < face.Count; i++)
                {
                    Vector3 from = face[i], to = face[(i + 1) % face.Count];
                    float start = plane.GetDistanceToPoint(from), end = plane.GetDistanceToPoint(to);
                    bool inside = start <= 0.00001f, nextInside = end <= 0.00001f;
                    if (inside) polygon.Add(from);
                    else changed = true;
                    if (inside == nextInside) continue;
                    // The tolerance can classify two positive distances differently; never extrapolate the edge.
                    Vector3 intersection = Vector3.Lerp(from, to, start / (start - end));
                    polygon.Add(intersection);
                    bool duplicate = false;
                    foreach (Vector3 point in rim)
                        if ((point - intersection).sqrMagnitude < 0.00000001f) { duplicate = true; break; }
                    if (!duplicate) rim.Add(intersection);
                }
                if (polygon.Count >= 3) clipped.Add(polygon);
                else ReturnPolygon(polygon);
                ReturnPolygon(face);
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
            else ReturnPolygon(rim);
            var previous = faces;
            faces = clipped;
            clipped = previous;
        }
        if (!changed)
        {
            foreach (var face in faces) ReturnPolygon(face);
            return;
        }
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
            double volume = 0d;
            for (int triangle = 0; triangle < triangles.Count; triangle += 3)
            {
                Vector3 a = Vector3.Scale(vertices[triangles[triangle]], dimensions);
                Vector3 b = Vector3.Scale(vertices[triangles[triangle + 1]], dimensions);
                Vector3 c = Vector3.Scale(vertices[triangles[triangle + 2]], dimensions);
                volume += (double)a.x * ((double)b.y * c.z - (double)b.z * c.y) +
                    (double)a.y * ((double)b.z * c.x - (double)b.x * c.z) +
                    (double)a.z * ((double)b.x * c.y - (double)b.y * c.x);
            }
            // Coplanar seam remnants are not solid panels or valid convex collider volumes.
            if (System.Math.Abs(volume) > 0.000006d)
            {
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
                owner.meshDimensions = dimensions;
                owner.uniqueMesh = true;
            }
        }
        foreach (var face in faces) ReturnPolygon(face);
        RemoveTarget();

        void RemoveTarget()
        {
            target.gameObject.SetActive(false);
            target.SetParent(null, true);
            UnityEngine.Rendering.CoreUtils.Destroy(target.gameObject);
        }
    }

    private static void ReadClippedFaces(Mesh source, Vector3 dimensions, List<List<Vector3>> faces)
    {
        Vector3[] vertices = source.vertices;
        int[] triangles = source.triangles;
        var planes = new List<Plane>();
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = Vector3.Scale(vertices[triangles[i]], dimensions);
            Vector3 b = Vector3.Scale(vertices[triangles[i + 1]], dimensions);
            Vector3 c = Vector3.Scale(vertices[triangles[i + 2]], dimensions);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (normal.sqrMagnitude < 0.5f) continue;
            Plane plane = new Plane(normal, a);
            int face = planes.FindIndex(candidate =>
                Vector3.Dot(candidate.normal, normal) > 0.999999f &&
                Mathf.Abs(candidate.distance - plane.distance) < 0.00001f);
            if (face < 0)
            {
                face = faces.Count;
                planes.Add(plane);
                faces.Add(RentPolygon());
            }
            Add(a);
            Add(b);
            Add(c);

            void Add(Vector3 point)
            {
                foreach (Vector3 vertex in faces[face])
                    if ((vertex - point).sqrMagnitude < 0.00000001f) return;
                faces[face].Add(point);
            }
        }
        // Clipped scrap is convex. Restore each planar polygon, not its triangulation seams.
        for (int i = 0; i < faces.Count; i++)
        {
            List<Vector3> face = faces[i];
            Vector3 center = Vector3.zero;
            foreach (Vector3 point in face) center += point;
            center /= face.Count;
            Vector3 u = (face[0] - center).normalized;
            Vector3 v = Vector3.Cross(planes[i].normal, u);
            face.Sort((a, b) => Mathf.Atan2(Vector3.Dot(a - center, v), Vector3.Dot(a - center, u))
                .CompareTo(Mathf.Atan2(Vector3.Dot(b - center, v), Vector3.Dot(b - center, u))));
        }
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
        if (owner.mesh != null && (owner.uniqueMesh || owner.meshDimensions.Equals(dimensions)))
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
