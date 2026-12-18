using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class ScrapMetalMeshTests
{
    private GameObject root;
    private Material material;

    [TearDown]
    public void TearDown()
    {
        if (root != null) Object.DestroyImmediate(root);
        if (material != null) Object.DestroyImmediate(material);
    }

    [Test]
    public void RectangularMetalKeepsUniformTextureDensityOnEveryFace()
    {
        root = GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.hideFlags = HideFlags.HideAndDontSave;
        root.transform.localScale = new Vector3(18f, 1f, 3f);
        ScrapMetalMesh.Apply(root.transform);
        Mesh mesh = root.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(mesh.vertexCount, Is.EqualTo(24));
        Vector3[] vertices = mesh.vertices;
        Vector2[] uv = mesh.uv;
        Vector3[] normals = mesh.normals;
        int[] triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 cross = Vector3.Cross(vertices[triangles[i + 1]] - vertices[triangles[i]],
                vertices[triangles[i + 2]] - vertices[triangles[i]]);
            Assert.That(Vector3.Dot(cross, normals[triangles[i]]), Is.GreaterThan(0f));
            for (int edge = 0; edge < 3; edge++)
            {
                int a = triangles[i + edge];
                int b = triangles[i + (edge + 1) % 3];
                float distance = Vector3.Scale(vertices[a] - vertices[b], root.transform.localScale).magnitude;
                Assert.That(Vector2.Distance(uv[a], uv[b]) / distance, Is.EqualTo(0.25f).Within(0.0001f));
            }
        }
        foreach (Vector3 vertex in vertices)
        {
            Assert.That(Mathf.Abs(vertex.x), Is.EqualTo(0.5f));
            Assert.That(Mathf.Abs(vertex.y), Is.EqualTo(0.5f));
            Assert.That(Mathf.Abs(vertex.z), Is.EqualTo(0.5f));
        }
    }

    [TestCase("Block")]
    [TestCase("LShape")]
    [TestCase("Cross")]
    [TestCase("Rectangular")]
    public void AssembliesHaveRecessedPanelsAndOpenDoorways(string shapeName)
    {
        root = new GameObject("Dense assembly test") { hideFlags = HideFlags.HideAndDontSave };
        var shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, shapeName);
        root.transform.localScale = shapeName == "Block" ? Vector3.one * 24f :
            shapeName == "Rectangular" ? new Vector3(48f, 24f, 24f) : new Vector3(36f, 24f, 36f);
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        Transform structure = root.transform.Find("Ship assembly");
        int decks = 0;
        int bulkheads = 0;
        int frames = 0;
        foreach (Transform part in structure)
        {
            if (part.name == "Deck") decks++;
            if (part.name == "Bulkhead") bulkheads++;
            if (part.name == "Frame") frames++;
            if (part.name == "Panel" || part.name == "Deck" || part.name == "Bulkhead")
            {
                Vector3 dimensions = part.lossyScale;
                Assert.That(Mathf.Min(dimensions.x, dimensions.y, dimensions.z), Is.EqualTo(12f * 0.09f * 0.35f).Within(0.001f));
                Assert.That(Mathf.Min(dimensions.x, dimensions.y, dimensions.z), Is.LessThan(12f * 0.09f));
            }
        }
        Assert.That(decks, Is.GreaterThan(0));
        Assert.That(bulkheads, Is.GreaterThan(0));
        Assert.That(frames, Is.EqualTo(shapeName == "Block" ? 108 : shapeName == "Rectangular" ? 192 : 144));
        Vector3 cellCenter = shapeName == "Block" ? new Vector3(-6f, -6f, -6f) :
            shapeName == "Rectangular" ? new Vector3(-18f, -6f, -6f) :
            shapeName == "LShape" ? new Vector3(-12f, -6f, -12f) : new Vector3(-12f, -6f, 0f);
        Vector3 doorway = shapeName == "Block" ? new Vector3(0f, -6f, -6f) :
            shapeName == "Rectangular" ? new Vector3(-12f, -6f, -6f) :
            shapeName == "LShape" ? new Vector3(-6f, -6f, -12f) : new Vector3(-6f, -6f, 0f);
        foreach (BoxCollider collider in structure.GetComponentsInChildren<BoxCollider>())
        foreach (Vector3 point in new[] { cellCenter, doorway })
        {
            Vector3 partPoint = collider.transform.InverseTransformPoint(root.transform.position + point);
            bool contains = Mathf.Abs(partPoint.x) < 0.5f && Mathf.Abs(partPoint.y) < 0.5f && Mathf.Abs(partPoint.z) < 0.5f;
            Assert.That(contains, Is.False, "Hallway cell centers must remain traversable.");
        }
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Block", 24f)]
    [TestCase("LShape", 24f)]
    [TestCase("Cross", 24f)]
    [TestCase("Rectangular", 12f)]
    [TestCase("Rectangular", 24f)]
    public void SlantedTilesHaveFourRectangularFramesAndJoinAFlatLanding(string shapeName, float cellSize)
    {
        root = new GameObject("Framed ramp test") { hideFlags = HideFlags.HideAndDontSave };
        var shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, shapeName);
        Vector3 grid = shapeName == "Block" ? Vector3.one * 2f :
            shapeName == "Rectangular" ? new Vector3(4f, 2f, 2f) : new Vector3(3f, 2f, 3f);
        root.transform.localScale = grid * cellSize;
        root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        typeof(FallingScrapSpawner).GetMethod("CreateAssemblyRamp", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        Transform section = root.transform.Find("Ship assembly/Ramp section");
        Transform ramp = section.Find("Ramp tile");
        Transform landing = section.Find("Landing tile");
        Assert.That(Vector3.Angle(ramp.up, root.transform.up), Is.InRange(10f, 35f));
        Assert.That(Vector3.Angle(landing.up, root.transform.up), Is.LessThan(0.001f));
        Vector3 cellCenter = root.transform.InverseTransformPoint(section.position);
        Vector3 halfCell = new Vector3(0.5f / grid.x, 0.5f / grid.y, 0.5f / grid.z);
        foreach (Transform tile in new[] { ramp, landing })
        {
            int frames = 0;
            bool left = false, right = false, front = false, back = false;
            foreach (Transform part in tile)
            {
                Assert.That(part.GetComponent<MeshFilter>().sharedMesh.vertexCount, Is.EqualTo(24));
                if (part.name == "Frame")
                {
                    frames++;
                    left |= part.localPosition.x < 0f;
                    right |= part.localPosition.x > 0f;
                    front |= part.localPosition.z > 0f;
                    back |= part.localPosition.z < 0f;
                }
                Vector3 xAxis = part.TransformVector(Vector3.right).normalized;
                Vector3 yAxis = part.TransformVector(Vector3.up).normalized;
                Vector3 zAxis = part.TransformVector(Vector3.forward).normalized;
                Assert.That(Mathf.Abs(Vector3.Dot(xAxis, yAxis)), Is.LessThan(0.0001f));
                Assert.That(Mathf.Abs(Vector3.Dot(yAxis, zAxis)), Is.LessThan(0.0001f));
                Assert.That(Mathf.Abs(Vector3.Dot(xAxis, zAxis)), Is.LessThan(0.0001f));
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 point = root.transform.InverseTransformPoint(part.TransformPoint(new Vector3(x, y, z) * 0.5f));
                    Vector3 offset = point - cellCenter;
                    float padding = part.name == "Junction" ? Mathf.Max(halfCell.x, halfCell.y, halfCell.z) * 0.06f : 0f;
                    Assert.That(Mathf.Abs(offset.x), Is.LessThanOrEqualTo(halfCell.x + padding + 0.0001f));
                    Assert.That(Mathf.Abs(offset.y), Is.LessThanOrEqualTo(halfCell.y + padding + 0.0001f));
                    Assert.That(Mathf.Abs(offset.z), Is.LessThanOrEqualTo(halfCell.z + padding + 0.0001f));
                }
            }
            int segments = Mathf.CeilToInt(Mathf.Sqrt(cellSize * cellSize * (0.55f * 0.55f + 0.25f * 0.25f)) / 6f);
            Assert.That(frames, Is.EqualTo(tile == ramp ? 2 * segments + 2 : 4));
            Assert.That(left && right && front && back, Is.True);
            Assert.That(tile.Find("Panel").localScale.y, Is.EqualTo(tile.Find("Frame").localScale.y * 0.35f).Within(0.001f));
        }
        Vector3 SurfaceEnd(Transform tile, int direction)
        {
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            foreach (Transform part in tile)
                if (part.name == "Frame")
                {
                    low = Mathf.Min(low, part.localPosition.z - part.localScale.z * 0.5f);
                    high = Mathf.Max(high, part.localPosition.z + part.localScale.z * 0.5f);
                }
            float length = high - low;
            float thickness = tile.Find("Panel").localScale.y;
            return tile.TransformPoint(new Vector3(0f, thickness * 0.5f, direction * length * 0.5f));
        }
        Vector3 low = SurfaceEnd(ramp, -1);
        Vector3 high = SurfaceEnd(ramp, 1);
        Assert.That(Vector3.Distance(high, SurfaceEnd(landing, -1)), Is.LessThan(0.001f));
        Assert.That(Vector3.Dot(high - low, root.transform.up), Is.EqualTo(cellSize * 0.25f).Within(0.001f));
    }

    [TestCase("Block")]
    [TestCase("LShape")]
    [TestCase("Cross")]
    [TestCase("Rectangular")]
    public void InitialAssemblyDamageRipsChunksAcrossSeveralSides(string shapeName)
    {
        AssembliesHaveRecessedPanelsAndOpenDoorways(shapeName);
        var shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        typeof(FallingScrapSpawner).GetMethod("CreateAssemblyRamp", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, System.Enum.Parse(shapeType, shapeName) });
        Transform structure = root.transform.Find("Ship assembly");
        CheckDamageAndConnectedSurvivors(structure);
    }

    [TestCase("Block")]
    [TestCase("LShape")]
    [TestCase("Cross")]
    [TestCase("Rectangular")]
    public void ModularWreckDamageLeavesNoDisconnectedRemnants(string shapeName)
    {
        root = new GameObject("Modular wreck damage") { hideFlags = HideFlags.HideAndDontSave };
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(type, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        root.transform.localScale = (Vector3)grid * 24f;
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        CheckDamageAndConnectedSurvivors(root.transform.Find("Ship assembly"), FallingScrap.ScrapSize.ShipWreck, 0.51f);
    }

    [TestCase(12f, FallingScrap.ScrapSize.ShipAssembly)]
    [TestCase(24f, FallingScrap.ScrapSize.ShipWreck)]
    public void InitialDamageStartsAtAssemblyCorners(float cellSize, FallingScrap.ScrapSize size)
    {
        root = new GameObject("Corner damage test") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.localScale = Vector3.one * (cellSize * 2f);
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, System.Enum.Parse(type, "Block") });
        Transform structure = root.transform.Find("Ship assembly");
        var before = new System.Collections.Generic.Dictionary<Collider, Vector3>();
        foreach (Collider part in structure.GetComponentsInChildren<Collider>())
            if (part.name == "Panel") before.Add(part, part.transform.localPosition);
        FallingScrap scrap = root.AddComponent<FallingScrap>();
        scrap.Initialize(size, root.transform.localScale, 12f, 1);
        Random.State state = Random.state;
        try
        {
            Random.InitState(1047);
            scrap.ApplyInitialDamage(0.01f);
        }
        finally { Random.state = state; }
        int cornerPanels = 0;
        foreach (var part in before)
            if (part.Key == null && Mathf.Abs(part.Value.x) > 0.25f &&
                Mathf.Abs(part.Value.y) > 0.25f && Mathf.Abs(part.Value.z) > 0.25f)
                cornerPanels++;
        Assert.That(cornerPanels, Is.GreaterThanOrEqualTo(3));
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Rectangular", 12f)]
    [TestCase("Block", 24f)]
    [TestCase("LShape", 24f)]
    [TestCase("Cross", 24f)]
    [TestCase("Rectangular", 24f)]
    public void EveryExteriorTurnHasAFramed45DegreeBevel(string shapeName, float cellSize)
    {
        root = new GameObject("Sloped roof test") { hideFlags = HideFlags.HideAndDontSave };
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(type, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        root.transform.localScale = (Vector3)grid * cellSize;
        root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        Transform structure = root.transform.Find("Ship assembly");
        typeof(FallingScrapSpawner).GetMethod("CreateAssemblyBevels", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        Transform bevels = structure.Find("Exterior bevels");
        MethodInfo hasCell = typeof(FallingScrapSpawner).GetMethod("AssemblyHasCell", BindingFlags.Static | BindingFlags.NonPublic);
        bool Occupied(Vector3Int cell) => (bool)hasCell.Invoke(null, new object[] { shape, cell });
        int expected = 0;
        Vector3 scale = root.transform.localScale;
        float width = cellSize * 0.25f;
        for (int along = 0; along < 3; along++)
        {
            int a = (along + 1) % 3, b = (along + 2) % 3;
            for (int segment = 0; segment < grid[along]; segment++)
            for (int ia = 0; ia <= grid[a]; ia++)
            for (int ib = 0; ib <= grid[b]; ib++)
            {
                var cells = new System.Collections.Generic.List<Vector3Int>();
                var missing = new System.Collections.Generic.List<Vector3Int>();
                for (int da = -1; da <= 0; da++)
                for (int db = -1; db <= 0; db++)
                {
                    Vector3Int cell = Vector3Int.zero;
                    cell[along] = segment;
                    cell[a] = ia + da;
                    cell[b] = ib + db;
                    if (Occupied(cell)) cells.Add(cell); else missing.Add(cell);
                }
                if (cells.Count != 1 && cells.Count != 3) continue;
                bool concave = cells.Count == 3;
                Vector3Int cornerCell = concave ? missing[0] : cells[0];
                int signA = concave ? (cornerCell[a] == ia ? 1 : -1) : (cornerCell[a] == ia ? -1 : 1);
                int signB = concave ? (cornerCell[b] == ib ? 1 : -1) : (cornerCell[b] == ib ? -1 : 1);
                Vector3 edge = Vector3.zero;
                edge[along] = (segment + 0.5f) * cellSize - scale[along] * 0.5f;
                edge[a] = ia * cellSize - scale[a] * 0.5f - signA * 0.54f;
                edge[b] = ib * cellSize - scale[b] * 0.5f - signB * 0.54f;
                float sign = concave ? 1f : -1f;
                Vector3 center = edge;
                center[a] += sign * signA * width * 0.5f;
                center[b] += sign * signB * width * 0.5f;
                Vector3 normal = Vector3.zero;
                normal[a] = signA;
                normal[b] = signB;
                Transform found = null;
                foreach (Transform tile in bevels)
                    if (Vector3.Distance(tile.localPosition, center) < 0.01f &&
                        Vector3.Angle(tile.localRotation * Vector3.up, normal) < 0.01f)
                    {
                        Assert.That(found, Is.Null, "An edge must not have duplicate bevels.");
                        found = tile;
                    }
                Assert.That(found, Is.Not.Null, $"Missing bevel along axis {along} at {edge}.");
                Assert.That(Vector3.Angle(found.localRotation * Vector3.up, Vector3.up), Is.EqualTo(45f).Within(0.001f)
                    .Or.EqualTo(90f).Within(0.001f).Or.EqualTo(135f).Within(0.001f));
                Assert.That(found.GetComponentsInChildren<Collider>().Length, Is.GreaterThan(4));
                foreach (Transform part in structure)
                {
                    if (!concave && part.GetComponent<MeshFilter>() != null)
                    foreach (Vector3 vertex in part.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        Vector3 position = Vector3.Scale(part.localPosition + Vector3.Scale(vertex, part.localScale), scale);
                        Vector3 offset = position - edge;
                        if (Mathf.Abs(offset[along]) >= cellSize * 0.5f - 0.001f ||
                            Mathf.Abs(offset[a]) > width + 1.08f || Mathf.Abs(offset[b]) > width + 1.08f) continue;
                        Assert.That(Vector3.Dot(normal, offset), Is.LessThanOrEqualTo(-width + 0.001f),
                            $"{shapeName} {part.name} protrudes through an exterior bevel at {position}.");
                    }
                    if (part.name != "Panel" && part.name != "Frame") continue;
                    Vector3 point = Vector3.Scale(part.localPosition, scale);
                    Vector3 partSize = Vector3.Scale(part.localScale, scale);
                    if (Mathf.Abs(point[along] - edge[along]) >= cellSize * 0.5f - 0.01f) continue;
                    if (part.name == "Frame")
                    {
                        bool alongEdge = partSize[along] > partSize[a] && partSize[along] > partSize[b];
                        Assert.That(alongEdge && Mathf.Abs(point[a] - edge[a]) < 0.56f &&
                            Mathf.Abs(point[b] - edge[b]) < 0.56f, Is.False, "The old corner beam must be removed.");
                        continue;
                    }
                    int face = partSize.x <= partSize.y && partSize.x <= partSize.z ? 0 :
                        partSize.y <= partSize.z ? 1 : 2;
                    if (face != a && face != b || Mathf.Abs(point[face] - edge[face]) > 0.56f) continue;
                    int tangent = face == a ? b : a;
                    int direction = tangent == a ? signA : signB;
                    float near = (point[tangent] - edge[tangent]) * direction - partSize[tangent] * 0.5f;
                    float far = near + partSize[tangent];
                    if (near > width + 0.56f || far < -width - 0.56f) continue;
                    if (concave)
                        Assert.That(near, Is.GreaterThanOrEqualTo(width - 0.01f), "A wall still fills a concave bevel.");
                    else
                        Assert.That(far, Is.LessThanOrEqualTo(-width + 0.01f), "A wall still fills a convex bevel.");
                }
                expected++;
            }
        }
        Assert.That(bevels.childCount, Is.EqualTo(expected));
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Rectangular", 12f)]
    [TestCase("Block", 24f)]
    [TestCase("LShape", 24f)]
    [TestCase("Cross", 24f)]
    [TestCase("Rectangular", 24f)]
    public void UndamagedExteriorFacesHaveNoGapsBetweenRooms(string shapeName, float cellSize)
    {
        EveryExteriorTurnHasAFramed45DegreeBevel(shapeName, cellSize);
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(type, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        MethodInfo hasCell = typeof(FallingScrapSpawner).GetMethod("AssemblyHasCell", BindingFlags.Static | BindingFlags.NonPublic);
        bool Occupied(Vector3Int cell) => (bool)hasCell.Invoke(null, new object[] { shape, cell });
        Collider[] parts = root.GetComponentsInChildren<Collider>();
        foreach (Collider part in parts) part.enabled = true;
        Physics.SyncTransforms();
        Vector3 dimensions = root.transform.localScale;
        for (int x = 0; x < grid.x; x++)
        for (int y = 0; y < grid.y; y++)
        for (int z = 0; z < grid.z; z++)
        {
            Vector3Int cell = new Vector3Int(x, y, z);
            if (!Occupied(cell)) continue;
            for (int axis = 0; axis < 3; axis++)
            for (int direction = -1; direction <= 1; direction += 2)
            {
                Vector3Int neighbor = cell;
                neighbor[axis] += direction;
                if (Occupied(neighbor)) continue;
                int a = (axis + 1) % 3, b = (axis + 2) % 3;
                for (int ia = 0; ia <= 12; ia++)
                for (int ib = 0; ib <= 12; ib++)
                {
                    Vector3 point = ((Vector3)cell + Vector3.one * 0.5f) * cellSize - dimensions * 0.5f;
                    point[axis] += direction * (cellSize - 1.08f) * 0.5f;
                    bool nearBevel = false;
                    foreach (int tangent in new[] { a, b })
                    {
                        float offset = (((tangent == a ? ia : ib) + 0.17f) / 12.37f - 0.5f) * (cellSize - 1.2f);
                        point[tangent] += offset;
                        neighbor = cell;
                        neighbor[tangent] += offset < 0f ? -1 : 1;
                        if (!Occupied(neighbor) && Mathf.Abs(offset) > cellSize * 0.25f - 0.6f)
                            nearBevel = true;
                    }
                    if (nearBevel) continue;
                    Vector3 normal = Vector3.zero;
                    normal[axis] = direction;
                    Vector3 worldNormal = root.transform.rotation * normal;
                    float reach = cellSize * 0.25f + 2f;
                    Ray ray = new Ray(root.transform.position + root.transform.rotation * point + worldNormal * reach, -worldNormal);
                    bool covered = false;
                    foreach (Collider part in parts)
                        if (part.Raycast(ray, out RaycastHit hit, reach + 0.6f)) { covered = true; break; }
                    Assert.That(covered, Is.True, $"{shapeName} has an undamaged face gap at {point}, axis {axis}.");
                }
            }
        }
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Rectangular", 12f)]
    [TestCase("Block", 24f)]
    [TestCase("LShape", 24f)]
    [TestCase("Cross", 24f)]
    [TestCase("Rectangular", 24f)]
    public void SlantedCornerMetalStopsFlushAtWallEndpoints(string shapeName, float cellSize)
    {
        EveryExteriorTurnHasAFramed45DegreeBevel(shapeName, cellSize);
        Transform bevels = root.transform.Find("Ship assembly/Exterior bevels");
        foreach (Transform tile in bevels)
        {
            Vector3 tangent = tile.localRotation * Vector3.forward;
            foreach (Transform part in tile)
            foreach (Vector3 vertex in part.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                Vector3 point = tile.localRotation * (part.localPosition + Vector3.Scale(vertex, part.localScale));
                for (int axis = 0; axis < 3; axis++)
                    if (Mathf.Abs(tangent[axis]) > 0.1f)
                        Assert.That(Mathf.Abs(point[axis]), Is.LessThanOrEqualTo(cellSize * 0.125f + 0.001f),
                            $"{shapeName} {part.name} extends beyond its adjoining wall endpoint.");
                if (part.name == "Junction")
                {
                    Vector3 offset = Vector3.Scale(vertex, part.localScale);
                    Assert.That(Mathf.Abs(offset.y), Is.LessThanOrEqualTo(0.54f + 0.001f),
                        "A corner junction must not project beyond the surrounding frames.");
                }
            }
        }
    }

    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("LShape", 24f)]
    [TestCase("Cross", 24f)]
    public void InwardCornersHaveClosedTopAndBottomSurfaces(string shapeName, float cellSize)
    {
        EveryExteriorTurnHasAFramed45DegreeBevel(shapeName, cellSize);
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(type, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        MethodInfo hasCell = typeof(FallingScrapSpawner).GetMethod("AssemblyHasCell", BindingFlags.Static | BindingFlags.NonPublic);
        bool Occupied(Vector3Int cell) => (bool)hasCell.Invoke(null, new object[] { shape, cell });
        Collider[] parts = root.GetComponentsInChildren<Collider>();
        foreach (Collider part in parts) part.enabled = true;
        Physics.SyncTransforms();
        for (int x = 0; x < grid.x; x++)
        for (int z = 0; z < grid.z; z++)
        foreach (int dx in new[] { -1, 1 })
        foreach (int dz in new[] { -1, 1 })
        {
            Vector3Int cell = new Vector3Int(x, 0, z);
            if (!Occupied(cell) || !Occupied(cell + new Vector3Int(dx, 0, 0)) ||
                !Occupied(cell + new Vector3Int(0, 0, dz)) || Occupied(cell + new Vector3Int(dx, 0, dz))) continue;
            foreach (int direction in new[] { -1, 1 })
            {
                float width = cellSize * 0.25f;
                Vector3 point = ((Vector3)cell + Vector3.one * 0.5f) * cellSize - root.transform.localScale * 0.5f;
                point.x += dx * ((cellSize - 1.08f) * 0.5f + width / 3f);
                point.z += dz * ((cellSize - 1.08f) * 0.5f + width / 3f);
                point.y = direction * (root.transform.localScale.y * 0.5f - 0.54f - width);
                Vector3 normal = root.transform.up * direction;
                Ray ray = new Ray(root.transform.position + root.transform.rotation * point + normal, -normal);
                bool covered = false;
                foreach (Collider part in parts)
                    if (part.Raycast(ray, out RaycastHit hit, 1.3f)) { covered = true; break; }
                Assert.That(covered, Is.True, $"{shapeName} has an open inward corner at {point}.");
            }
        }
    }

    [TestCase(FallingScrap.ScrapSize.ShipAssembly)]
    [TestCase(FallingScrap.ScrapSize.ShipWreck)]
    public void SpawnedAssembliesAndWrecksRetainSomeBeveledPanelsAfterDamage(FallingScrap.ScrapSize size)
    {
        root = new GameObject("Sloped spawn test") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = new Vector3(200000f, 1000f, 200000f);
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        PlayerStats player = root.AddComponent<PlayerStats>();
        FallingScrapSpawner spawner = root.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        void Set(string name, object value) =>
            typeof(FallingScrapSpawner).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(spawner, value);
        Set("player", player);
        Set("scrapMaterial", material);
        Set("enableEffects", false);
        Set("rampTileChance", 0f);
        MethodInfo create = typeof(FallingScrapSpawner).GetMethod("CreatePiece", BindingFlags.Instance | BindingFlags.NonPublic);
        Random.State state = Random.state;
        try
        {
            foreach (int seed in new[] { 137, 623, 1741 })
            {
                Random.InitState(seed);
                FallingScrap piece = (FallingScrap)create.Invoke(spawner, new object[] { size, root.transform.position, false });
                Transform bevels = piece.transform.Find("Ship assembly/Exterior bevels");
                Assert.That(bevels, Is.Not.Null);
                bool hasPanel = false;
                foreach (Transform tile in bevels)
                foreach (Transform part in tile)
                    if (part.name == "Panel") hasPanel = true;
                Assert.That(hasPanel, Is.True, "Initial damage must leave visible beveled panels on each piece.");
                Object.DestroyImmediate(piece.gameObject);
            }
        }
        finally { Random.state = state; }
    }

    [TestCase("Block", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Block", 24f)]
    [TestCase("Cross", 24f)]
    public void ExteriorBevelsRemainConnectedToTheirAssembly(string shapeName, float cellSize)
    {
        root = new GameObject("Connected bevel test") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = new Vector3(200000f, 1000f, 200000f);
        root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(type, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        root.transform.localScale = (Vector3)grid * cellSize;
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        typeof(FallingScrapSpawner).GetMethod("CreateAssemblyBevels", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        typeof(FallingScrapSpawner).GetMethod("CreateInteriorSlopedRoof", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        Transform structure = root.transform.Find("Ship assembly");
        Transform bevels = structure.Find("Exterior bevels");
        Transform roof = structure.Find("Interior sloped roof");
        FallingScrap scrap = root.AddComponent<FallingScrap>();
        scrap.Initialize(cellSize == 12f ? FallingScrap.ScrapSize.ShipAssembly : FallingScrap.ScrapSize.ShipWreck,
            root.transform.localScale, 12f, 1);
        Collider[] parts = structure.GetComponentsInChildren<Collider>();
        object[] arguments = { parts, null };
        var connections = (System.Collections.Generic.List<int>[])typeof(FallingScrap)
            .GetMethod("GetModuleConnections", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scrap, arguments);
        var reached = new bool[parts.Length];
        var queue = new System.Collections.Generic.Queue<int>();
        for (int i = 0; i < parts.Length; i++)
            if (!parts[i].transform.IsChildOf(bevels) && !parts[i].transform.IsChildOf(roof))
                { reached[i] = true; queue.Enqueue(i); }
        while (queue.Count > 0)
            foreach (int next in connections[queue.Dequeue()])
                if (!reached[next]) { reached[next] = true; queue.Enqueue(next); }
        for (int i = 0; i < parts.Length; i++)
            if (parts[i].transform.IsChildOf(bevels) || parts[i].transform.IsChildOf(roof))
                Assert.That(reached[i], Is.True, $"A sloped segment must connect to the assembly: {parts[i].transform.parent.name}/{parts[i].name} at {root.transform.InverseTransformPoint(parts[i].transform.position)}.");
    }

    [TestCase(12f)]
    [TestCase(24f)]
    public void ConcaveBevelsAreIncludedInBothCollisionPhases(float cellSize)
    {
        root = new GameObject("Concave bevel collision") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = new Vector3(10000f, 1000f, 10000f);
        root.transform.localScale = new Vector3(3f, 2f, 3f) * cellSize;
        root.AddComponent<BoxCollider>();
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(type, "LShape");
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        typeof(FallingScrapSpawner).GetMethod("CreateAssemblyBevels", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, shape });
        FallingScrap scrap = root.AddComponent<FallingScrap>();
        scrap.Initialize(cellSize == 12f ? FallingScrap.ScrapSize.ShipAssembly : FallingScrap.ScrapSize.ShipWreck,
            root.transform.localScale, 12f, 1);
        typeof(FallingScrapSpawner).GetMethod("ConfigureAssemblyCollision", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { scrap, shape });
        GameObject obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            float corner = -cellSize * 0.5f + cellSize * 0.125f - 0.54f;
            obstacle.transform.position = root.transform.position + new Vector3(corner, -cellSize * 0.5f, corner);
            obstacle.transform.localScale = Vector3.one * 0.05f;
            Physics.SyncTransforms();
            Collider target = obstacle.GetComponent<Collider>();
            BoxCollider[] parts = root.transform.Find("Ship assembly").GetComponentsInChildren<BoxCollider>();
            var overlaps = (System.Collections.Generic.Dictionary<Collider, Vector3>)typeof(FallingScrap)
                .GetMethod("FindPartOverlaps", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(scrap, new object[] { parts });
            Assert.That(overlaps.ContainsKey(target), Is.True, "The obstacle must touch the sloped panel.");
            var centers = (Vector3[])typeof(FallingScrap).GetField("collisionCenters", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(scrap);
            MethodInfo box = typeof(FallingScrap).GetMethod("GetCollisionBox", BindingFlags.Instance | BindingFlags.NonPublic);
            bool broadHit = false;
            for (int i = 0; i < centers.Length; i++)
            {
                object[] args = { i, null, root.transform.position, root.transform.rotation, Vector3.zero, Vector3.zero, Quaternion.identity };
                box.Invoke(scrap, args);
                foreach (Collider candidate in Physics.OverlapBox((Vector3)args[4], (Vector3)args[5], (Quaternion)args[6]))
                    if (candidate == target) broadHit = true;
            }
            Assert.That(broadHit, Is.True, "The broad phase must include the concave bevel.");
        }
        finally { Object.DestroyImmediate(obstacle); }
    }

    private void CheckDamageAndConnectedSurvivors(Transform structure,
        FallingScrap.ScrapSize size = FallingScrap.ScrapSize.ShipAssembly, float fraction = 0.405f)
    {
        FallingScrap scrap = root.AddComponent<FallingScrap>();
        scrap.Initialize(size, root.transform.localScale, 12f, 1);
        Physics.SyncTransforms();
        var before = new System.Collections.Generic.Dictionary<Collider, Bounds>();
        int framesBefore = 0;
        var exterior = new System.Collections.Generic.Dictionary<Collider, int>();
        foreach (Collider collider in structure.GetComponentsInChildren<Collider>())
        {
            before.Add(collider, collider.bounds);
            if (collider.name == "Frame") framesBefore++;
            if (collider.name == "Panel" && collider.transform.parent == structure)
            {
                Vector3 span = collider.bounds.size;
                int axis = span.x <= span.y && span.x <= span.z ? 0 : span.y <= span.z ? 1 : 2;
                exterior.Add(collider, axis * 2 + (collider.bounds.center[axis] >= 0f ? 1 : 0));
            }
        }
        scrap.ApplyInitialDamage(fraction);
        var remaining = new System.Collections.Generic.HashSet<Collider>(structure.GetComponentsInChildren<Collider>());
        var survivors = new System.Collections.Generic.List<Bounds>();
        var damagedSides = new System.Collections.Generic.HashSet<int>();
        int removed = 0;
        int framesAfter = 0;
        foreach (Collider collider in remaining)
            if (collider.name == "Frame") framesAfter++;
        Assert.That(framesAfter, Is.LessThan(framesBefore), "A ripped chunk must remove framing too.");
        foreach (var entry in before)
        {
            if (remaining.Contains(entry.Key)) survivors.Add(entry.Value);
            else
            {
                removed++;
                if (exterior.TryGetValue(entry.Key, out int side)) damagedSides.Add(side);
            }
        }
        Assert.That(removed, Is.GreaterThanOrEqualTo(Mathf.RoundToInt(before.Count * fraction)));
        Assert.That(damagedSides.Count, Is.GreaterThanOrEqualTo(3), "Several exterior sides must have ripped-out damage.");
        Assert.That(survivors.Count, Is.GreaterThan(0));
        var reached = new System.Collections.Generic.HashSet<int> { 0 };
        bool grew = true;
        while (grew)
        {
            grew = false;
            for (int a = 0; a < survivors.Count; a++)
            {
                if (!reached.Contains(a)) continue;
                Bounds contact = survivors[a];
                contact.Expand(0.05f);
                for (int b = 0; b < survivors.Count; b++)
                    if (!reached.Contains(b) && contact.Intersects(survivors[b]))
                    {
                        reached.Add(b);
                        grew = true;
                    }
            }
        }
        Assert.That(reached.Count, Is.EqualTo(survivors.Count), "No disconnected panel or framed island may remain attached.");
    }

    [Test]
    public void InitialDamageRemovesFloatingPanelsAndFramedSquares()
    {
        root = new GameObject("Support test") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.rotation = Quaternion.Euler(11f, 37f, 5f);
        var structure = new GameObject("Ship assembly");
        structure.transform.SetParent(root.transform, false);
        for (int i = 0; i < 5; i++) CreateSupportPart(structure.transform, "Frame", Vector3.right * i, Vector3.one);
        CreateSupportPart(structure.transform, "Panel", new Vector3(2f, 0.8f, 0f), new Vector3(0.5f, 0.6f, 0.5f));
        CreateSupportPart(structure.transform, "Panel", Vector3.right * 20f, Vector3.one * 0.4f);
        CreateSupportSquare(structure.transform, 25f);
        FallingScrap scrap = root.AddComponent<FallingScrap>();
        scrap.Initialize(FallingScrap.ScrapSize.ShipWreck, Vector3.one * 30f, 12f, 1);
        scrap.ApplyInitialDamage(0.1f);
        Assert.That(structure.transform.childCount, Is.InRange(5, 6));
        foreach (Transform part in structure.transform)
            Assert.That(part.localPosition.x, Is.LessThan(10f), "Floating geometry must be removed from the assembly.");
    }

    [Test]
    public void BreakingASupportReleasesTheDisconnectedFramedSection()
    {
        root = new GameObject("Broken support test") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.rotation = Quaternion.Euler(0f, 37f, 0f);
        var structure = new GameObject("Ship assembly");
        structure.transform.SetParent(root.transform, false);
        for (int i = -8; i < 0; i++) CreateSupportPart(structure.transform, "Frame", Vector3.right * i, Vector3.one);
        GameObject bridge = CreateSupportPart(structure.transform, "Frame", Vector3.zero, new Vector3(1.8f, 1f, 1f));
        GameObject[] island = CreateSupportSquare(structure.transform, 2f);
        try
        {
            FallingScrap scrap = root.AddComponent<FallingScrap>();
            scrap.Initialize(FallingScrap.ScrapSize.ShipWreck, Vector3.one * 12f, 12f, 1);
            typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(scrap, 1f);
            MethodInfo breakOff = typeof(FallingScrap).GetMethod("BreakOff", BindingFlags.Instance | BindingFlags.NonPublic);
            Collider support = bridge.GetComponent<Collider>();
            breakOff.Invoke(scrap, new object[] { support, bridge.transform.position });
            Assert.That(structure.transform.childCount, Is.EqualTo(13), "A support still requires two hits.");
            breakOff.Invoke(scrap, new object[] { support, bridge.transform.position });
            Assert.That(structure.transform.childCount, Is.EqualTo(8));
            foreach (GameObject part in island)
            {
                Assert.That(part.transform.parent, Is.Null);
                Assert.That(part.GetComponent<ScrapPhysicsFragment>(), Is.Not.Null);
                Assert.That(part.GetComponent<Rigidbody>(), Is.Not.Null);
            }
        }
        finally
        {
            foreach (GameObject part in island) if (part != null) Object.DestroyImmediate(part);
            if (bridge != null) Object.DestroyImmediate(bridge);
        }
    }

    private static GameObject CreateSupportPart(Transform parent, string name, Vector3 position, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.hideFlags = HideFlags.HideAndDontSave;
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        return part;
    }

    private static GameObject[] CreateSupportSquare(Transform parent, float x)
    {
        return new[]
        {
            CreateSupportPart(parent, "Frame", new Vector3(x, 0f, -1f), new Vector3(2.2f, 0.2f, 0.2f)),
            CreateSupportPart(parent, "Frame", new Vector3(x, 0f, 1f), new Vector3(2.2f, 0.2f, 0.2f)),
            CreateSupportPart(parent, "Frame", new Vector3(x - 1f, 0f, 0f), new Vector3(0.2f, 0.2f, 2f)),
            CreateSupportPart(parent, "Frame", new Vector3(x + 1f, 0f, 0f), new Vector3(0.2f, 0.2f, 2f))
        };
    }

    [TestCase(12f, 4)]
    [TestCase(24f, 16)]
    [TestCase(36f, 36)]
    public void LargerFacesTileWithoutInteriorBeamsAndKeepStandardPillars(float roomSize, int platesPerFace)
    {
        root = new GameObject("Modular assembly test") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.localScale = Vector3.one * roomSize * 2f;
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, System.Enum.Parse(type, "Block") });
        int plates = 0;
        int frames = 0;
        float plateArea = 0f;
        foreach (Transform part in root.transform.Find("Ship assembly"))
        {
            Vector3 size = part.lossyScale;
            if (part.name == "Panel")
            {
                plates++;
                Assert.That(Mathf.Min(size.x, size.y, size.z), Is.EqualTo(0.378f).Within(0.001f));
                plateArea += size.x * size.y * size.z / 0.378f;
            }
            if (part.name == "Frame")
            {
                frames++;
                int along = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                for (int axis = 0; axis < 3; axis++)
                {
                    if (axis == along) continue;
                    Assert.That(size[axis], Is.EqualTo(1.08f).Within(0.001f));
                    float offset = Mathf.Abs(part.position[axis]);
                    Assert.That(offset < 0.001f || Mathf.Abs(offset - (roomSize - 0.54f)) < 0.001f,
                        Is.True, "Pillars belong at room-face borders, not between adjacent plates.");
                }
            }
            if (part.name == "Frame" || part.name == "Door frame")
                Assert.That(Mathf.Min(size.x, size.y, size.z), Is.EqualTo(1.08f).Within(0.001f));
            if (part.name != "Junction")
                Assert.That(Mathf.Max(size.x, size.y, size.z), Is.LessThanOrEqualTo(6.001f));
        }
        Assert.That(plates, Is.EqualTo(24 * platesPerFace));
        Assert.That(frames, Is.EqualTo(54 * Mathf.RoundToInt(roomSize / 6f)));
        float expectedArea = 20f * Mathf.Pow(roomSize - 1.08f, 2f) + 4f * Mathf.Pow(roomSize - 0.54f, 2f);
        Assert.That(plateArea, Is.EqualTo(expectedArea).Within(0.1f),
            "Adjacent plates must fill each face without beam-sized gaps.");
    }

    [Test]
    public void SubdividedBulkheadPanelsMeetWithoutSeamBeams()
    {
        root = new GameObject("Ship assembly") { hideFlags = HideFlags.HideAndDontSave };
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateHallwayPart", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, "Bulkhead", Vector3.zero,
                new Vector3(1.08f, 36f, 36f), material, 0 });
        Assert.That(root.transform.childCount, Is.EqualTo(36));
        foreach (Transform part in root.transform)
        {
            Assert.That(part.name, Is.EqualTo("Bulkhead"));
            Assert.That(part.localScale.y, Is.EqualTo(6f).Within(0.001f));
            Assert.That(part.localScale.z, Is.EqualTo(6f).Within(0.001f));
            Assert.That(part.localPosition.y / 6f + 0.5f, Is.EqualTo(Mathf.Round(part.localPosition.y / 6f + 0.5f)).Within(0.001f));
            Assert.That(part.localPosition.z / 6f + 0.5f, Is.EqualTo(Mathf.Round(part.localPosition.z / 6f + 0.5f)).Within(0.001f));
        }
    }

    [Test]
    public void SmallestStandalonePanelSplitsIntoFourCoplanarPiecesWithoutBeams()
    {
        root = new GameObject("Scrap structure") { hideFlags = HideFlags.HideAndDontSave };
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateHallwayPart", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, "Panel", Vector3.zero,
                new Vector3(10.92f, 1.08f, 10.92f), material, 1 });
        Assert.That(root.transform.childCount, Is.EqualTo(4));
        foreach (Transform part in root.transform)
        {
            Assert.That(part.name, Is.EqualTo("Panel"));
            Assert.That(part.localScale.x, Is.EqualTo(5.46f).Within(0.001f));
            Assert.That(part.localScale.z, Is.EqualTo(5.46f).Within(0.001f));
            Assert.That(part.localScale.y, Is.EqualTo(0.378f).Within(0.001f));
            Assert.That(part.localPosition.y, Is.Zero);
            Assert.That(Mathf.Abs(part.localPosition.x), Is.EqualTo(2.73f).Within(0.001f));
            Assert.That(Mathf.Abs(part.localPosition.z), Is.EqualTo(2.73f).Within(0.001f));
        }
    }

    [TestCase(7f, 2)]
    [TestCase(12f, 2)]
    [TestCase(24f, 4)]
    [TestCase(36f, 6)]
    public void PillarsKeepTheSameWidthAndStackEndToEnd(float length, int segments)
    {
        root = new GameObject("Pillar test") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.localScale = Vector3.one * length;
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateHallwayPart", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, "Frame", Vector3.zero,
                new Vector3(0.09f, 1f, 0.09f), material, -1 });
        Assert.That(root.transform.childCount, Is.EqualTo(segments));
        float end = -length * 0.5f;
        foreach (Transform part in root.transform)
        {
            Assert.That(part.lossyScale.x, Is.EqualTo(1.08f).Within(0.001f));
            Assert.That(part.lossyScale.z, Is.EqualTo(1.08f).Within(0.001f));
            Assert.That(part.lossyScale.y, Is.EqualTo(length / segments).Within(0.001f));
            Assert.That(part.position.y - part.lossyScale.y * 0.5f, Is.EqualTo(end).Within(0.001f));
            end += part.lossyScale.y;
        }
        Assert.That(end, Is.EqualTo(length * 0.5f).Within(0.001f));
    }

    [Test]
    public void JunctionsOnlyAppearWhereDifferentBeamDirectionsMeet()
    {
        root = new GameObject("Junction test") { hideFlags = HideFlags.HideAndDontSave };
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        CreateSupportPart(root.transform, "Frame", Vector3.up * -2f, new Vector3(1.08f, 4f, 1.08f));
        CreateSupportPart(root.transform, "Frame", Vector3.up * 2f, new Vector3(1.08f, 4f, 1.08f));
        MethodInfo junctions = typeof(FallingScrapSpawner).GetMethod("CreateFrameJunctions", BindingFlags.Static | BindingFlags.NonPublic);
        junctions.Invoke(null, new object[] { root.transform, material, false });
        Assert.That(root.transform.Find("Junction"), Is.Null);
        CreateSupportPart(root.transform, "Frame", Vector3.zero, new Vector3(4f, 1.08f, 1.08f));
        junctions.Invoke(null, new object[] { root.transform, material, false });
        Assert.That(root.transform.Find("Junction"), Is.Not.Null);
        Assert.That(root.transform.childCount, Is.EqualTo(4));
    }

    [Test]
    public void RectangularAssemblyProvidesMoreWalkableDeckAreaAndRaisedCubeJunctions()
    {
        float otherArea = 0f;
        foreach (string shape in new[] { "Block", "LShape", "Cross", "Rectangular" })
        {
            AssembliesHaveRecessedPanelsAndOpenDoorways(shape);
            float area = 0f;
            int junctions = 0;
            var positions = new System.Collections.Generic.HashSet<Vector3>();
            foreach (Transform part in root.transform.Find("Ship assembly"))
            {
                if (part.name == "Deck") area += part.lossyScale.x * part.lossyScale.z;
                if (part.name != "Junction") continue;
                junctions++;
                Assert.That(positions.Add(part.localPosition), Is.True);
                Vector3 size = part.lossyScale;
                Assert.That(size.x, Is.EqualTo(size.y).Within(0.001f));
                Assert.That(size.z, Is.EqualTo(size.y).Within(0.001f));
                Assert.That(size.y, Is.GreaterThan(12f * 0.09f));
            }
            Assert.That(junctions, Is.GreaterThan(0));
            if (shape == "Rectangular")
            {
                Assert.That(root.transform.localScale.x, Is.EqualTo(root.transform.localScale.z * 2f));
                Assert.That(area, Is.GreaterThan(otherArea * 1.5f));
            }
            else otherArea = Mathf.Max(otherArea, area);
            TearDown();
        }
    }

    [Test]
    public void AssemblyOrientationBiasKeepsMostWrecksWalkableWithoutEliminatingInvertedSpawns()
    {
        var orientation = (System.Func<float, Quaternion>)System.Delegate.CreateDelegate(typeof(System.Func<float, Quaternion>),
            typeof(FallingScrapSpawner).GetMethod("AssemblySpawnRotation", BindingFlags.Static | BindingFlags.NonPublic));
        Random.State state = Random.state;
        try
        {
            Random.InitState(1764);
            int walkable = 0, inverted = 0;
            for (int i = 0; i < 1000; i++)
            {
                float tilt = Vector3.Angle(orientation(0.8f) * Vector3.up, Vector3.up);
                if (tilt <= 12.01f) walkable++;
                if (tilt > 90f) inverted++;
            }
            Assert.That(walkable, Is.InRange(750, 870));
            Assert.That(inverted, Is.GreaterThan(50));
        }
        finally { Random.state = state; }
    }

    [Test]
    public void InitialDebrisIsDenserAndLargerNearTerrainEdges()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var edge = (System.Func<Vector2, float>)System.Delegate.CreateDelegate(typeof(System.Func<Vector2, float>),
            typeof(FallingScrapSpawner).GetMethod("InitialEdgeStrength", flags));
        var density = (System.Func<float, float>)System.Delegate.CreateDelegate(typeof(System.Func<float, float>),
            typeof(FallingScrapSpawner).GetMethod("InitialDensityWeight", flags));
        var size = (System.Func<float, float, FallingScrap.ScrapSize>)System.Delegate.CreateDelegate(
            typeof(System.Func<float, float, FallingScrap.ScrapSize>), typeof(FallingScrapSpawner).GetMethod("InitialScrapSize", flags));
        Assert.That(edge(new Vector2(0.5f, 0.5f)), Is.EqualTo(0f));
        Assert.That(edge(new Vector2(0f, 0.5f)), Is.EqualTo(1f));
        Assert.That(density(0.8f), Is.GreaterThan(density(0.2f) * 5f));
        float centerSize = 0f, edgeSize = 0f;
        for (int i = 0; i < 1000; i++)
        {
            float roll = (i + 0.5f) / 1000f;
            centerSize += (int)size(0f, roll);
            edgeSize += (int)size(1f, roll);
        }
        Assert.That(edgeSize / 1000f, Is.GreaterThan(centerSize / 1000f + 1f));
    }
}
