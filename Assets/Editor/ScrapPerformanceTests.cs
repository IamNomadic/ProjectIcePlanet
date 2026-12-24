using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

public class ScrapPerformanceTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private static readonly Vector3 Origin = new Vector3(300000f, 1000f, 300000f);
    public static double LastCollisionBatchMilliseconds;
    private delegate int OverlapQuery(Vector3 center, Vector3 extents, Quaternion rotation, ref Collider[] buffer, int layers);
    private delegate int CastQuery(Vector3 center, Vector3 extents, Quaternion rotation, float distance, ref RaycastHit[] buffer);

    private GameObject MakeCube(Vector3 offset, Vector3 scale)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.hideFlags = HideFlags.HideAndDontSave;
        obj.transform.position = Origin + offset;
        obj.transform.localScale = scale;
        objects.Add(obj);
        return obj;
    }

    private static Action Tick(FallingScrap scrap) => (Action)Delegate.CreateDelegate(typeof(Action), scrap,
        typeof(FallingScrap).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic));

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject obj in objects) if (obj != null) Object.DestroyImmediate(obj);
        objects.Clear();
    }

    [Test]
    [TestCase(FallingScrap.ScrapSize.ShipAssembly)]
    [TestCase(FallingScrap.ScrapSize.ShipWreck)]
    public void AssemblyGenerationKeepsCollidersAndReportsCost(FallingScrap.ScrapSize size)
    {
        GameObject root = new GameObject("Generation benchmark");
        objects.Add(root);
        FallingScrapSpawner generator = root.AddComponent<FallingScrapSpawner>();
        generator.enabled = false;
        Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        UnityEngine.Random.State state = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(173);
            var timer = new System.Diagnostics.Stopwatch();
            timer.Start();
            FallingScrap scrap = generator.CreateDisplayPiece(size, Vector3.zero, material);
            timer.Stop();
            int renderers = 0;
            foreach (MeshRenderer renderer in scrap.GetComponentsInChildren<MeshRenderer>())
                if (renderer.enabled) renderers++;
            int colliders = scrap.GetComponentsInChildren<Collider>().Length;
            TestContext.WriteLine($"{size}: {timer.Elapsed.TotalMilliseconds:F2} ms, " +
                $"{renderers} enabled renderers, {colliders} colliders");
            Assert.That(renderers, Is.GreaterThan(0));
            Assert.That(renderers, Is.LessThan(colliders / 10), "Spatial batches must materially reduce renderer count.");
            Assert.That(colliders, Is.GreaterThan(100));
        }
        finally
        {
            UnityEngine.Random.state = state;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void RenderBatchesTrackDamageAndRestoreDetachedMetal()
    {
        GameObject root = MakeCube(Vector3.up * 100f, Vector3.one);
        GameObject structure = new GameObject("Ship assembly");
        structure.transform.SetParent(root.transform, false);
        GameObject first = null;
        for (int i = 0; i < 3; i++)
        {
            GameObject part = MakeCube(Vector3.zero, Vector3.one);
            part.transform.SetParent(structure.transform, false);
            part.transform.localPosition = Vector3.right * i + Vector3.forward * 0.0137f;
            if (i == 0) first = part;
        }
        FallingScrap scrap = root.AddComponent<FallingScrap>();
        scrap.Initialize(FallingScrap.ScrapSize.ShipAssembly, Vector3.one, 1f, 1);
        typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(scrap, 0f);
        ScrapRenderBatch batch = root.AddComponent<ScrapRenderBatch>();
        batch.Initialize(structure.transform);
        foreach (Renderer renderer in structure.GetComponentsInChildren<Renderer>())
            Assert.That(renderer.enabled, Is.False);
        MethodInfo damage = typeof(FallingScrap).GetMethod("BreakOff", BindingFlags.Instance | BindingFlags.NonPublic);
        damage.Invoke(scrap, new object[] { first.GetComponent<Collider>(), first.transform.position });
        damage.Invoke(scrap, new object[] { first.GetComponent<Collider>(), first.transform.position });
        Assert.That(first.transform.parent, Is.Null);
        Assert.That(first.GetComponent<Renderer>().enabled, Is.True);
        int vertices = 0;
        float minimumZ = float.PositiveInfinity;
        foreach (MeshFilter mesh in root.transform.Find("Scrap render batches").GetComponentsInChildren<MeshFilter>())
        {
            vertices += mesh.sharedMesh.vertexCount;
            foreach (Vector3 vertex in mesh.sharedMesh.vertices) minimumZ = Mathf.Min(minimumZ, vertex.z);
        }
        Assert.That(vertices, Is.EqualTo(48), "Removed geometry must disappear from combined render meshes.");
        Assert.That(minimumZ, Is.EqualTo(-0.4863f).Within(0.000001f),
            "Combining render meshes must preserve local seam precision far from the world origin.");
    }

    [Test]
    public void AssemblyEffectsKeepAConstantParticleBudgetAcrossThirtyTwoRooms()
    {
        GameObject root = new GameObject("Assembly effects budget");
        objects.Add(root);
        var centers = new Vector3[32];
        for (int i = 0; i < centers.Length; i++) centers[i] = Vector3.right * i * 12f;
        Material material = new Material(Resources.Load<Shader>("ScrapParticles"));
        try
        {
            GameObject trail = FallingScrapEffects.CreateAssemblyTrail(root.transform, material, centers, Vector3.one * 6f, 1f);
            objects.Add(trail);
            int capacity = 0;
            float rate = 0f;
            foreach (ParticleSystem system in trail.GetComponentsInChildren<ParticleSystem>())
            {
                capacity += system.main.maxParticles;
                rate += system.emission.rateOverTime.constant;
                Assert.That(system.main.cullingMode, Is.EqualTo(ParticleSystemCullingMode.Pause));
            }
            Assert.That(trail.transform.childCount, Is.EqualTo(32));
            Assert.That(capacity, Is.LessThanOrEqualTo(700));
            Assert.That(rate, Is.LessThanOrEqualTo(210f));
        }
        finally { Object.DestroyImmediate(material); }
    }

    [Test]
    public void OverlapBuffersGrowWithoutDroppingHitsAndReuseTheirCapacity()
    {
        for (int i = 0; i < 65; i++) MakeCube(Vector3.zero, Vector3.one);
        Physics.SyncTransforms();
        var query = (OverlapQuery)Delegate.CreateDelegate(typeof(OverlapQuery),
            typeof(FallingScrap).GetMethod("QueryOverlaps", BindingFlags.Static | BindingFlags.NonPublic));
        Collider[] buffer = new Collider[4];
        Assert.That(query(Origin, Vector3.one * 2f, Quaternion.identity, ref buffer, Physics.AllLayers), Is.EqualTo(65));
        Collider[] grown = buffer;
        Assert.That(query(Origin, Vector3.one * 2f, Quaternion.identity, ref buffer, Physics.AllLayers), Is.EqualTo(65));
        Assert.That(buffer, Is.SameAs(grown));
    }

    [Test]
    public void WarmedCollisionTicksDoNotAllocate()
    {
        GameObject obj = MakeCube(Vector3.up * 100f, Vector3.one);
        FallingScrap scrap = obj.AddComponent<FallingScrap>();
        scrap.Initialize(FallingScrap.ScrapSize.Medium, Vector3.one, 1f, 1);
        Physics.SyncTransforms();
        Action tick = Tick(scrap);
        for (int i = 0; i < 30; i++) tick();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) tick();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void CastBuffersGrowWithoutDroppingHitsAndReuseTheirCapacity()
    {
        for (int i = 0; i < 65; i++) MakeCube(Vector3.zero, Vector3.one);
        Physics.SyncTransforms();
        var query = (CastQuery)Delegate.CreateDelegate(typeof(CastQuery),
            typeof(FallingScrap).GetMethod("QueryCasts", BindingFlags.Static | BindingFlags.NonPublic));
        RaycastHit[] buffer = new RaycastHit[4];
        Assert.That(query(Origin + Vector3.up * 10f, Vector3.one * 2f, Quaternion.identity, 20f, ref buffer), Is.EqualTo(65));
        RaycastHit[] grown = buffer;
        Assert.That(query(Origin + Vector3.up * 10f, Vector3.one * 2f, Quaternion.identity, 20f, ref buffer), Is.EqualTo(65));
        Assert.That(buffer, Is.SameAs(grown));
    }

    [Test]
    public void EightyWarmedFallingPiecesDoNotAllocateDuringCollisionUpdates()
    {
        var ticks = new Action[80];
        for (int i = 0; i < ticks.Length; i++)
        {
            GameObject obj = MakeCube(new Vector3(i * 20f, 100f, 0f), Vector3.one);
            FallingScrap scrap = obj.AddComponent<FallingScrap>();
            scrap.Initialize(FallingScrap.ScrapSize.Medium, Vector3.one, 1f, 1);
            ticks[i] = Tick(scrap);
        }
        Physics.SyncTransforms();
        for (int warmup = 0; warmup < 10; warmup++)
            foreach (Action tick in ticks) tick();
        var timer = new System.Diagnostics.Stopwatch();
        long before = GC.GetAllocatedBytesForCurrentThread();
        timer.Start();
        for (int step = 0; step < 100; step++)
            foreach (Action tick in ticks) tick();
        timer.Stop();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        LastCollisionBatchMilliseconds = timer.Elapsed.TotalMilliseconds / 100d;
        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void BroadPhaseDoesNotTurnMissingPanelsIntoSolidWalls()
    {
        GameObject obj = MakeCube(Vector3.zero, Vector3.one * 10f);
        obj.GetComponent<Renderer>().enabled = false;
        var structure = new GameObject("Ship assembly");
        structure.transform.SetParent(obj.transform, false);
        foreach (float x in new[] { -0.4f, 0.4f })
        {
            GameObject part = MakeCube(Vector3.zero, Vector3.one);
            part.transform.SetParent(structure.transform, false);
            part.transform.localPosition = Vector3.right * x;
            part.transform.localScale = Vector3.one * 0.1f;
        }
        MakeCube(Vector3.zero, Vector3.one * 0.5f);
        FallingScrap scrap = obj.AddComponent<FallingScrap>();
        scrap.Initialize(FallingScrap.ScrapSize.ShipAssembly, Vector3.one * 10f, 1f, 1);
        Physics.SyncTransforms();
        Tick(scrap)();
        Assert.That(obj.transform.position.y, Is.LessThan(Origin.y));
        Assert.That((bool)typeof(FallingScrap).GetField("impacted", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(scrap), Is.False);
    }

    [Test]
    public void WarmedStructuredScrapReusesColliderAndQueryCaches()
    {
        GameObject obj = MakeCube(Vector3.up * 100f, Vector3.one * 10f);
        var structure = new GameObject("Ship assembly");
        structure.transform.SetParent(obj.transform, false);
        for (int i = 0; i < 64; i++)
        {
            GameObject part = MakeCube(Vector3.zero, Vector3.one);
            part.transform.SetParent(structure.transform, false);
            part.transform.localPosition = new Vector3((i % 8 - 3.5f) * 0.1f, 0f, (i / 8 - 3.5f) * 0.1f);
            part.transform.localScale = Vector3.one * 0.05f;
        }
        FallingScrap scrap = obj.AddComponent<FallingScrap>();
        scrap.Initialize(FallingScrap.ScrapSize.ShipAssembly, Vector3.one * 10f, 1f, 1);
        Physics.SyncTransforms();
        Action tick = Tick(scrap);
        for (int i = 0; i < 30; i++) tick();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) tick();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void IdenticalMetalMeshesShareStorageUntilTheirLastOwnerIsDestroyed()
    {
        GameObject first = MakeCube(Vector3.zero, new Vector3(3.123f, 1.987f, 4.345f));
        GameObject second = MakeCube(Vector3.right * 10f, first.transform.localScale);
        ScrapMetalMesh.Apply(first.transform);
        ScrapMetalMesh.Apply(second.transform);
        Mesh mesh = first.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(second.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
        Object.DestroyImmediate(first);
        Assert.That(mesh != null, Is.True);
        Object.DestroyImmediate(second);
        Assert.That(mesh == null, Is.True);
    }

    [Test]
    public void BroadAndPreciseQueriesBothIncludeRaisedJunctions()
    {
        Vector3 dimensions = new Vector3(7f, 7f, 0.63f);
        GameObject obj = MakeCube(Vector3.zero, dimensions);
        Material material = new Material(Shader.Find("Hidden/Internal-Colored"));
        try
        {
            typeof(FallingScrapSpawner).GetMethod("CreateFramedTile", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { obj.transform, "Scrap structure", Vector3.zero,
                    Quaternion.Euler(90f, 0f, 0f), Vector3.one, 0.09f, material });
            FallingScrap scrap = obj.AddComponent<FallingScrap>();
            scrap.Initialize(FallingScrap.ScrapSize.Large, dimensions, 1f, 1);
            GameObject obstacle = MakeCube(new Vector3(3.185f, 3.185f, 0.65f), Vector3.one * 0.02f);
            Physics.SyncTransforms();
            object[] box = { 0, null, obj.transform.position, Quaternion.identity, Vector3.zero, Vector3.zero, Quaternion.identity };
            typeof(FallingScrap).GetMethod("GetCollisionBox", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scrap, box);
            var query = (OverlapQuery)Delegate.CreateDelegate(typeof(OverlapQuery),
                typeof(FallingScrap).GetMethod("QueryOverlaps", BindingFlags.Static | BindingFlags.NonPublic));
            Collider[] buffer = new Collider[4];
            int count = query((Vector3)box[4], (Vector3)box[5], (Quaternion)box[6], ref buffer, Physics.AllLayers);
            Assert.That(Array.IndexOf(buffer, obstacle.GetComponent<Collider>(), 0, count), Is.GreaterThanOrEqualTo(0));
            BoxCollider[] parts = obj.transform.Find("Scrap structure").GetComponentsInChildren<BoxCollider>();
            var overlaps = (Dictionary<Collider, Vector3>)typeof(FallingScrap)
                .GetMethod("FindPartOverlaps", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scrap, new object[] { parts });
            Assert.That(overlaps.ContainsKey(obstacle.GetComponent<Collider>()), Is.True);
        }
        finally { Object.DestroyImmediate(material); }
    }

    [Test]
    public void ReapplyingAnUnchangedMetalMeshDoesNotAllocate()
    {
        GameObject obj = MakeCube(Vector3.zero, new Vector3(3.123f, 1.987f, 4.345f));
        for (int i = 0; i < 10; i++) ScrapMetalMesh.Apply(obj.transform);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) ScrapMetalMesh.Apply(obj.transform);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    [Test]
    public void MeshLeasesRehydrateAfterDomainReloadIncludingDisabledOwners()
    {
        GameObject first = MakeCube(Vector3.zero, new Vector3(3.456f, 2.345f, 4.567f));
        GameObject second = MakeCube(Vector3.right * 10f, first.transform.localScale);
        first.hideFlags = HideFlags.None;
        second.hideFlags = HideFlags.None;
        Assert.That(first.scene.IsValid(), Is.True);
        Assert.That(second.scene.IsValid(), Is.True);
        ScrapMetalMesh.Apply(first.transform);
        ScrapMetalMesh.Apply(second.transform);
        ScrapMetalMesh disabledOwner = first.GetComponent<ScrapMetalMesh>();
        disabledOwner.enabled = false;
        Mesh mesh = second.GetComponent<MeshFilter>().sharedMesh;
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        ((System.Collections.IDictionary)typeof(ScrapMetalMesh).GetField("SharedMeshes", flags).GetValue(null)).Clear();
        ((System.Collections.IDictionary)typeof(ScrapMetalMesh).GetField("MeshLeases", flags).GetValue(null)).Clear();
        typeof(ScrapMetalMesh).GetField("cacheInitialized", flags).SetValue(null, false);
        Object.DestroyImmediate(first);
        Assert.That(mesh != null, Is.True);
        var leases = (System.Collections.IDictionary)typeof(ScrapMetalMesh).GetField("MeshLeases", flags).GetValue(null);
        Assert.That(leases.Count, Is.EqualTo(1), "First destruction must rehydrate the remaining lease.");
        Assert.That(leases[mesh].GetType().GetField("References").GetValue(leases[mesh]),
            Is.EqualTo(1), "Only the surviving owner should retain the mesh.");
        Object.DestroyImmediate(second);
        Assert.That(mesh == null, Is.True);
    }

    [Test]
    public void AnUnchangedSpeedometerDoesNotAllocate()
    {
        var obj = new GameObject("Speedometer test") { hideFlags = HideFlags.HideAndDontSave };
        obj.SetActive(false);
        objects.Add(obj);
        MovementStyleUI ui = obj.AddComponent<MovementStyleUI>();
        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        typeof(MovementStyleUI).GetField("speedText", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, text);
        typeof(MovementStyleUI).GetField("enableSpeedometer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, true);
        var update = (Action)Delegate.CreateDelegate(typeof(Action), ui,
            typeof(MovementStyleUI).GetMethod("UpdateSpeedometer", BindingFlags.Instance | BindingFlags.NonPublic));
        for (int i = 0; i < 10; i++) update();
        Assert.That(text.text, Is.EqualTo("0.0 M/S"));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) update();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
