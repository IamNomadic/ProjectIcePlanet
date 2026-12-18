using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class ScrapTerrainTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private readonly List<TerrainData> data = new List<TerrainData>();
    private static readonly Vector3 Origin = new Vector3(100000f, 0f, 100000f);

    private Terrain MakeTerrain(Vector3 position, float height, int resolution = 33, float range = 20f)
    {
        var terrainData = new TerrainData { heightmapResolution = resolution, size = new Vector3(64f, range, 64f) };
        data.Add(terrainData);
        var heights = new float[resolution, resolution];
        for (int z = 0; z < resolution; z++)
        for (int x = 0; x < resolution; x++) heights[z, x] = height;
        terrainData.SetHeights(0, 0, heights);
        GameObject terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.hideFlags = HideFlags.HideAndDontSave;
        terrainObject.transform.position = position;
        objects.Add(terrainObject);
        return terrainObject.GetComponent<Terrain>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject obj in objects)
            if (obj != null)
            {
                RestoreCrater(obj.GetComponent<ScrapImpactTerrain>());
                Object.DestroyImmediate(obj);
            }
        foreach (TerrainData asset in data)
            if (asset != null) Object.DestroyImmediate(asset);
        objects.Clear();
        data.Clear();
    }

    private static void RestoreCrater(ScrapImpactTerrain crater)
    {
        // Edit-mode objects do not receive runtime MonoBehaviour destruction callbacks.
        if (crater != null)
            typeof(ScrapImpactTerrain).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(crater, null);
    }

    [Test]
    public void CraterDeformsBothTerrainsInWorldUnitsWithMatchingColliderData()
    {
        Terrain left = MakeTerrain(Origin, 0.5f);
        Terrain right = MakeTerrain(Origin + new Vector3(64f, 5f, 0f), 0.5f, 33, 10f);
        TerrainData leftOriginal = left.terrainData, rightOriginal = right.terrainData;
        Assert.That(ScrapImpactTerrain.CreateCraterAcrossTerrains(Origin + new Vector3(64f, 10f, 32f), 12f, 4f), Is.True);
        Assert.That(left.terrainData.GetHeight(32, 16) + left.transform.position.y, Is.EqualTo(6f).Within(0.001f));
        Assert.That(right.terrainData.GetHeight(0, 16) + right.transform.position.y, Is.EqualTo(6f).Within(0.001f));
        foreach (Terrain terrain in new[] { left, right })
            Assert.That(terrain.GetComponent<TerrainCollider>().terrainData, Is.SameAs(terrain.terrainData));
        Assert.That(left.terrainData, Is.Not.SameAs(leftOriginal));
        Assert.That(right.terrainData, Is.Not.SameAs(rightOriginal));
        Assert.That(leftOriginal.GetHeight(32, 16), Is.EqualTo(10f).Within(0.001f));
        Assert.That(rightOriginal.GetHeight(0, 16), Is.EqualTo(5f).Within(0.001f));
    }

    [Test]
    public void DifferentHeightmapResolutionsShareTheSameDeformedEdge()
    {
        Terrain left = MakeTerrain(Origin, 0.5f);
        Terrain right = MakeTerrain(Origin + Vector3.right * 64f, 0.5f, 65);
        ScrapImpactTerrain.CreateCraterAcrossTerrains(Origin + new Vector3(64f, 10f, 31f), 13f, 4f);
        for (int z = 0; z < 65; z++)
        {
            Vector3 point = Origin + new Vector3(64f, 0f, z);
            float expected = left.SampleHeight(point) + left.transform.position.y;
            float actual = right.terrainData.GetHeight(0, z) + right.transform.position.y;
            Assert.That(actual, Is.EqualTo(expected).Within(0.001f), "Terrain seam differs at sample " + z);
        }
    }

    [Test]
    public void CratersAtFourTerrainCornersDeformEveryTile()
    {
        var terrains = new List<Terrain>();
        for (int z = 0; z < 2; z++)
        for (int x = 0; x < 2; x++) terrains.Add(MakeTerrain(Origin + new Vector3(x * 64f, 0f, z * 64f), 0.5f));
        ScrapImpactTerrain.CreateCraterAcrossTerrains(Origin + new Vector3(64f, 10f, 64f), 12f, 3f);
        for (int i = 0; i < terrains.Count; i++)
        {
            int x = i % 2 == 0 ? 32 : 0;
            int z = i < 2 ? 32 : 0;
            Assert.That(terrains[i].terrainData.GetHeight(x, z), Is.EqualTo(7f).Within(0.001f));
        }
    }

    [Test]
    public void CratersBelowTerrainOriginPreserveSurroundingGeometryAndRestoreOriginalData()
    {
        Terrain left = MakeTerrain(Origin, 0.5f);
        Terrain right = MakeTerrain(Origin + new Vector3(64f, 10f, 0f), 0f, 33, 10f);
        TerrainData original = right.terrainData;
        GameObject marker = new GameObject("Terrain child");
        marker.transform.SetParent(right.transform, false);
        marker.transform.position = Origin + new Vector3(70f, 12f, 32f);
        Vector3 markerPosition = marker.transform.position;
        Vector3 impact = Origin + new Vector3(64f, 10f, 32f);
        ScrapImpactTerrain.CreateCraterAcrossTerrains(impact, 12f, 4f);
        Assert.That(right.transform.position.y, Is.LessThan(10f));
        Assert.That(right.SampleHeight(impact) + right.transform.position.y, Is.EqualTo(6f).Within(0.001f));
        Assert.That(left.SampleHeight(impact) + left.transform.position.y, Is.EqualTo(6f).Within(0.001f));
        Assert.That(right.terrainData.GetHeight(32, 32) + right.transform.position.y, Is.EqualTo(10f).Within(0.001f));
        Assert.That(marker.transform.position, Is.EqualTo(markerPosition));
        ScrapImpactTerrain crater = right.GetComponent<ScrapImpactTerrain>();
        RestoreCrater(crater);
        Object.DestroyImmediate(crater);
        Assert.That(right.terrainData, Is.SameAs(original));
        Assert.That(right.GetComponent<TerrainCollider>().terrainData, Is.SameAs(original));
        Assert.That(right.transform.position.y, Is.EqualTo(10f).Within(0.001f));
        Assert.That(marker.transform.position, Is.EqualTo(markerPosition));
    }

    [Test]
    public void PreEmbeddedDebrisCreatesAnIndentBeforeSettling()
    {
        Terrain terrain = MakeTerrain(Origin, 0.5f);
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(piece);
        piece.hideFlags = HideFlags.HideAndDontSave;
        piece.transform.localScale = Vector3.one * 7f;
        FallingScrap scrap = piece.AddComponent<FallingScrap>();
        scrap.Initialize(FallingScrap.ScrapSize.Large, Vector3.one * 7f, 19f, 1);
        Vector3 point = Origin + new Vector3(32f, 10f, 32f);
        Assert.That(scrap.PlaceEmbedded(point, 0.35f, terrain), Is.True);
        float surface = terrain.SampleHeight(point) + terrain.transform.position.y;
        Assert.That(surface, Is.EqualTo(8f).Within(0.001f));
        Assert.That(piece.transform.position.y + 3.5f - surface, Is.EqualTo(7f * 0.35f).Within(0.001f));
        Assert.That(piece.GetComponent<Collider>().isTrigger, Is.False);
    }

    [TestCase(FallingScrap.ScrapSize.ShipAssembly, 24f)]
    [TestCase(FallingScrap.ScrapSize.ShipWreck, 48f)]
    public void ShallowAssemblyCraterMatchesThePenetratedBottomWithoutFurtherSinking(FallingScrap.ScrapSize size, float height)
    {
        Terrain terrain = MakeTerrain(Origin, 0.5f);
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(piece);
        piece.hideFlags = HideFlags.HideAndDontSave;
        piece.transform.localScale = Vector3.one * height;
        Vector3 point = Origin + new Vector3(32f, 10f, 32f);
        piece.transform.position = point + Vector3.up * (height * 0.5f);
        FallingScrap scrap = piece.AddComponent<FallingScrap>();
        scrap.Initialize(size, piece.transform.localScale, 8f, 1);
        typeof(FallingScrap).GetMethod("Impact", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(scrap, new object[] { terrain.GetComponent<TerrainCollider>(), point, Vector3.up, piece.transform.position });
        typeof(FallingScrap).GetMethod("AdvancePenetration", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(scrap, new object[] { 100f });
        float bottom = piece.transform.position.y - height * 0.5f;
        float floor = terrain.SampleHeight(point) + terrain.transform.position.y;
        Assert.That(floor, Is.EqualTo(bottom).Within(0.001f));
        Assert.That(point.y - floor, Is.EqualTo(height * 0.2f).Within(0.001f));
        Vector3 beforeSettling = piece.transform.position;
        typeof(FallingScrap).GetMethod("AdvanceEmbedding", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(scrap, new object[] { 1f });
        Assert.That(piece.transform.position.y, Is.EqualTo(beforeSettling.y).Within(0.001f));
    }

    [TestCase(7f, true)]
    [TestCase(7f, false)]
    [TestCase(12f, true)]
    [TestCase(12f, false)]
    public void StandalonePillarsAndPanelsMakeSmallerCraters(float size, bool pillar)
    {
        Terrain terrain = MakeTerrain(Origin, 0.5f);
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(piece);
        piece.hideFlags = HideFlags.HideAndDontSave;
        piece.transform.localScale = pillar ? new Vector3(1.08f, size, 1.08f) : new Vector3(size, size, size * 0.09f);
        FallingScrap scrap = piece.AddComponent<FallingScrap>();
        scrap.Initialize(size == 7f ? FallingScrap.ScrapSize.Large : FallingScrap.ScrapSize.Giant,
            piece.transform.localScale, 19f, 1);
        Vector3 point = Origin + new Vector3(32f, 10f, 32f);
        Assert.That(scrap.PlaceEmbedded(point, 0.35f, terrain), Is.True);
        Assert.That(terrain.SampleHeight(point) + terrain.transform.position.y,
            Is.EqualTo(size == 7f ? 9f : 8.5f).Within(0.001f));
        Vector3 outside = point + Vector3.right * 6f;
        Assert.That(terrain.SampleHeight(outside) + terrain.transform.position.y, Is.EqualTo(10f).Within(0.001f));
    }
}
