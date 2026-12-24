using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class ScrapMetalMeshTests
{
    private GameObject root;
    private Material material;
    private System.Collections.IDictionary interiorPartitions;

    [TestCase("ScrapFire")]
    [TestCase("ChemicalFire")]
    public void FireMaterialRendersTaperedAnimatedFlames(string resource)
    {
        Material asset = Resources.Load<Material>(resource);
        Assert.That(asset, Is.Not.Null);
        material = new Material(asset);
        RenderTexture render = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGBFloat);
        Texture2D image = new Texture2D(64, 64, TextureFormat.RGBAFloat, false, true);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Color[] first = Frame(0f), second = Frame(0.8f);
            float energy = 0f, change = 0f;
            int lower = 0, upper = 0;
            for (int pixel = 0; pixel < first.Length; pixel++)
            {
                energy += Brightness(first[pixel]);
                change += Mathf.Abs(Brightness(first[pixel]) - Brightness(second[pixel]));
            }
            for (int x = 0; x < 64; x++)
            {
                if (Brightness(first[12 * 64 + x]) > 0.05f) lower++;
                if (Brightness(first[52 * 64 + x]) > 0.05f) upper++;
            }
            Assert.That(energy / first.Length, Is.GreaterThan(0.02f));
            Assert.That(change / first.Length, Is.GreaterThan(0.005f));
            Assert.That(upper, Is.GreaterThan(0).And.LessThan(lower));
            Assert.That(first[0].r + first[63].r, Is.LessThan(0.001f));
            Assert.That(UnityEditor.ShaderUtil.ShaderHasError(material.shader), Is.False);
            if (resource == "ChemicalFire")
            {
                Color low = Color.black, high = Color.black;
                for (int x = 0; x < 64; x++)
                {
                    low += first[12 * 64 + x];
                    high += first[52 * 64 + x];
                }
                Assert.That(low.g, Is.GreaterThan(low.r).And.GreaterThan(low.b));
                Assert.That(high.b, Is.GreaterThan(high.g));
                Assert.That(high.r, Is.GreaterThan(high.g), "Flame tips should transition to violet.");
            }

            float Brightness(Color color) => Mathf.Max(color.r, color.g, color.b);

            Color[] Frame(float time)
            {
                material.SetFloat("_AnimationTime", time);
                RenderTexture.active = render;
                GL.Clear(true, true, Color.clear);
                Graphics.Blit(Texture2D.whiteTexture, render, material);
                image.ReadPixels(new Rect(0f, 0f, 64f, 64f), 0, 0);
                image.Apply();
                return image.GetPixels();
            }
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
            render.Release();
            Object.DestroyImmediate(render);
        }
    }

    [TestCase("Block")]
    [TestCase("LongRectangular")]
    public void DoorTrimTapersIntoTheFloorAndContinuesAboveTheOpening(string shapeName)
    {
        Random.State state = Random.state;
        try
        {
            Random.InitState(173);
            CreateInteriorTestAssembly(shapeName, 12f, true);
            Collider[] parts = root.GetComponentsInChildren<Collider>();
            int checkedDoors = 0;
            foreach (System.Collections.DictionaryEntry entry in interiorPartitions)
            {
                if (entry.Value.ToString() != "Door") continue;
                var key = (System.ValueTuple<Vector3Int, int>)entry.Key;
                Vector3Int cell = key.Item1;
                int axis = key.Item2, tangent = axis == 0 ? 2 : 0;
                Vector3 center = ((Vector3)cell + Vector3.one * 0.5f) * 12f - root.transform.localScale * 0.5f;
                float wall = center[axis] + 6f - 0.189f;
                float floor = -root.transform.localScale.y * 0.5f + cell.y * 12f + (cell.y == 0 ? 1.08f : 0.54f);
                float ceiling = center.y + 6f - (cell.y == 1 ? 0.729f : 0.54f);
                int side = cell[tangent] > 0 ? -1 : 1;
                foreach (float distance in new[] { 0.15f, 0.6f, 1.2f })
                {
                    Vector3 point = center;
                    point[axis] = wall - 0.4f;
                    point[tangent] += side * (3.24f + distance);
                    point.y = floor + 3f;
                    Assert.That(Nearest(point, Vector3.down), Is.EqualTo(3f - distance).Within(0.02f),
                        "The doorway end must descend at 45 degrees rather than terminate vertically.");
                }
                Vector3 roof = center;
                roof[axis] = wall - 0.4f;
                roof.y = ceiling - 3f;
                Assert.That(Nearest(roof, Vector3.up), Is.EqualTo(3f - 2.16f + 0.4f).Within(0.02f),
                    "Roof trim must continue across the doorway.");
                checkedDoors++;
            }
            Assert.That(checkedDoors, Is.GreaterThan(0));
            foreach (Transform part in root.transform.Find("Ship assembly"))
                if (part.name == "Junction")
                    Assert.That(part.lossyScale.y, Is.EqualTo(1.08f).Within(0.001f),
                        "Pillar connector cubes must not protrude through the upper deck.");

            float Nearest(Vector3 point, Vector3 direction)
            {
                Ray ray = new Ray(root.transform.position + root.transform.rotation * point, root.transform.rotation * direction);
                float nearest = float.PositiveInfinity;
                foreach (Collider part in parts)
                    if (part.Raycast(ray, out RaycastHit hit, 4f)) nearest = Mathf.Min(nearest, hit.distance);
                return nearest;
            }
        }
        finally { Random.state = state; }
    }

    [Test]
    public void SequentialCutsPreserveEarlierBoundariesAndClosedVolume()
    {
        root = new GameObject("Sequential cut test") { hideFlags = HideFlags.HideAndDontSave };
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform, false);
        Vector3 dimensions = new Vector3(4f, 2f, 3f);
        target.transform.localScale = dimensions;
        var planes = new System.Collections.Generic.List<Plane> {
            new Plane(Vector3.right, 0f),
            new Plane(Vector3.up, 0f),
            new Plane(new Vector3(-1f, 0f, 1f).normalized, -0.5f)
        };
        foreach (Plane plane in planes)
            ScrapMetalMesh.Clip(root.transform.GetChild(0),
                new System.Collections.Generic.List<Plane> { plane });
        Assert.That(root.transform.childCount, Is.EqualTo(1));
        Mesh result = root.GetComponentInChildren<MeshFilter>().sharedMesh;
        Vector3[] vertices = result.vertices;
        int[] triangles = result.triangles;
        var edges = new System.Collections.Generic.Dictionary<(Vector3, Vector3), int>();
        double volume = 0d;
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = Vector3.Scale(vertices[i], dimensions);
            foreach (Plane plane in planes)
                Assert.That(plane.GetDistanceToPoint(vertices[i]), Is.LessThanOrEqualTo(0.00002f),
                    "A later cut must not restore material beyond an earlier boundary.");
        }
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
            Assert.That(Vector3.Cross(b - a, c - a).sqrMagnitude, Is.GreaterThan(0.00000001f));
            volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6d;
            Edge(a, b);
            Edge(b, c);
            Edge(c, a);
        }
        Assert.That(volume, Is.EqualTo(1d + System.Math.Sqrt(2d)).Within(0.0001d));
        foreach (var edge in edges)
            Assert.That(edge.Value, Is.EqualTo(2), $"Unclosed mesh edge {edge.Key}.");

        void Edge(Vector3 a, Vector3 b)
        {
            // Welding avoids treating the deliberate per-face normal/UV splits as holes.
            a = Vector3Int.RoundToInt(a * 10000f);
            b = Vector3Int.RoundToInt(b * 10000f);
            if (a.x > b.x || a.x == b.x && (a.y > b.y || a.y == b.y && a.z > b.z))
                (a, b) = (b, a);
            var key = (a, b);
            edges.TryGetValue(key, out int count);
            edges[key] = count + 1;
        }
    }

    [Test]
    public void ApplyingMetalToAClippedPartDoesNotReplaceItsGeometry()
    {
        root = new GameObject("Clipped metal test") { hideFlags = HideFlags.HideAndDontSave };
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform, false);
        ScrapMetalMesh.Clip(target.transform, new System.Collections.Generic.List<Plane> {
            new Plane(Vector3.right, 0f)
        });
        Transform part = root.transform.GetChild(0);
        Mesh clipped = part.GetComponent<MeshFilter>().sharedMesh;
        ScrapMetalMesh.Apply(part);
        Assert.That(part.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(clipped));
        foreach (Vector3 vertex in clipped.vertices)
            Assert.That(vertex.x, Is.LessThanOrEqualTo(0.00001f));
    }

    [Test]
    public void RepeatedCutsCannotRestoreACompletelyRemovedVolume()
    {
        root = new GameObject("Removed volume test") { hideFlags = HideFlags.HideAndDontSave };
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform, false);
        ScrapMetalMesh.Clip(target.transform, new System.Collections.Generic.List<Plane> {
            new Plane(Vector3.right, 0.2f)
        });
        ScrapMetalMesh.Clip(root.transform.GetChild(0), new System.Collections.Generic.List<Plane> {
            new Plane(Vector3.left, 0.2f)
        });
        Assert.That(root.transform.childCount, Is.Zero);
    }

    [Test]
    public void AlmostParallelCutsDoNotExtrapolateVerticesPastTheirEdges()
    {
        root = new GameObject("Almost parallel cut test") { hideFlags = HideFlags.HideAndDontSave };
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform, false);
        var planes = new System.Collections.Generic.List<Plane> {
            new Plane(Vector3.right, 0f),
            new Plane(new Vector3(1f, 0f, 0.00001f).normalized, 0.000008f)
        };
        ScrapMetalMesh.Clip(target.transform, planes);
        Assert.That(root.transform.childCount, Is.EqualTo(1));
        foreach (Vector3 vertex in root.GetComponentInChildren<MeshFilter>().sharedMesh.vertices)
        {
            Assert.That(Mathf.Abs(vertex.x), Is.LessThanOrEqualTo(0.50002f));
            Assert.That(Mathf.Abs(vertex.y), Is.LessThanOrEqualTo(0.50002f));
            Assert.That(Mathf.Abs(vertex.z), Is.LessThanOrEqualTo(0.50002f));
            foreach (Plane plane in planes)
                Assert.That(plane.GetDistanceToPoint(vertex), Is.LessThanOrEqualTo(0.00002f));
        }
    }

    [Test]
    public void CoplanarCutsDoNotLeaveGhostPanels()
    {
        root = new GameObject("Coplanar cut test") { hideFlags = HideFlags.HideAndDontSave };
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
        target.transform.SetParent(root.transform, false);
        ScrapMetalMesh.Clip(target.transform, new System.Collections.Generic.List<Plane> {
            new Plane(Vector3.right, 0f), new Plane(Vector3.left, 0f)
        });
        Assert.That(root.transform.childCount, Is.Zero);
    }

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
        Assert.That(frames, Is.GreaterThan(0));
        Vector3 cellCenter = shapeName == "Block" ? new Vector3(-6f, -6f, -6f) :
            shapeName == "Rectangular" ? new Vector3(-18f, -6f, -6f) :
            shapeName == "LShape" ? new Vector3(-12f, -6f, -12f) : new Vector3(-12f, -6f, 0f);
        foreach (BoxCollider collider in structure.GetComponentsInChildren<BoxCollider>())
        {
            Vector3 partPoint = collider.transform.InverseTransformPoint(root.transform.position + cellCenter);
            bool contains = Mathf.Abs(partPoint.x) < 0.5f && Mathf.Abs(partPoint.y) < 0.5f && Mathf.Abs(partPoint.z) < 0.5f;
            Assert.That(contains, Is.False, "Hallway cell centers must remain traversable.");
        }
    }

    private Vector3Int CreateInteriorTestAssembly(string shapeName, float cellSize, bool complete)
    {
        root = new GameObject("Interior layout test") { hideFlags = HideFlags.HideAndDontSave };
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(type, shapeName);
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner).GetMethod("AssemblyGridSize", flags)
            .Invoke(null, new[] { shape });
        root.transform.localScale = (Vector3)grid * cellSize;
        root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        object partitions = typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", flags)
            .Invoke(null, new object[] { root.transform, material, shape });
        interiorPartitions = (System.Collections.IDictionary)partitions;
        if (complete)
        {
            typeof(FallingScrapSpawner).GetMethod("CreateAssemblyBevels", flags)
                .Invoke(null, new object[] { root.transform, material, shape });
            typeof(FallingScrapSpawner).GetMethod("CreateAssemblyInteriorBevels", flags)
                .Invoke(null, new object[] { root.transform, material, shape, partitions });
            typeof(FallingScrapSpawner).GetMethod("CreateAssemblyEntrances", flags)
                .Invoke(null, new object[] { root.transform, material, shape });
        }
        foreach (Collider collider in root.GetComponentsInChildren<Collider>()) collider.enabled = true;
        Physics.SyncTransforms();
        return grid;
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Rectangular", 12f)]
    [TestCase("LongRectangular", 12f)]
    [TestCase("Block", 24f)]
    [TestCase("LShape", 24f)]
    [TestCase("Cross", 24f)]
    [TestCase("Rectangular", 24f)]
    [TestCase("LongRectangular", 24f)]
    public void InteriorSlantsAndFloorPanelsStayInsideTheirRoomsAndWalls(string shapeName, float cellSize)
    {
        Random.State state = Random.state;
        try
        {
            Random.InitState(173);
            CreateInteriorTestAssembly(shapeName, cellSize, true);
            var shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
            object shape = System.Enum.Parse(shapeType, shapeName);
            MethodInfo occupied = typeof(FallingScrapSpawner).GetMethod("AssemblyHasCell", BindingFlags.Static | BindingFlags.NonPublic);
            Transform structure = root.transform.Find("Ship assembly");
            Transform corners = structure.Find("Interior corner segments");
            Assert.That(corners.childCount, Is.GreaterThan(0));
            bool inner = false, outer = false;
            foreach (Transform segment in corners)
            {
                Assert.That(segment.childCount, Is.GreaterThan(0));
                inner |= segment.name == "Interior inner corner segment";
                outer |= segment.name == "Interior outer corner segment";
            }
            Assert.That(inner, Is.True);
            if (shapeName == "LShape" || shapeName == "Cross") Assert.That(outer, Is.True);
            foreach (MeshFilter panel in InteriorMeshes())
            {
                Bounds bounds = PhysicalBounds(panel.transform);
                Vector3Int cell = Vector3Int.FloorToInt((bounds.center + root.transform.localScale * 0.5f) / cellSize);
                Vector3 center = ((Vector3)cell + Vector3.one * 0.5f) * cellSize - root.transform.localScale * 0.5f;
                if (!(bool)occupied.Invoke(null, new object[] { shape, cell }))
                {
                    Assert.That(panel.transform.parent.parent.name, Is.EqualTo("Interior outer corner segment"));
                    bool reentrant = false;
                    foreach (int dx in new[] { -1, 1 })
                    foreach (int dz in new[] { -1, 1 })
                    {
                        if (!(bool)occupied.Invoke(null, new object[] { shape, cell - new Vector3Int(dx, 0, 0) }) ||
                            !(bool)occupied.Invoke(null, new object[] { shape, cell - new Vector3Int(0, 0, dz) }) ||
                            !(bool)occupied.Invoke(null, new object[] { shape, cell - new Vector3Int(dx, 0, dz) })) continue;
                        reentrant = true;
                        Vector3 corner = center - new Vector3(dx * (cellSize + 1.08f) * 0.5f, 0f,
                            dz * (cellSize + 1.08f) * 0.5f);
                        Vector3 normal = new Vector3(dx, 0f, dz).normalized;
                        float limit = Vector3.Dot(normal, corner) + cellSize * 0.25f / Mathf.Sqrt(2f) - 0.54f;
                        foreach (Vector3 point in PhysicalVertices(panel))
                            Assert.That(Vector3.Dot(normal, point), Is.LessThanOrEqualTo(limit + 0.001f),
                                "Re-entrant corner pieces must remain inside the chamfered hull.");
                    }
                    Assert.That(reentrant, Is.True);
                    continue;
                }
                foreach (Vector3 point in PhysicalVertices(panel))
                foreach (int axis in new[] { 0, 2 })
                foreach (int direction in new[] { -1, 1 })
                {
                    Vector3Int neighbor = cell;
                    neighbor[axis] += direction;
                    var key = (direction > 0 ? cell : neighbor, axis);
                    bool internalWall = interiorPartitions.Contains(key);
                    bool open = internalWall && interiorPartitions[key].ToString() == "Open";
                    float inset = open ? 0f : 1.08f * (0.35f + (internalWall ? 0f : 1f)) * 0.5f;
                    float wall = center[axis] + direction * (cellSize * 0.5f - inset);
                    Assert.That(direction * (point[axis] - wall), Is.LessThanOrEqualTo(0.001f),
                        $"{panel.transform.parent.parent.name} protrudes through a wall or into the next room at {point}; " +
                        $"cell {cell}, bounds {bounds.min:F6} to {bounds.max:F6}.");
                }
            }
            foreach (Transform part in structure)
            {
                if (part.name != "Deck" && part.name != "Panel") continue;
                Bounds bounds = PhysicalBounds(part);
                if (bounds.size.y > 0.4f) continue;
                float lower = -root.transform.localScale.y * 0.5f + 1.08f;
                if (Mathf.Abs(bounds.max.y - lower) > 0.001f && Mathf.Abs(bounds.max.y - 0.54f) > 0.001f) continue;
                foreach (int axis in new[] { 0, 2 })
                {
                    float center = Mathf.Floor((bounds.center[axis] + root.transform.localScale[axis] * 0.5f) / cellSize) *
                        cellSize - root.transform.localScale[axis] * 0.5f;
                    Assert.That(bounds.min[axis], Is.GreaterThanOrEqualTo(center + 0.54f - 0.001f));
                    Assert.That(bounds.max[axis], Is.LessThanOrEqualTo(center + cellSize - 0.54f + 0.001f),
                        "Floor panels must meet, not overlap, the shared floor frames.");
                }
            }
        }
        finally { Random.state = state; }
    }

    [TestCase("LShape")]
    [TestCase("LongRectangular")]
    public void AdjacentInteriorSlantsMeetWithoutIntersecting(string shapeName)
    {
        Random.State state = Random.state;
        try
        {
            Random.InitState(173);
            CreateInteriorTestAssembly(shapeName, 12f, true);
            var pieces = new System.Collections.Generic.List<(MeshFilter mesh, Vector3[] vertices, Plane[] planes, Bounds bounds)>();
            MethodInfo getPlanes = typeof(FallingScrapSpawner).GetMethod("AssemblyPartPlanes", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (MeshFilter mesh in InteriorMeshes())
                pieces.Add((mesh, PhysicalVertices(mesh),
                    ((System.Collections.Generic.List<Plane>)getPlanes.Invoke(null,
                        new object[] { mesh, root.transform.Find("Ship assembly") })).ToArray(), PhysicalBounds(mesh.transform)));
            for (int a = 0; a < pieces.Count; a++)
            for (int b = a + 1; b < pieces.Count; b++)
            {
                var first = pieces[a];
                var second = pieces[b];
                if (first.mesh.transform.parent == second.mesh.transform.parent) continue;
                Vector3 overlap = Vector3.Min(first.bounds.max, second.bounds.max) -
                    Vector3.Max(first.bounds.min, second.bounds.min);
                if (overlap.x <= 0.001f || overlap.y <= 0.001f || overlap.z <= 0.001f) continue;
                Assert.That(Separated(first.planes, second.vertices) || Separated(second.planes, first.vertices), Is.True,
                    $"Intersecting slants: {first.mesh.transform.parent.parent.name} at {first.bounds.center} and " +
                    $"{second.mesh.transform.parent.parent.name} at {second.bounds.center}.");
            }
        }
        finally { Random.state = state; }

        bool Separated(Plane[] planes, Vector3[] vertices)
        {
            foreach (Plane plane in planes)
            {
                float nearest = float.PositiveInfinity;
                foreach (Vector3 vertex in vertices) nearest = Mathf.Min(nearest, plane.GetDistanceToPoint(vertex));
                if (nearest >= -0.001f) return true;
            }
            return false;
        }
    }

    [TestCase("Block")]
    [TestCase("LongRectangular")]
    public void MergedRoomsGetOuterCornerSegmentsAroundInternalWallJunctions(string shapeName)
    {
        Random.State state = Random.state;
        try
        {
            for (int seed = 0; seed < 64; seed++)
            {
                Random.InitState(seed);
                CreateInteriorTestAssembly(shapeName, 12f, false);
                var cells = new System.Collections.Generic.HashSet<Vector3Int>();
                foreach (object entry in interiorPartitions.Keys)
                {
                    var key = (System.ValueTuple<Vector3Int, int>)entry;
                    cells.Add(key.Item1);
                    Vector3Int neighbor = key.Item1;
                    neighbor[key.Item2]++;
                    cells.Add(neighbor);
                }
                bool wrap = false;
                foreach (Vector3Int cell in cells)
                foreach (int dx in new[] { -1, 1 })
                foreach (int dz in new[] { -1, 1 })
                {
                    Vector3Int across = cell + new Vector3Int(dx, 0, dz);
                    string x = Partition(cell, 0, dx), z = Partition(cell, 2, dz);
                    wrap |= x != null && x != "Open" && z != null && z != "Open" &&
                        Partition(across, 0, -dx) == "Open" && Partition(across, 2, -dz) == "Open";
                }
                if (wrap)
                {
                    var shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
                    object shape = System.Enum.Parse(shapeType, shapeName);
                    const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
                    typeof(FallingScrapSpawner).GetMethod("CreateAssemblyBevels", flags)
                        .Invoke(null, new object[] { root.transform, material, shape });
                    typeof(FallingScrapSpawner).GetMethod("CreateAssemblyInteriorBevels", flags)
                        .Invoke(null, new object[] { root.transform, material, shape, interiorPartitions });
                    int outer = 0;
                    foreach (Transform segment in root.transform.Find("Ship assembly/Interior corner segments"))
                        if (segment.name == "Interior outer corner segment")
                        {
                            Assert.That(segment.GetComponentsInChildren<MeshFilter>().Length, Is.GreaterThan(0));
                            outer++;
                        }
                    Assert.That(outer, Is.GreaterThan(0), "Merged rooms must wrap their slants around internal wall corners.");
                    return;
                }
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(material);
            }
            Assert.Fail("No open room wrap was generated in the deterministic layout samples.");
        }
        finally { Random.state = state; }

        string Partition(Vector3Int cell, int axis, int direction)
        {
            Vector3Int neighbor = cell;
            neighbor[axis] += direction;
            var key = (direction > 0 ? cell : neighbor, axis);
            return interiorPartitions.Contains(key) ? interiorPartitions[key].ToString() : null;
        }
    }

    private MeshFilter[] InteriorMeshes()
    {
        var meshes = new System.Collections.Generic.List<MeshFilter>();
        foreach (string name in new[] { "Interior bevels", "Interior corner segments" })
            meshes.AddRange(root.transform.Find("Ship assembly/" + name).GetComponentsInChildren<MeshFilter>());
        return meshes.ToArray();
    }

    private Vector3[] PhysicalVertices(MeshFilter mesh)
    {
        Vector3[] vertices = mesh.sharedMesh.vertices;
        for (int vertex = 0; vertex < vertices.Length; vertex++)
            vertices[vertex] = Vector3.Scale(root.transform.InverseTransformPoint(mesh.transform.TransformPoint(vertices[vertex])),
                root.transform.localScale);
        return vertices;
    }

    private Bounds PhysicalBounds(Transform part) => (Bounds)typeof(FallingScrapSpawner)
        .GetMethod("AssemblyPartBounds", BindingFlags.Static | BindingFlags.NonPublic)
        .Invoke(null, new object[] { part, root.transform.Find("Ship assembly") });

    [TestCase("Block", 173)]
    [TestCase("LShape", 173)]
    [TestCase("Cross", 173)]
    [TestCase("Rectangular", 173)]
    [TestCase("LongRectangular", 173)]
    [TestCase("Block", 894)]
    [TestCase("LShape", 894)]
    [TestCase("Cross", 894)]
    [TestCase("Rectangular", 894)]
    [TestCase("LongRectangular", 894)]
    public void InteriorWallsDoorsAndOpenSegmentsKeepEveryRoomAccessible(string shapeName, int seed)
    {
        Random.State state = Random.state;
        try
        {
            Random.InitState(seed);
            Vector3Int grid = CreateInteriorTestAssembly(shapeName, 12f, false);
            var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
            object shape = System.Enum.Parse(type, shapeName);
            MethodInfo occupied = typeof(FallingScrapSpawner).GetMethod("AssemblyHasCell", BindingFlags.Static | BindingFlags.NonPublic);
            var passages = new System.Collections.Generic.Dictionary<Vector3Int, System.Collections.Generic.List<Vector3Int>>();
            for (int x = 0; x < grid.x; x++)
            for (int y = 0; y < grid.y; y++)
            for (int z = 0; z < grid.z; z++)
            {
                Vector3Int cell = new Vector3Int(x, y, z);
                if ((bool)occupied.Invoke(null, new object[] { shape, cell }))
                    passages.Add(cell, new System.Collections.Generic.List<Vector3Int>());
            }
            Collider[] parts = root.GetComponentsInChildren<Collider>();
            int doors = 0, open = 0, walls = 0;
            foreach (Vector3Int cell in passages.Keys)
            foreach (int axis in new[] { 0, 2 })
            {
                Vector3Int neighbor = cell;
                neighbor[axis]++;
                if (!passages.ContainsKey(neighbor)) continue;
                Vector3 center = ((Vector3)cell + Vector3.one * 0.5f) * 12f - root.transform.localScale * 0.5f;
                center[axis] += 6f;
                Vector3 normal = Vector3.zero;
                normal[axis] = 1f;
                int tangent = axis == 0 ? 2 : 0;
                bool Blocked(float side)
                {
                    Vector3 point = center;
                    point[tangent] += side;
                    Ray ray = new Ray(root.transform.position + root.transform.rotation * (point - normal * 2f),
                        root.transform.rotation * normal);
                    foreach (Collider part in parts)
                        if (part.Raycast(ray, out _, 4f)) return true;
                    return false;
                }
                if (Blocked(0f)) { walls++; continue; }
                passages[cell].Add(neighbor);
                passages[neighbor].Add(cell);
                if (Blocked(3.6f)) doors++;
                else
                {
                    Assert.That(Blocked(-3.6f), Is.False, "An extended segment must be open across its width.");
                    open++;
                }
            }
            Assert.That(doors, Is.GreaterThan(0));
            Assert.That(open, Is.GreaterThan(0));
            if (shapeName == "Block" || shapeName == "Rectangular" || shapeName == "LongRectangular")
                Assert.That(walls, Is.GreaterThan(0));
            for (int level = 0; level < grid.y; level++)
            {
                Vector3Int first = Vector3Int.zero;
                int rooms = 0;
                foreach (Vector3Int cell in passages.Keys)
                    if (cell.y == level) { first = cell; rooms++; }
                var reached = new System.Collections.Generic.HashSet<Vector3Int> { first };
                var queue = new System.Collections.Generic.Queue<Vector3Int>();
                queue.Enqueue(first);
                while (queue.Count > 0)
                    foreach (Vector3Int next in passages[queue.Dequeue()])
                        if (reached.Add(next)) queue.Enqueue(next);
                Assert.That(reached.Count, Is.EqualTo(rooms), "Solid walls must not seal off any room.");
            }
        }
        finally { Random.state = state; }
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Rectangular", 12f)]
    [TestCase("LongRectangular", 12f)]
    [TestCase("Block", 24f)]
    [TestCase("LShape", 24f)]
    [TestCase("Cross", 24f)]
    [TestCase("Rectangular", 24f)]
    [TestCase("LongRectangular", 24f)]
    public void EntranceFloorsMeetTheHullAndSurroundingFloorWithoutGaps(string shapeName, float cellSize)
    {
        CreateInteriorTestAssembly(shapeName, cellSize, true);
        Collider[] parts = root.GetComponentsInChildren<Collider>();
        foreach (Transform threshold in root.transform.Find("Ship assembly/Entrances"))
        {
            Vector3 center = Vector3.Scale(root.transform.InverseTransformPoint(threshold.position), root.transform.localScale);
            Vector3 forward = Quaternion.Inverse(root.transform.rotation) * threshold.forward;
            int axis = Mathf.Abs(forward.x) > 0.9f ? 0 : 2;
            int tangent = axis == 0 ? 2 : 0;
            float depth = cellSize * 0.25f + 0.54f;
            float width = cellSize * 0.36f;
            float floor = center.y + 0.54f;
            foreach (MeshFilter panel in threshold.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 vertex in panel.sharedMesh.vertices)
                {
                    Vector3 local = threshold.InverseTransformPoint(panel.transform.TransformPoint(vertex));
                    Assert.That(Mathf.Abs(local.x), Is.LessThanOrEqualTo(width * 0.5f + 0.001f));
                    Assert.That(Mathf.Abs(local.z), Is.LessThanOrEqualTo(depth * 0.5f + 0.001f),
                        "Threshold corners must not project beyond the flush hull edge.");
                }
            int direction = 0;
            foreach (int sign in new[] { -1, 1 })
            {
                float edge = center[axis] + sign * depth * 0.5f;
                float boundary = (edge + root.transform.localScale[axis] * 0.5f) / cellSize;
                if (Mathf.Abs(boundary - Mathf.Round(boundary)) < 0.0001f) direction = sign;
            }
            Assert.That(direction, Is.Not.Zero, "The outer threshold edge must be flush with its hull wall.");
            foreach (float distance in new[] { 0.1f, 1.5f, depth - 0.1f, depth + 0.5f })
            foreach (float side in new[] { -0.49f, 0f, 0.49f })
                CheckFloor(distance, side, true);
            foreach (float side in new[] { -0.55f, 0.55f })
                CheckFloor(1.5f, side, false);

            void CheckFloor(float distance, float side, bool flush)
            {
                Vector3 point = center;
                point[axis] += direction * (depth * 0.5f - distance);
                point[tangent] += width * side;
                point.y = floor + cellSize * 0.4f;
                Ray ray = new Ray(root.transform.position + root.transform.rotation * point, -root.transform.up);
                float nearest = float.PositiveInfinity;
                foreach (Collider part in parts)
                    if (part.Raycast(ray, out RaycastHit hit, cellSize * 0.5f + 1f))
                        nearest = Mathf.Min(nearest, hit.distance);
                if (float.IsPositiveInfinity(nearest) && distance > depth && side == 0f)
                {
                    // PhysX can miss both triangles at an exact rotated tile seam.
                    // Require coverage on both sides within sub-millimetre precision.
                    foreach (int sign in new[] { -1, 1 })
                    {
                        Vector3 beside = point;
                        beside[tangent] += sign * 0.0001f;
                        Ray seamRay = new Ray(root.transform.position + root.transform.rotation * beside, -root.transform.up);
                        float seamHit = float.PositiveInfinity;
                        foreach (Collider part in parts)
                            if (part.Raycast(seamRay, out RaycastHit hit, cellSize * 0.5f + 1f))
                                seamHit = Mathf.Min(seamHit, hit.distance);
                        Assert.That(seamHit, Is.Not.EqualTo(float.PositiveInfinity), $"Missing floor beside tile seam at {beside}.");
                        nearest = Mathf.Min(nearest, seamHit);
                    }
                }
                Assert.That(nearest, Is.Not.EqualTo(float.PositiveInfinity),
                    $"Missing entrance floor at {point}, side {side}.");
                if (flush && distance < depth)
                {
                    Assert.That(nearest, Is.EqualTo(cellSize * 0.4f).Within(0.002f),
                        "The entrance surface must stay level with the room floor.");
                    foreach (Collider part in parts)
                        if (!part.transform.IsChildOf(threshold) &&
                            part.Raycast(ray, out RaycastHit hit, cellSize * 0.5f + 1f))
                            Assert.That(Mathf.Abs(hit.distance - nearest), Is.GreaterThan(0.002f),
                                "The threshold must replace, not overlap, the original floor surface.");
                }
            }
        }
    }

    [Test]
    public void WorkshopAccessRampMeetsTheOutsideEntranceSurface()
    {
        CreateInteriorTestAssembly("Block", 12f, true);
        root.transform.SetPositionAndRotation(new Vector3(0f, 12f, 20f), Quaternion.identity);
        GameObject display = new GameObject("Access ramp alignment test");
        try
        {
            var scene = display.AddComponent<ScrapTestScene>();
            typeof(ScrapTestScene).GetField("metal", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(scene, material);
            var scrap = root.AddComponent<FallingScrap>();
            typeof(ScrapTestScene).GetMethod("CreateEntranceAccessRamp", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(scene, new object[] { scrap, display.transform });
            Transform ramp = display.transform.Find("Walk-in access ramp");
            Vector3 top = ramp.TransformPoint(new Vector3(0f, 0.5f, 0.5f));
            Vector3 bottom = ramp.TransformPoint(new Vector3(0f, 0.5f, -0.5f));
            Assert.That(top.z, Is.EqualTo(8f).Within(0.001f));
            Assert.That(top.y, Is.EqualTo(1.08f).Within(0.001f));
            Assert.That(bottom.y, Is.EqualTo(0f).Within(0.001f));
        }
        finally
        {
            typeof(ScrapTestScene).GetField("metal", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(display.GetComponent<ScrapTestScene>(), null);
            Object.DestroyImmediate(display);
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
    [TestCase("LongRectangular", 12f)]
    public void SlantedTilesConnectBothDecksWithClearHeadroom(string shapeName, float cellSize)
    {
        root = new GameObject("Framed ramp test") { hideFlags = HideFlags.HideAndDontSave };
        var shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, shapeName);
        Vector3 grid = shapeName == "Block" ? Vector3.one * 2f :
            shapeName == "LongRectangular" ? new Vector3(8f, 2f, 2f) :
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
                Assert.That(Mathf.Min(part.localScale.x, part.localScale.y, part.localScale.z), Is.GreaterThan(0f));
            }
            float rise = cellSize - 0.54f;
            int segments = Mathf.CeilToInt(Mathf.Sqrt(cellSize * cellSize * 1.4f * 1.4f + rise * rise) / 6f);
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
            float thickness = tile.Find("Frame").localScale.y;
            return tile.TransformPoint(new Vector3(0f, thickness * 0.5f, direction * length * 0.5f));
        }
        Vector3 low = SurfaceEnd(ramp, -1);
        Vector3 high = SurfaceEnd(ramp, 1);
        Assert.That(Vector3.Distance(high, SurfaceEnd(landing, -1)), Is.LessThan(0.001f));
        Assert.That(Vector3.Dot(high - low, root.transform.up), Is.EqualTo(cellSize - 0.54f).Within(0.001f));
        Assert.That(root.transform.InverseTransformPoint(low).y * root.transform.localScale.y,
            Is.EqualTo(-cellSize + 1.08f).Within(0.001f));
        Assert.That(root.transform.InverseTransformPoint(high).y * root.transform.localScale.y,
            Is.EqualTo(0.54f).Within(0.001f));
        foreach (Collider part in root.GetComponentsInChildren<Collider>()) part.enabled = true;
        Physics.SyncTransforms();
        for (int step = 1; step < 30; step++)
        {
            Vector3 surface = Vector3.Lerp(low, high, step / 30f);
            foreach (Collider part in root.GetComponentsInChildren<Collider>())
            {
                if (part.transform.IsChildOf(section)) continue;
                foreach (float headHeight in new[] { 0.3f, 1.2f, 2.4f })
                {
                    Vector3 point = surface + root.transform.up * headHeight;
                    Assert.That(Vector3.Distance(part.ClosestPoint(point), point), Is.GreaterThan(0.001f),
                        $"The ramp route is obstructed by {part.name} at step {step}.");
                }
            }
        }
        Vector3 landingEnd = SurfaceEnd(landing, 1);
        Vector3 exit = landingEnd + root.transform.right * 0.15f + root.transform.up * 0.2f;
        Ray exitRay = new Ray(exit, -root.transform.up);
        bool joinsDeck = false;
        foreach (Collider part in root.GetComponentsInChildren<Collider>())
            if (part.name == "Deck" && part.Raycast(exitRay, out _, 0.4f)) joinsDeck = true;
        Assert.That(joinsDeck, Is.True, "The landing must connect to surviving upper-deck flooring.");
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

    [TestCase(FallingScrap.ScrapSize.ShipAssembly, 0f)]
    [TestCase(FallingScrap.ScrapSize.ShipAssembly, 1f)]
    [TestCase(FallingScrap.ScrapSize.ShipWreck, 0f)]
    [TestCase(FallingScrap.ScrapSize.ShipWreck, 1f)]
    public void GeneratedScrapHasInteriorCornerPanelsAndEntrancesOnBothDecks(
        FallingScrap.ScrapSize size, float rampChance)
    {
        root = new GameObject("Traversable scrap test") { hideFlags = HideFlags.HideAndDontSave };
        material = new Material(Shader.Find("Hidden/Internal-Colored"));
        FallingScrapSpawner spawner = root.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        typeof(FallingScrapSpawner).GetField("rampTileChance", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(spawner, rampChance);
        Random.State state = Random.state;
        try
        {
            Random.InitState(1764);
            FallingScrap piece = spawner.CreateDisplayPiece(size, Vector3.zero, material);
            Transform structure = piece.transform.Find("Ship assembly");
            Assert.That(structure.Find("Ramp section") != null, Is.EqualTo(rampChance == 1f));
            if (size == FallingScrap.ScrapSize.ShipWreck)
            {
                Assert.That(piece.transform.localScale.x / piece.transform.localScale.z, Is.EqualTo(4f));
                Assert.That(piece.transform.localScale.y, Is.EqualTo(24f));
                Assert.That(piece.transform.localScale.z, Is.EqualTo(24f));
                foreach (BoxCollider cell in piece.GetComponents<BoxCollider>())
                    if (cell.enabled) Assert.That(cell.size.y * piece.transform.localScale.y, Is.EqualTo(12f));
            }
            Transform bevels = structure.Find("Interior bevels");
            Assert.That(bevels.childCount, Is.GreaterThan(0));
            foreach (Transform tile in bevels)
            {
                Assert.That(Vector3.Angle(tile.up, piece.transform.up), Is.EqualTo(45f).Within(0.001f)
                    .Or.EqualTo(135f).Within(0.001f));
                foreach (MeshFilter part in tile.GetComponentsInChildren<MeshFilter>())
                    Assert.That(Mathf.Min(part.transform.lossyScale.x, part.transform.lossyScale.y,
                        part.transform.lossyScale.z), Is.GreaterThan(0f));
            }
            Transform entrances = structure.Find("Entrances");
            int lower = 0, upper = 0;
            Physics.SyncTransforms();
            foreach (Transform threshold in entrances)
            {
                if (piece.transform.InverseTransformPoint(threshold.position).y < 0f) lower++;
                else upper++;
                Ray ray = new Ray(threshold.position + threshold.up * 2f - threshold.forward * 4f,
                    threshold.forward);
                foreach (Collider part in structure.GetComponentsInChildren<Collider>())
                    Assert.That(part.Raycast(ray, out _, 8f), Is.False,
                        $"An entrance is blocked by {part.transform.parent.name}/{part.name}.");
            }
            Assert.That(lower, Is.GreaterThanOrEqualTo(2));
            Assert.That(upper, Is.GreaterThanOrEqualTo(2));
        }
        finally { Random.state = state; }
    }

    [Test]
    public void RampOpeningPreservesTheUpperDeckCornerCuts()
    {
        EveryExteriorTurnHasAFramed45DegreeBevel("Block", 12f);
        var type = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        typeof(FallingScrapSpawner).GetMethod("CreateAssemblyRamp", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { root.transform, material, System.Enum.Parse(type, "Block") });
        foreach (Transform part in root.transform.Find("Ship assembly"))
        {
            if (part.name != "Deck") continue;
            foreach (Vector3 vertex in part.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                Vector3 point = Vector3.Scale(root.transform.InverseTransformPoint(part.TransformPoint(vertex)),
                    root.transform.localScale);
                Assert.That(point.x - point.z, Is.LessThanOrEqualTo(24f - 1.08f - 3f + 0.001f),
                    "Carving a ramp must not refill an existing 45-degree corner.");
            }
        }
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
                bool hasInteriorPanel = false;
                foreach (Transform tile in piece.transform.Find("Ship assembly/Interior bevels"))
                foreach (Transform part in tile)
                    if (part.name == "Panel") hasInteriorPanel = true;
                Assert.That(hasInteriorPanel, Is.True, "Initial damage must retain some interior corner panels.");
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
        Assert.That(frames, Is.GreaterThan(0));
        float expectedArea = 24f * Mathf.Pow(roomSize - 1.08f, 2f);
        Assert.That(plateArea, Is.EqualTo(expectedArea).Within(0.1f),
            "Adjacent plates must fill the space between perimeter frames without seam-sized gaps.");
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
    public void RectangularAssemblyProvidesMoreWalkableDeckAreaAndFlushCubeJunctions()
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
                Assert.That(size.y, Is.EqualTo(12f * 0.09f).Within(0.001f));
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
