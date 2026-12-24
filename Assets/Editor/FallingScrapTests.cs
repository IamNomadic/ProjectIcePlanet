using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class FallingScrapTests
{
    private GameObject playerObject;
    private GameObject pieceObject;
    private GameObject obstacle;
    private GameObject trail;
    private GameObject explosion;
    private Material effectsMaterial;
    private GameObject terrainObject;
    private GameObject spawnerObject;
    private TerrainData terrainData;
    private TerrainData secondTerrainData;
    private NavMeshData navigationData;
    private Scene scrapTestScene;
    private float previousCaptureDeltaTime;

    private static readonly MethodInfo FixedUpdateMethod =
        typeof(FallingScrap).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly Vector3 TestPosition = new Vector3(10000f, 1000f, 10000f);

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return new EnterPlayMode();
        previousCaptureDeltaTime = Time.captureDeltaTime;
        playerObject = new GameObject("Scrap Test Player");
        playerObject.transform.position = TestPosition;
        PlayerStats stats = playerObject.AddComponent<PlayerStats>();
        stats.MaxHealth = 3;
        stats.CurrentHealth = 3;
        GameObject colliderObject = new GameObject("Player Collider");
        colliderObject.transform.SetParent(playerObject.transform, false);
        colliderObject.AddComponent<BoxCollider>();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.captureDeltaTime = previousCaptureDeltaTime;
        if (scrapTestScene.IsValid() && scrapTestScene.isLoaded)
            yield return SceneManager.UnloadSceneAsync(scrapTestScene);
        if (playerObject != null) Object.Destroy(playerObject);
        if (pieceObject != null) Object.Destroy(pieceObject);
        if (obstacle != null) Object.Destroy(obstacle);
        if (trail != null) Object.Destroy(trail);
        if (explosion != null) Object.Destroy(explosion);
        if (effectsMaterial != null) Object.Destroy(effectsMaterial);
        if (terrainObject != null) Object.Destroy(terrainObject);
        if (spawnerObject != null) Object.Destroy(spawnerObject);
        yield return null;
        if (terrainData != null) Object.Destroy(terrainData);
        if (secondTerrainData != null) Object.Destroy(secondTerrainData);
        if (navigationData != null) Object.Destroy(navigationData);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator SmallScrapIsHarmless()
    {
        yield return CheckImpact(FallingScrap.ScrapSize.Small, 3, false);
    }

    [UnityTest]
    public IEnumerator MediumScrapDealsDamageOnce()
    {
        yield return CheckImpact(FallingScrap.ScrapSize.Medium, 2, false);
    }

    [UnityTest]
    public IEnumerator MediumScrapHitsPlayerTriggerButIgnoresOtherTriggers()
    {
        playerObject.GetComponentInChildren<BoxCollider>().isTrigger = true;
        obstacle = new GameObject("Unrelated trigger");
        obstacle.transform.position = TestPosition + Vector3.up * 2f;
        obstacle.AddComponent<BoxCollider>().isTrigger = true;
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(playerObject.GetComponent<PlayerStats>().CurrentHealth, Is.EqualTo(2));
        yield return null;
        Assert.That(pieceObject == null, Is.True);
    }

    [UnityTest]
    public IEnumerator MediumScrapDamagesPlayerWhenAlreadyOverlappingTrigger()
    {
        playerObject.GetComponentInChildren<BoxCollider>().isTrigger = true;
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        pieceObject.transform.position = TestPosition;
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(playerObject.GetComponent<PlayerStats>().CurrentHealth, Is.EqualTo(2));
        yield return null;
    }

    [UnityTest]
    public IEnumerator HealthVignetteTracksDamageAndDelayedRegeneration()
    {
        Time.captureDeltaTime = 1f / 60f;
        PlayerStats stats = playerObject.GetComponent<PlayerStats>();
        typeof(PlayerStats).GetField("regenerationDelay", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(stats, 0.3f);
        typeof(PlayerStats).GetField("regenerationInterval", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(stats, 0.1f);
        yield return null;
        RawImage image = (RawImage)typeof(PlayerStats)
            .GetField("vignette", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(stats);
        Assert.That(image, Is.Not.Null);
        Assert.That(image.color.a, Is.EqualTo(0f).Within(0.001f));
        Assert.That(image.raycastTarget, Is.False);

        stats.TakeDamage(1);
        Assert.That(stats.CurrentHealth, Is.EqualTo(2));
        Assert.That(image.color.a, Is.GreaterThan(0.25f));
        float until = Time.time + 0.15f;
        while (Time.time < until)
            yield return null;
        Assert.That(stats.CurrentHealth, Is.EqualTo(2));

        stats.TakeDamage(1);
        float secondHitAlpha = image.color.a;
        until = Time.time + 0.2f;
        while (Time.time < until)
            yield return null;
        Assert.That(stats.CurrentHealth, Is.EqualTo(1), "A second hit must restart the regeneration delay.");
        Assert.That(image.color.a, Is.GreaterThan(0.5f));
        Assert.That(image.color.a, Is.LessThan(secondHitAlpha));
        until = Time.time + 1f;
        while (Time.time < until && stats.CurrentHealth < stats.MaxHealth)
            yield return null;
        Assert.That(stats.CurrentHealth, Is.EqualTo(3));
        until = Time.time + 0.6f;
        while (Time.time < until)
            yield return null;
        Assert.That(image.color.a, Is.EqualTo(0f).Within(0.001f));
    }

    [UnityTest]
    public IEnumerator LethalDamageReturnsToTitle()
    {
        Time.captureDeltaTime = 1f / 60f;
        PlayerStats stats = playerObject.GetComponent<PlayerStats>();
        typeof(PlayerStats).GetField("regenerationDelay", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(stats, 0f);
        stats.TakeDamage(stats.CurrentHealth);
        Assert.That(stats.dead, Is.True);
        Assert.That(stats.CurrentHealth, Is.Zero);
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Title"));
    }

    [UnityTest]
    public IEnumerator LargeScrapKills()
    {
        yield return CheckImpact(FallingScrap.ScrapSize.Large, 0, true);
    }

    [UnityTest]
    public IEnumerator GiantScrapKills()
    {
        yield return CheckImpact(FallingScrap.ScrapSize.Giant, 0, true);
    }

    [UnityTest]
    public IEnumerator ShipAssemblyKills()
    {
        yield return CheckImpact(FallingScrap.ScrapSize.ShipAssembly, 0, true);
    }

    [UnityTest]
    public IEnumerator PreEmbeddedScrapStaysSolidWithoutFallingOrMakingAnExplosion()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Large);
        pieceObject.AddComponent<BoxCollider>();
        pieceObject.transform.localScale = new Vector3(7f, 7f, 7f);
        piece.Initialize(FallingScrap.ScrapSize.Large, Vector3.one * 7f, 19f, 1);
        Vector3 surface = TestPosition + Vector3.right * 40f;
        piece.PlaceEmbedded(surface, 0.35f);
        Vector3 settled = piece.transform.position;
        Assert.That(settled.y + 3.5f - surface.y, Is.EqualTo(7f * 0.35f).Within(0.001f));
        Assert.That(pieceObject.GetComponent<Collider>().enabled, Is.True);
        Assert.That(pieceObject.GetComponent<Collider>().isTrigger, Is.False);
        FixedUpdateMethod.Invoke(piece, null);
        yield return null;
        Assert.That(pieceObject.transform.position, Is.EqualTo(settled));
        Assert.That(GameObject.Find("Scrap impact explosion"), Is.Null);
        Assert.That(playerObject.GetComponent<PlayerStats>().CurrentHealth, Is.EqualTo(3));
    }

    [UnityTest]
    public IEnumerator WakeUpLocksPlayerThenRestoresViewInputAndPhysics()
    {
        Time.captureDeltaTime = 1f / 60f;
        GameObject cameraObject = new GameObject("Wake-up test camera", typeof(Camera));
        cameraObject.transform.SetParent(playerObject.transform, false);
        cameraObject.transform.localPosition = Vector3.up * 1.6f;
        Rigidbody body = playerObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        UnityEngine.InputSystem.PlayerInput input = playerObject.AddComponent<UnityEngine.InputSystem.PlayerInput>();
        bool wasActive = input.inputIsActive;
        PlayerWakeUp wake = playerObject.AddComponent<PlayerWakeUp>();
        var cameraData = cameraObject.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        typeof(PlayerWakeUp).GetField("duration", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(wake, 0.5f);
        Assert.That(wake.IsWakingUp, Is.True);
        Assert.That(body.constraints, Is.EqualTo(RigidbodyConstraints.FreezeAll));
        Assert.That(input.inputIsActive, Is.False);
        Assert.That(cameraData.renderPostProcessing, Is.True);
        typeof(PlayerWakeUp).GetMethod("SetProgress", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(wake, new object[] { 0.75f });
        var blur = playerObject.GetComponentInChildren<UnityEngine.Rendering.Volume>();
        Assert.That(blur.weight, Is.InRange(0.01f, 0.99f));
        Assert.That(cameraObject.transform.localPosition.y, Is.LessThan(1.6f));
        yield return null;
        PlayerStats stats = playerObject.GetComponent<PlayerStats>();
        stats.TakeDamage(1);
        Assert.That(stats.CurrentHealth, Is.EqualTo(3));
        Time.captureDeltaTime = 1f / 60f;
        float until = Time.time + 1f;
        while (wake.IsWakingUp && Time.time < until) yield return null;
        Assert.That(wake.IsWakingUp, Is.False);
        Assert.That(cameraObject.transform.localPosition, Is.EqualTo(Vector3.up * 1.6f));
        Assert.That(cameraObject.transform.localRotation, Is.EqualTo(Quaternion.identity));
        Assert.That(body.constraints, Is.EqualTo(RigidbodyConstraints.FreezeRotation));
        Assert.That(cameraData.renderPostProcessing, Is.False);
        Assert.That(input.inputIsActive, Is.EqualTo(wasActive));
        Assert.That(GameObject.Find("Waking eyes"), Is.Null);
        stats.TakeDamage(1);
        Assert.That(stats.CurrentHealth, Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator WakeUpGroundsThePlayerBeforeAndDuringTheAnimation()
    {
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = TestPosition + Vector3.down * 5f;
        GameObject cameraObject = new GameObject("Wake-up grounding camera", typeof(Camera));
        cameraObject.transform.SetParent(playerObject.transform, false);
        Rigidbody body = playerObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        Physics.SyncTransforms();
        PlayerWakeUp wake = playerObject.AddComponent<PlayerWakeUp>();
        Assert.That(playerObject.GetComponentInChildren<BoxCollider>().bounds.min.y,
            Is.EqualTo(obstacle.GetComponent<Collider>().bounds.max.y).Within(0.01f));
        yield return null;
        Assert.That(wake.IsWakingUp, Is.True);
        Assert.That(body.constraints, Is.EqualTo(RigidbodyConstraints.FreezeAll));
        Assert.That(playerObject.GetComponentInChildren<BoxCollider>().bounds.min.y,
            Is.EqualTo(obstacle.GetComponent<Collider>().bounds.max.y).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator InitialDebrisCreatesAnIndentAndDoesNotConsumeFallingCapacity()
    {
        terrainData = new TerrainData { heightmapResolution = 33, size = new Vector3(400f, 20f, 400f) };
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.transform.position = TestPosition + new Vector3(-200f, -10f, -200f);
        spawnerObject = new GameObject("Initial debris test");
        FallingScrapSpawner spawner = spawnerObject.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        void SetField(string name, object value) =>
            typeof(FallingScrapSpawner).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(spawner, value);
        SetField("player", playerObject.GetComponent<PlayerStats>());
        SetField("scrapMaterial", effectsMaterial);
        SetField("enableEffects", false);
        SetField("initialEmbeddedPieces", 1);
        SetField("maxActivePieces", 1);
        IEnumerator initial = (IEnumerator)typeof(FallingScrapSpawner)
            .GetMethod("SpawnInitialDebris", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(spawner, null);
        while (initial.MoveNext()) yield return initial.Current;
        FallingScrap wreck = spawnerObject.GetComponentInChildren<FallingScrap>();
        Assert.That(wreck, Is.Not.Null);
        Assert.That(wreck.name, Is.EqualTo("Embedded ship debris"));
        Assert.That(Vector2.Distance(new Vector2(wreck.transform.position.x, wreck.transform.position.z),
            new Vector2(TestPosition.x, TestPosition.z)), Is.GreaterThan(8f));
        Terrain ground = terrainObject.GetComponent<Terrain>();
        Assert.That(ground.terrainData, Is.Not.SameAs(terrainData));
        Assert.That(ground.SampleHeight(wreck.transform.position) + ground.transform.position.y,
            Is.LessThan(TestPosition.y - 10f));
        foreach (Collider part in wreck.GetComponentsInChildren<Collider>())
        {
            if (part.transform == wreck.transform && wreck.transform.childCount > 0) continue;
            Assert.That(part.enabled, Is.True);
            Assert.That(part.isTrigger, Is.False);
        }
        Vector3 settled = wreck.transform.position;
        FixedUpdateMethod.Invoke(wreck, null);
        Assert.That(wreck.transform.position, Is.EqualTo(settled));
        typeof(FallingScrapSpawner).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(spawner, null);
        Time.captureDeltaTime = 1f / 60f;
        float until = Time.time + 10f;
        while (spawnerObject.GetComponentsInChildren<FallingScrap>().Length < 2 && Time.time < until)
            yield return null;
        Assert.That(spawnerObject.GetComponentsInChildren<FallingScrap>().Length, Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator InitialDebrisDoesNotSpawnOverTerrainHoles()
    {
        terrainData = new TerrainData { heightmapResolution = 33, size = new Vector3(400f, 20f, 400f) };
        terrainData.SetHoles(0, 0, new bool[terrainData.holesResolution, terrainData.holesResolution]);
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.transform.position = TestPosition + new Vector3(2000f, -10f, 0f);
        spawnerObject = new GameObject("Terrain holes debris test");
        FallingScrapSpawner spawner = spawnerObject.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        typeof(FallingScrapSpawner).GetField("player", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(spawner, playerObject.GetComponent<PlayerStats>());
        typeof(FallingScrapSpawner).GetField("initialEmbeddedPieces", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(spawner, 1);
        LogAssert.Expect(LogType.Warning, $"Placed 0 of 1 initial scrap pieces on {terrainObject.name}; insufficient clear ground.");
        IEnumerator initial = (IEnumerator)typeof(FallingScrapSpawner)
            .GetMethod("SpawnInitialDebris", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(spawner, null);
        while (initial.MoveNext()) yield return initial.Current;
        Assert.That(spawnerObject.GetComponentsInChildren<FallingScrap>(), Is.Empty);
    }

    [UnityTest]
    public IEnumerator InitialDebrisPopulatesTerrainsFarFromThePlayer()
    {
        terrainData = new TerrainData { heightmapResolution = 33, size = new Vector3(400f, 20f, 400f) };
        secondTerrainData = Object.Instantiate(terrainData);
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        obstacle = Terrain.CreateTerrainGameObject(secondTerrainData);
        terrainObject.transform.position = TestPosition + new Vector3(2000f, -10f, 0f);
        obstacle.transform.position = TestPosition + new Vector3(2400f, -10f, 0f);
        spawnerObject = new GameObject("Terrain-wide initial debris test");
        FallingScrapSpawner spawner = spawnerObject.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        void SetField(string name, object value) =>
            typeof(FallingScrapSpawner).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(spawner, value);
        SetField("player", playerObject.GetComponent<PlayerStats>());
        SetField("scrapMaterial", effectsMaterial);
        SetField("enableEffects", false);
        SetField("initialEmbeddedPieces", 1);
        SetField("maxInitialEmbeddedPieces", 2);
        IEnumerator initial = (IEnumerator)typeof(FallingScrapSpawner)
            .GetMethod("SpawnInitialDebris", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(spawner, null);
        while (initial.MoveNext()) yield return initial.Current;
        FallingScrap[] pieces = spawnerObject.GetComponentsInChildren<FallingScrap>();
        Assert.That(pieces.Length, Is.EqualTo(2));
        bool onFirst = false, onSecond = false;
        foreach (FallingScrap piece in pieces)
        {
            float x = piece.transform.position.x - TestPosition.x;
            Assert.That(x, Is.InRange(2000f, 2800f));
            Assert.That(piece.transform.position.z - TestPosition.z, Is.InRange(0f, 400f));
            onFirst |= x <= 2400f;
            onSecond |= x >= 2400f;
        }
        Assert.That(onFirst && onSecond, Is.True);
    }

    private static readonly (FallingScrap.ScrapSize size, Vector3 dimensions, float speed)[] SpawnCases = {
        (FallingScrap.ScrapSize.Small, new Vector3(0.4f, 0.15f, 0.35f), 24f),
        (FallingScrap.ScrapSize.Medium, new Vector3(1.4f, 0.6f, 1.2f), 24f),
        (FallingScrap.ScrapSize.Large, Vector3.one * 7f, 19f),
        (FallingScrap.ScrapSize.Giant, Vector3.one * 12f, 16f),
        (FallingScrap.ScrapSize.ShipAssembly, Vector3.one * 24f, 12f),
        (FallingScrap.ScrapSize.ShipWreck, new Vector3(96f, 24f, 24f), 8f)
    };

    [UnityTest]
    public IEnumerator SpawnerCreatesScrapFromHigherUp(
        [ValueSource(nameof(SpawnCases))] (FallingScrap.ScrapSize size, Vector3 dimensions, float speed) spawn)
    {
        FallingScrap.ScrapSize size = spawn.size;
        float width = spawn.dimensions.x, height = spawn.dimensions.y, length = spawn.dimensions.z;
        float expectedSpeed = spawn.speed;
        spawnerObject = new GameObject("Test Scrap Spawner");
        FallingScrapSpawner spawner = spawnerObject.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;

        void SetField(string name, object value) =>
            typeof(FallingScrapSpawner).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(spawner, value);

        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        SetField("player", playerObject.GetComponent<PlayerStats>());
        SetField("scrapMaterial", effectsMaterial);
        SetField("enableEffects", false);
        SetField("wreckChance", size == FallingScrap.ScrapSize.ShipWreck ? 1f : 0f);
        SetField("assemblyChance", size == FallingScrap.ScrapSize.ShipAssembly ? 1f : 0f);
        SetField("giantChance", size == FallingScrap.ScrapSize.Giant ? 1f : 0f);
        SetField("largeChance", size == FallingScrap.ScrapSize.Large ? 1f : 0f);
        SetField("mediumChance", size == FallingScrap.ScrapSize.Medium ? 1f : 0f);
        typeof(FallingScrapSpawner).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(spawner, null);

        Assert.That(spawnerObject.transform.childCount, Is.EqualTo(1));
        FallingScrap fragment = spawnerObject.GetComponentInChildren<FallingScrap>();
        Time.captureDeltaTime = 1f / 60f;
        float until = Time.time + 10f;
        while (fragment == null && Time.time < until)
        {
            yield return null;
            fragment = spawnerObject.GetComponentInChildren<FallingScrap>();
        }
        Assert.That(fragment, Is.Not.Null);
        fragment.enabled = false;
        Assert.That(fragment.name, Is.EqualTo(size + " Falling Scrap"));
        bool heavy = size == FallingScrap.ScrapSize.Large || size == FallingScrap.ScrapSize.Giant;
        Vector3 scale = fragment.transform.localScale;
        if (heavy)
        {
            Assert.That(scale.y, Is.EqualTo(height));
            Assert.That(scale.x, Is.EqualTo(width).Or.EqualTo(width * 0.09f).Or.EqualTo(1.08f));
            Assert.That(scale.z, Is.EqualTo(length).Or.EqualTo(length * 0.09f).Or.EqualTo(1.08f));
            Assert.That(scale.x == width || scale.z < length, Is.True);
        }
        else if (size == FallingScrap.ScrapSize.ShipWreck)
            Assert.That(scale, Is.EqualTo(new Vector3(width, height, length)));
        else if (size == FallingScrap.ScrapSize.ShipAssembly)
        {
            Assert.That(scale.y, Is.EqualTo(height));
            Assert.That(scale.x, Is.EqualTo(width).Or.EqualTo(width * 1.5f).Or.EqualTo(width * 2f));
            Assert.That(scale.z == scale.x || (scale.x == width * 2f && scale.z == length), Is.True);
        }
        else
            Assert.That(scale, Is.EqualTo(new Vector3(width, height, length)));
        Assert.That(fragment.transform.position.y - playerObject.transform.position.y,
            Is.EqualTo(150f).Within(expectedSpeed * Time.fixedDeltaTime + 0.001f));
        float speed = (float)typeof(FallingScrap).GetField("fallSpeed", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(fragment);
        Assert.That(speed, Is.EqualTo(expectedSpeed));
        Assert.That(fragment.GetComponent<Collider>().isTrigger, Is.True);
        Transform hallway = fragment.transform.Find("Hallway structure");
        bool corridor = heavy && scale.z == length;
        Assert.That(hallway != null, Is.EqualTo(corridor));
        bool assembly = size == FallingScrap.ScrapSize.ShipAssembly || size == FallingScrap.ScrapSize.ShipWreck;
        bool framedWall = heavy && scale.x == width && scale.z < length;
        Assert.That(fragment.GetComponent<Renderer>().enabled, Is.EqualTo(!corridor && !assembly && !framedWall));
        if (framedWall)
            Assert.That(fragment.transform.Find("Scrap structure").childCount, Is.EqualTo(9));
        if (corridor)
            Assert.That(hallway.childCount, Is.EqualTo(24).Or.EqualTo(19));
        if (assembly)
        {
            Transform structure = fragment.transform.Find("Ship assembly");
            Assert.That(structure, Is.Not.Null);
            Assert.That(structure.GetComponentsInChildren<Collider>().Length, Is.GreaterThan(60));
            foreach (Collider part in structure.GetComponentsInChildren<Collider>())
            {
                Assert.That(part.enabled, Is.True);
                Assert.That(part.isTrigger, Is.True);
            }
        }
    }

    [UnityTest]
    public IEnumerator UprightWrecksRetainTheirWalkableTiltDuringALongFall()
    {
        spawnerObject = new GameObject("Upright wreck test");
        FallingScrapSpawner spawner = spawnerObject.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetField("player", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(spawner, playerObject.GetComponent<PlayerStats>());
        typeof(FallingScrapSpawner).GetField("scrapMaterial", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(spawner, effectsMaterial);
        typeof(FallingScrapSpawner).GetField("uprightAssemblyChance", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(spawner, 1f);
        FallingScrap scrap = (FallingScrap)typeof(FallingScrapSpawner)
            .GetMethod("CreatePiece", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(spawner, new object[] { FallingScrap.ScrapSize.ShipWreck, TestPosition + new Vector3(400f, 1000f, 0f), false });
        scrap.enabled = false;
        float tilt = Vector3.Angle(scrap.transform.up, Vector3.up);
        float previousStep = Time.fixedDeltaTime;
        try
        {
            Time.fixedDeltaTime = 20f;
            FixedUpdateMethod.Invoke(scrap, null);
        }
        finally { Time.fixedDeltaTime = previousStep; }
        Assert.That(Vector3.Angle(scrap.transform.up, Vector3.up), Is.EqualTo(tilt).Within(0.001f));
        Assert.That(tilt, Is.LessThanOrEqualTo(12.01f));
        yield return null;
    }

    [TestCase("Block", 54, 24)]
    [TestCase("LShape", 72, 34)]
    [TestCase("Cross", 72, 34)]
    [TestCase("Rectangular", 96, 40)]
    public void ShipAssemblyUsesSharedFramesOnExposedFaces(string shapeName, int frameCount, int panelCount)
    {
        pieceObject = new GameObject("Assembly test");
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        System.Type shapeType = typeof(FallingScrapSpawner)
            .GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        pieceObject.transform.localScale = (Vector3)grid * 12f;
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { pieceObject.transform, effectsMaterial, shape });

        Transform structure = pieceObject.transform.Find("Ship assembly");
        int frames = 0;
        int panels = 0;
        bool panelMeetsCenterFrames = false;
        var framePositions = new HashSet<Vector3>();
        foreach (Transform part in structure)
        {
            Assert.That(part.GetComponent<Collider>().enabled, Is.False);
            if (part.name == "Frame")
            {
                frames++;
                Assert.That(framePositions.Add(part.localPosition), Is.True, "An edge has duplicate frames.");
            }
            else if (part.name == "Panel")
            {
                panels++;
                Vector3 edge = part.localPosition + part.localScale * 0.5f;
                if (Mathf.Abs(part.localPosition.y - 0.4775f) < 0.0001f &&
                    Mathf.Abs(edge.x + 0.0225f) < 0.0001f &&
                    Mathf.Abs(edge.z + 0.0225f) < 0.0001f)
                    panelMeetsCenterFrames = true;
            }
            Vector3 min = part.localPosition - part.localScale * 0.5f;
            Vector3 max = part.localPosition + part.localScale * 0.5f;
            if (part.name == "Junction")
            {
                Assert.That(min.x, Is.GreaterThanOrEqualTo(-0.52f));
                Assert.That(min.y, Is.GreaterThanOrEqualTo(-0.52f));
                Assert.That(min.z, Is.GreaterThanOrEqualTo(-0.52f));
                Assert.That(max.x, Is.LessThanOrEqualTo(0.52f));
                Assert.That(max.y, Is.LessThanOrEqualTo(0.52f));
                Assert.That(max.z, Is.LessThanOrEqualTo(0.52f));
                continue;
            }
            Assert.That(min.x, Is.GreaterThanOrEqualTo(-0.50001f));
            Assert.That(min.y, Is.GreaterThanOrEqualTo(-0.50001f));
            Assert.That(min.z, Is.GreaterThanOrEqualTo(-0.50001f));
            Assert.That(max.x, Is.LessThanOrEqualTo(0.50001f));
            Assert.That(max.y, Is.LessThanOrEqualTo(0.50001f));
            Assert.That(max.z, Is.LessThanOrEqualTo(0.50001f));
        }
        Assert.That(frames, Is.EqualTo(frameCount * 2));
        Assert.That(panels, Is.EqualTo(panelCount * 4));
        Assert.That(structure.Find("Deck"), Is.Not.Null);
        Assert.That(structure.Find("Bulkhead"), Is.Not.Null);
        if (shapeName == "Block")
        {
            bool HasFrame(Vector3 expected)
            {
                foreach (Vector3 position in framePositions)
                    if (Vector3.Distance(position, expected) < 0.0001f)
                        return true;
                return false;
            }
            Assert.That(HasFrame(new Vector3(-0.25f, 0.4775f, 0f)), Is.True,
                "Adjacent squares on a flat face should share a frame.");
            Assert.That(HasFrame(new Vector3(-0.4775f, 0.4775f, -0.25f)), Is.True,
                "Adjacent faces should share their corner frame.");
            Assert.That(panelMeetsCenterFrames, Is.True, "Panels should meet the frames separating the squares.");
        }
    }

    [UnityTest]
    public IEnumerator LShapedAssemblyDoesNotHitPlayerInEmptyCorner()
    {
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.localScale = new Vector3(36f, 24f, 36f);
        pieceObject.transform.position = TestPosition + new Vector3(-6f, 14f, -6f);
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(FallingScrap.ScrapSize.ShipAssembly, pieceObject.transform.localScale, 200f, 1);
        System.Type shapeType = typeof(FallingScrapSpawner)
            .GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        typeof(FallingScrapSpawner).GetMethod("ConfigureAssemblyCollision", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)piece, System.Enum.Parse(shapeType, "LShape") });
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(playerObject.GetComponent<PlayerStats>().CurrentHealth, Is.EqualTo(3));
        Assert.That(pieceObject.transform.position.y, Is.LessThan(TestPosition.y + 14f));

        pieceObject.transform.position = TestPosition + new Vector3(12f, 14f, -6f);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(playerObject.GetComponent<PlayerStats>().dead, Is.True);
        yield return null;
        Assert.That(pieceObject == null, Is.True);
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Rectangular", 24f)]
    public void AssemblyFloorCapsStopAtDiagonalWalls(string shapeName, float roomSize)
    {
        pieceObject = new GameObject("Beveled floor test");
        pieceObject.transform.position = TestPosition;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        System.Type shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        Vector3 dimensions = (Vector3)grid * roomSize;
        pieceObject.transform.localScale = dimensions;
        foreach (string method in new[] { "CreateShipAssembly", "CreateAssemblyBevels" })
            typeof(FallingScrapSpawner).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { pieceObject.transform, effectsMaterial, shape });
        MethodInfo hasCell = typeof(FallingScrapSpawner)
            .GetMethod("AssemblyHasCell", BindingFlags.Static | BindingFlags.NonPublic);
        bool Occupied(Vector3Int cell) => (bool)hasCell.Invoke(null, new[] { shape, (object)cell });
        int clipped = 0;
        Transform structure = pieceObject.transform.Find("Ship assembly");
        foreach (Transform part in structure)
        {
            if (part.name != "Panel" && part.name != "Deck") continue;
            Vector3 size = Vector3.Scale(part.localScale, dimensions);
            if (size.y >= size.x || size.y >= size.z) continue;
            Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
            if (part.GetComponent<MeshCollider>() != null)
            {
                clipped++;
                Assert.That(part.GetComponent<BoxCollider>(), Is.Null);
                Assert.That(part.GetComponent<MeshCollider>().sharedMesh, Is.SameAs(mesh));
                Assert.That(part.GetComponent<MeshCollider>().convex, Is.True);
            }
            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector3 point = Vector3.Scale(part.localPosition + Vector3.Scale(vertex, part.localScale), dimensions);
                for (int x = 0; x < grid.x; x++)
                for (int z = 0; z < grid.z; z++)
                for (int dx = -1; dx <= 1; dx += 2)
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    Vector3Int cell = new Vector3Int(x, 0, z);
                    if (!Occupied(cell) || Occupied(cell + new Vector3Int(dx, 0, 0)) ||
                        Occupied(cell + new Vector3Int(0, 0, dz)) ||
                        Occupied(cell + new Vector3Int(dx, 0, dz))) continue;
                    float cornerX = (x + 0.5f) * roomSize - dimensions.x * 0.5f + dx * (roomSize - 1.08f) * 0.5f;
                    float cornerZ = (z + 0.5f) * roomSize - dimensions.z * 0.5f + dz * (roomSize - 1.08f) * 0.5f;
                    if (Mathf.Abs(point.x - cornerX) > roomSize * 0.5f ||
                        Mathf.Abs(point.z - cornerZ) > roomSize * 0.5f) continue;
                    Assert.That(dx * (point.x - cornerX) + dz * (point.z - cornerZ),
                        Is.LessThanOrEqualTo(-roomSize * 0.25f + 0.001f),
                        $"{shapeName} {part.name} protrudes beyond a vertical bevel.");
                }
            }
        }
        Assert.That(clipped, Is.GreaterThan(0));
    }

    [TestCase("Block", 12f)]
    [TestCase("LShape", 12f)]
    [TestCase("Cross", 12f)]
    [TestCase("Cross", 24f)]
    [TestCase("Rectangular", 24f)]
    [TestCase("LongRectangular", 12f)]
    [TestCase("LongRectangular", 24f)]
    public void AssemblyDoorwaysHaveContinuousLevelFloors(string shapeName, float roomSize)
    {
        pieceObject = new GameObject("Doorway floor test");
        pieceObject.transform.position = TestPosition;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        System.Type shapeType = typeof(FallingScrapSpawner).GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, shapeName);
        Vector3Int grid = (Vector3Int)typeof(FallingScrapSpawner)
            .GetMethod("AssemblyGridSize", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { shape });
        Vector3 dimensions = (Vector3)grid * roomSize;
        pieceObject.transform.localScale = dimensions;
        foreach (string method in new[] { "CreateShipAssembly", "CreateAssemblyBevels" })
            typeof(FallingScrapSpawner).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { pieceObject.transform, effectsMaterial, shape });
        foreach (Collider part in pieceObject.GetComponentsInChildren<Collider>()) part.enabled = true;
        Physics.SyncTransforms();
        MethodInfo hasCell = typeof(FallingScrapSpawner)
            .GetMethod("AssemblyHasCell", BindingFlags.Static | BindingFlags.NonPublic);
        bool Occupied(Vector3Int cell) => (bool)hasCell.Invoke(null, new[] { shape, (object)cell });
        int checkedDoorways = 0;
        for (int level = 0; level < grid.y; level++)
        for (int x = 0; x < grid.x; x++)
        for (int z = 0; z < grid.z; z++)
        for (int axis = 0; axis <= 2; axis += 2)
        {
            Vector3Int cell = new Vector3Int(x, level, z), next = cell;
            next[axis]++;
            if (!Occupied(cell) || !Occupied(next)) continue;
            checkedDoorways++;
            Vector3 seam = ((Vector3)cell + Vector3.one * 0.5f) * roomSize - dimensions * 0.5f;
            seam[axis] += roomSize * 0.5f;
            seam.y = level * roomSize - dimensions.y * 0.5f + (level == 0 ? 1.08f : 0.54f);
            for (float offset = -1.5f; offset <= 1.51f; offset += 0.15f)
            {
                Vector3 point = TestPosition + seam;
                point[axis] += offset;
                Assert.That(Physics.SphereCast(point + Vector3.up * 2f, 0.03f, Vector3.down, out RaycastHit hit, 3f),
                    Is.True, $"{shapeName} has a floor gap at cell {cell}, axis {axis}, offset {offset}, point {point - TestPosition}.");
                Assert.That(hit.point.y, Is.EqualTo(point.y).Within(0.01f),
                    $"{shapeName} has a raised threshold or uneven floor.");
            }
        }
        Assert.That(checkedDoorways, Is.GreaterThan(0));
    }

    [UnityTest]
    public IEnumerator ScrapTestSceneProvidesOneSolidRegeneratingDisplayPerSize()
    {
        scrapTestScene = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            "Assets/Scenes/Scrap Test.unity", new LoadSceneParameters(LoadSceneMode.Additive));
        yield return null;
        yield return null;
        ScrapTestScene workshop = null;
        foreach (GameObject root in scrapTestScene.GetRootGameObjects())
            if (root.TryGetComponent(out ScrapTestScene found)) workshop = found;
        Assert.That(workshop, Is.Not.Null);
        Assert.That(workshop.GetComponent<FallingScrapSpawner>().enabled, Is.False);
        FallingScrap[] original = workshop.GetComponentsInChildren<FallingScrap>();
        Assert.That(original.Length, Is.EqualTo(System.Enum.GetValues(typeof(FallingScrap.ScrapSize)).Length));
        for (int i = 0; i < original.Length; i++)
        {
            Assert.That(original[i].name, Is.EqualTo((FallingScrap.ScrapSize)i + " Display Scrap"));
            Assert.That(original[i].enabled, Is.False);
            int solid = 0;
            foreach (Collider part in original[i].GetComponentsInChildren<Collider>())
            {
                if (!part.enabled) continue;
                Assert.That(part.isTrigger, Is.False);
                solid++;
            }
            Assert.That(solid, Is.GreaterThan(0));
            workshop.Regenerate(i);
        }
        yield return null;
        yield return null;
        FallingScrap[] replacement = workshop.GetComponentsInChildren<FallingScrap>();
        Assert.That(replacement.Length, Is.EqualTo(original.Length));
        for (int i = 0; i < replacement.Length; i++)
        {
            Assert.That(original[i] == null, Is.True, $"Display {i} must be destroyed after regeneration.");
            Assert.That(replacement[i].name, Is.EqualTo((FallingScrap.ScrapSize)i + " Display Scrap"));
        }
        int buttons = 0;
        foreach (Collider part in workshop.GetComponentsInChildren<Collider>())
            if (part.name.EndsWith("regenerate button")) buttons++;
        Assert.That(buttons, Is.EqualTo(replacement.Length));
        FallingScrap assembly = replacement[(int)FallingScrap.ScrapSize.ShipAssembly];
        int beforeDamage = assembly.transform.Find("Ship assembly").GetComponentsInChildren<Collider>().Length;
        workshop.DamageAssembly((int)FallingScrap.ScrapSize.ShipAssembly);
        int afterDamage = assembly.transform.Find("Ship assembly").GetComponentsInChildren<Collider>().Length;
        Assert.That(afterDamage, Is.LessThanOrEqualTo(Mathf.CeilToInt(beforeDamage * 0.8f) + 1));
        int scorched = 0;
        foreach (Renderer renderer in assembly.GetComponentsInChildren<Renderer>())
            if (renderer.sharedMaterial == Resources.Load<Material>("ScorchedScrap")) scorched++;
        Assert.That(scorched, Is.GreaterThan(0));
        int burning = 0;
        foreach (ParticleSystem system in assembly.GetComponentsInChildren<ParticleSystem>())
        {
            burning++;
            Assert.That(system.main.maxParticles, Is.LessThanOrEqualTo(24));
        }
        Assert.That(burning, Is.InRange(3, 6));
        PlayerController scenePlayer = null;
        foreach (GameObject root in scrapTestScene.GetRootGameObjects())
            if (root.TryGetComponent(out PlayerController found)) scenePlayer = found;
        Assert.That(scenePlayer, Is.Not.Null);
        Assert.That(scenePlayer.GetComponent<PlayerWakeUp>(), Is.Null);
    }

    [UnityTest]
    public IEnumerator AssemblyConstructionIsBudgetedAcrossFramesWithoutExposingPartialGeometry()
    {
        spawnerObject = new GameObject("Incremental assembly test");
        FallingScrapSpawner spawner = spawnerObject.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        effectsMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        FallingScrap result = null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        IEnumerator work = (IEnumerator)typeof(FallingScrapSpawner).GetMethod("BuildPieceCore", flags).Invoke(spawner,
            new object[] { FallingScrap.ScrapSize.ShipWreck, TestPosition, false, effectsMaterial, true,
                (System.Action<FallingScrap>)(piece => result = piece), true });
        IEnumerator scheduled = (IEnumerator)typeof(FallingScrapSpawner)
            .GetMethod("RunBuild", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { work });
        int frames = 0;
        double maximumStep = 0d;
        var timer = new System.Diagnostics.Stopwatch();
        while (true)
        {
            timer.Restart();
            bool more = scheduled.MoveNext();
            timer.Stop();
            maximumStep = System.Math.Max(maximumStep, timer.Elapsed.TotalMilliseconds);
            if (!more) break;
            foreach (MeshRenderer renderer in spawnerObject.GetComponentsInChildren<MeshRenderer>(true))
                Assert.That(renderer.enabled && renderer.gameObject.activeInHierarchy, Is.False,
                    "Only a completed assembly may become visible.");
            frames++;
            yield return scheduled.Current;
        }
        TestContext.WriteLine($"Incremental wreck: {frames} frames, largest generation step {maximumStep:F2} ms");
        Assert.That(frames, Is.GreaterThan(2));
        Assert.That(result, Is.Not.Null);
        Assert.That(result.GetComponent<ScrapRenderBatch>(), Is.Not.Null);
        Assert.That(result.transform.Find("Ship assembly/Entrances").childCount, Is.GreaterThanOrEqualTo(4));
        Assert.That(result.GetComponentsInChildren<Collider>().Length, Is.GreaterThan(100));
    }

    [UnityTest]
    public IEnumerator AssemblyCollisionFollowsPanelsRatherThanSolidCellVolumes()
    {
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.localScale = Vector3.one * 24f;
        pieceObject.transform.position = TestPosition - Vector3.one * 6f;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        System.Type shapeType = typeof(FallingScrapSpawner)
            .GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, "Block");
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)pieceObject.transform, effectsMaterial, shape });
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(FallingScrap.ScrapSize.ShipAssembly, Vector3.one * 24f, 200f, 1);
        typeof(FallingScrapSpawner).GetMethod("ConfigureAssemblyCollision", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)piece, shape });
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(playerObject.GetComponent<PlayerStats>().CurrentHealth, Is.EqualTo(3));
        Assert.That(pieceObject.transform.position.y, Is.LessThan(TestPosition.y - 6f));

        pieceObject.transform.position = TestPosition + new Vector3(6f, 14f, 6f);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(playerObject.GetComponent<PlayerStats>().dead, Is.True);
        yield return null;
        Assert.That(pieceObject == null, Is.True);
    }

    [UnityTest]
    public IEnumerator AssemblyTrailFollowsOccupiedCellsAsItRotates()
    {
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.position = TestPosition + Vector3.up * 100f;
        pieceObject.transform.localScale = new Vector3(36f, 24f, 36f);
        pieceObject.transform.rotation = Quaternion.Euler(25f, 40f, 15f);
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(FallingScrap.ScrapSize.ShipAssembly, pieceObject.transform.localScale, 12f, 1);
        System.Type shapeType = typeof(FallingScrapSpawner)
            .GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        typeof(FallingScrapSpawner).GetMethod("ConfigureAssemblyCollision", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)piece, System.Enum.Parse(shapeType, "LShape") });
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        piece.InitializeEffects(effectsMaterial, 1f);
        trail = (GameObject)typeof(FallingScrap).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(piece);
        Vector3[] centers = (Vector3[])typeof(FallingScrap)
            .GetField("collisionCenters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(piece);
        Assert.That(trail.transform.childCount, Is.EqualTo(centers.Length));
        for (int i = 0; i < centers.Length; i++)
        {
            Transform cell = trail.transform.GetChild(i);
            Assert.That(cell.localPosition, Is.EqualTo(centers[i]));
            Assert.That(cell.Find("Fire").GetComponent<ParticleSystem>().main.startSize.constantMax,
                Is.GreaterThan(20f));
            Vector3 compressionOffset = cell.Find("Compression fire").position - cell.position;
            Assert.That(Vector3.Distance(compressionOffset, Vector3.down * 4.2f), Is.LessThan(0.01f));
        }

        pieceObject.transform.rotation = Quaternion.Euler(60f, 15f, 50f);
        pieceObject.transform.position += Vector3.down * 5f;
        typeof(FallingScrap).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(piece, null);
        Assert.That(Quaternion.Angle(trail.transform.rotation, pieceObject.transform.rotation), Is.LessThan(0.01f));
        foreach (Transform cell in trail.transform)
        {
            Vector3 compressionOffset = cell.Find("Compression fire").position - cell.position;
            Assert.That(Vector3.Distance(compressionOffset, Vector3.down * 4.2f), Is.LessThan(0.01f));
        }
        FallingScrapEffects.StopTrail(trail);
        foreach (ParticleSystem system in trail.GetComponentsInChildren<ParticleSystem>())
            Assert.That(system.isEmitting, Is.False);
        yield return null;
    }

    [UnityTest]
    public IEnumerator AssemblyImpactSpreadsLargerBurstsAcrossItsFootprint()
    {
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        Vector3[] centers = { new Vector3(-12f, 0f, -12f), new Vector3(0f, 0f, -12f),
            new Vector3(12f, 0f, -12f), new Vector3(-12f, 0f, 0f), new Vector3(-12f, 0f, 12f) };
        Vector3 contact = TestPosition + Vector3.up * 20f;
        Quaternion rotation = Quaternion.Euler(0f, 45f, 0f);
        FallingScrapEffects.CreateAssemblyImpact(contact, Vector3.up, contact + Vector3.up * 10f, rotation,
            centers, Vector3.one * 6f, effectsMaterial, 1f);
        explosion = GameObject.Find("Scrap impact explosion");
        Assert.That(explosion, Is.Not.Null);
        Assert.That(explosion.transform.childCount, Is.EqualTo(centers.Length));
        for (int i = 0; i < centers.Length; i++)
        {
            Transform burst = explosion.transform.GetChild(i);
            Vector3 expected = contact + rotation * centers[i] + Vector3.up * 0.05f;
            Assert.That(Vector3.Distance(burst.position, expected), Is.LessThan(0.01f));
            Assert.That(burst.Find("Explosion fire").GetComponent<ParticleSystem>().main.startSize.constantMax,
                Is.GreaterThan(22.5f));
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator AssemblyGroundContactCreatesFootprintSizedImpact()
    {
        Vector3 groundCenter = TestPosition + Vector3.right * 200f;
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = groundCenter + Vector3.down;
        obstacle.transform.localScale = new Vector3(200f, 2f, 200f);
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.position = groundCenter + Vector3.up * 15f;
        pieceObject.transform.localScale = Vector3.one * 24f;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        System.Type shapeType = typeof(FallingScrapSpawner)
            .GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, "Block");
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)pieceObject.transform, effectsMaterial, shape });
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(FallingScrap.ScrapSize.ShipAssembly, Vector3.one * 24f, 200f, 1);
        typeof(FallingScrapSpawner).GetMethod("ConfigureAssemblyCollision", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)piece, shape });
        piece.InitializeEffects(effectsMaterial, 1f);
        trail = (GameObject)typeof(FallingScrap).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(piece);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        explosion = GameObject.Find("Scrap impact explosion");
        Assert.That(explosion, Is.Not.Null);
        Assert.That(explosion.transform.childCount, Is.EqualTo(8));
        foreach (Transform burst in explosion.transform)
            Assert.That(burst.position.y, Is.EqualTo(groundCenter.y + 0.05f).Within(0.02f));
        yield return null;
        Assert.That(pieceObject == null, Is.True);
    }

    [UnityTest]
    public IEnumerator HallwayVariantsHaveFramedWallsAndOpenPassages()
    {
        MethodInfo createHallway = typeof(FallingScrapSpawner)
            .GetMethod("CreateHallway", BindingFlags.Static | BindingFlags.NonPublic);
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        for (int corner = 0; corner < 2; corner++)
        {
            pieceObject = new GameObject("Hallway test");
            pieceObject.transform.position = TestPosition + Vector3.right * 300f;
            pieceObject.transform.localScale = Vector3.one * 7f;
            createHallway.Invoke(null, new object[] { pieceObject.transform, corner == 1, effectsMaterial, false });
            Transform hallway = pieceObject.transform.Find("Hallway structure");
            Assert.That(hallway.childCount, Is.EqualTo(24));
            foreach (Collider part in hallway.GetComponentsInChildren<Collider>())
            {
                Assert.That(part.enabled, Is.False);
                part.enabled = true;
            }
            Physics.SyncTransforms();

            bool Occupied(Vector3 localPosition) => Physics.CheckSphere(
                pieceObject.transform.TransformPoint(localPosition), 0.05f);
            Assert.That(Occupied(Vector3.zero), Is.False);
            Assert.That(Occupied(new Vector3(0f, 0f, 0.455f)), Is.False);
            Assert.That(Occupied(new Vector3(0f, 0f, -0.455f)), Is.EqualTo(corner == 1));
            Assert.That(Occupied(new Vector3(0.455f, 0f, 0f)), Is.EqualTo(corner == 0));
            Assert.That(Occupied(new Vector3(-0.455f, 0f, 0f)), Is.True);
            Assert.That(Occupied(new Vector3(0f, 0.455f, 0f)), Is.True);
            Assert.That(Occupied(new Vector3(0f, -0.455f, 0f)), Is.True);
            Assert.That(Occupied(new Vector3(0.455f, 0.455f, 0f)), Is.True);
            Object.Destroy(pieceObject);
            yield return null;
        }
    }

    [Test]
    public void HeavyFragmentDimensionsMatchWallAndPillar()
    {
        System.Type shapeType = typeof(FallingScrapSpawner)
            .GetNestedType("HeavyFragmentShape", BindingFlags.NonPublic);
        MethodInfo dimensions = typeof(FallingScrapSpawner)
            .GetMethod("HeavyFragmentDimensions", BindingFlags.Static | BindingFlags.NonPublic);
        object wall = System.Enum.Parse(shapeType, "Wall");
        object pillar = System.Enum.Parse(shapeType, "Pillar");
        foreach (float size in new[] { 7f, 12f })
        {
            Assert.That((Vector3)dimensions.Invoke(null, new object[] { size, wall }),
                Is.EqualTo(new Vector3(size, size, size * 0.09f)));
            Assert.That((Vector3)dimensions.Invoke(null, new object[] { size, pillar }),
                Is.EqualTo(new Vector3(1.08f, size, 1.08f)));
        }
    }

    [UnityTest]
    public IEnumerator DamagedHallwaysHaveMissingFramesAndCeiling()
    {
        MethodInfo createHallway = typeof(FallingScrapSpawner)
            .GetMethod("CreateHallway", BindingFlags.Static | BindingFlags.NonPublic);
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        for (int corner = 0; corner < 2; corner++)
        {
            pieceObject = new GameObject("Damaged hallway test");
            createHallway.Invoke(null, new object[] { pieceObject.transform, corner == 1, effectsMaterial, true });
            Transform hallway = pieceObject.transform.Find("Hallway structure");
            Assert.That(hallway.childCount, Is.EqualTo(19));
            Assert.That(hallway.Find("Ceiling"), Is.Null);
            Assert.That(hallway.Find("Floor"), Is.Not.Null);
            Assert.That(hallway.Find("Left wall"), Is.Not.Null);
            Assert.That(hallway.Find(corner == 1 ? "Back wall" : "Right wall"), Is.Not.Null);
            foreach (Collider part in hallway.GetComponentsInChildren<Collider>())
                Assert.That(part.enabled, Is.False);
            Object.Destroy(pieceObject);
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator ScrapStopsAtAnObstacleBeforeThePlayer()
    {
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = TestPosition + Vector3.up * 2f;
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Large);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(playerObject.GetComponent<PlayerStats>().CurrentHealth, Is.EqualTo(3));
        yield return null;
        Assert.That(pieceObject == null, Is.True);
    }

    [UnityTest]
    public IEnumerator FallingScrapDoesNotExpire()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        pieceObject.transform.position = TestPosition + Vector3.up * 100f;
        Time.captureDeltaTime = 1f;
        float startTime = Time.time;
        while (Time.time < startTime + 21f)
            yield return null;

        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        yield return null;
        Assert.That(pieceObject != null, Is.True);
        Assert.That(pieceObject.transform.position.y, Is.LessThan(TestPosition.y + 100f));
    }

    [UnityTest]
    public IEnumerator MissedScrapReleasesSpawnerCapacity()
    {
        spawnerObject = new GameObject("Test Scrap Spawner");
        FallingScrapSpawner spawner = spawnerObject.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        void SetField(string name, object value) =>
            typeof(FallingScrapSpawner).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(spawner, value);
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        SetField("player", playerObject.GetComponent<PlayerStats>());
        SetField("scrapMaterial", effectsMaterial);
        SetField("enableEffects", false);
        SetField("maxActivePieces", 1);
        MethodInfo update = typeof(FallingScrapSpawner).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        update.Invoke(spawner, null);
        FallingScrap missed = spawnerObject.GetComponentInChildren<FallingScrap>();
        Assert.That(missed, Is.Not.Null);
        missed.enabled = false;
        missed.transform.position = TestPosition + Vector3.down * 151f;
        FixedUpdateMethod.Invoke(missed, null);
        yield return null;
        Assert.That(missed == null, Is.True);
        SetField("nextSpawnTime", 0f);
        update.Invoke(spawner, null);
        Assert.That(spawnerObject.GetComponentInChildren<FallingScrap>(), Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator FallingPillarRotatesAndKeepsItsFireUnscaled()
    {
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.position = TestPosition + Vector3.up * 100f;
        Vector3 dimensions = new Vector3(0.63f, 7f, 0.63f);
        pieceObject.transform.localScale = dimensions;
        pieceObject.GetComponent<Collider>().isTrigger = true;
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(FallingScrap.ScrapSize.Large, dimensions, 19f, 1, new Vector3(0f, 0f, 30f));
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        piece.InitializeEffects(effectsMaterial, 1f);
        trail = (GameObject)typeof(FallingScrap).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(piece);
        ParticleSystem fire = trail.transform.Find("Fire").GetComponent<ParticleSystem>();
        Assert.That(trail.transform.lossyScale, Is.EqualTo(Vector3.one));
        Assert.That(fire.main.startSize.constantMax, Is.EqualTo(1.1f * 4.4f * 2.2f * 0.3f).Within(0.001f));
        Quaternion initial = piece.transform.rotation;
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(Quaternion.Angle(initial, piece.transform.rotation), Is.GreaterThan(0.1f));
        Assert.That(piece.transform.position.y, Is.LessThan(TestPosition.y + 100f));
        typeof(FallingScrap).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(piece, null);
        Assert.That(trail.transform.position, Is.EqualTo(piece.transform.position));
        Assert.That(trail.transform.rotation, Is.EqualTo(Quaternion.identity));
        Assert.That(trail.transform.lossyScale, Is.EqualTo(Vector3.one));
        Object.Destroy(pieceObject);
        yield return null;
        Assert.That(fire.isEmitting, Is.False);
    }

    [UnityTest]
    public IEnumerator ScrapCollisionRemovesBothContactPartsAndCanDestroyBothAssembliesInAir()
    {
        FallingScrap MakeAssembly(GameObject root)
        {
            root.transform.position = TestPosition + Vector3.up * 100f;
            GameObject structure = new GameObject("Scrap structure");
            structure.transform.SetParent(root.transform, false);
            for (int i = 0; i < 2; i++)
            {
                GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.transform.SetParent(structure.transform, false);
                part.transform.localPosition = Vector3.right * (i == 0 ? -0.3f : 0.3f);
                part.transform.localScale = Vector3.one * 0.4f;
            }
            FallingScrap scrap = root.AddComponent<FallingScrap>();
            scrap.enabled = false;
            scrap.Initialize(FallingScrap.ScrapSize.Large, Vector3.one, 19f, 1);
            typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(scrap, 0f);
            return scrap;
        }
        pieceObject = new GameObject("Colliding assembly A");
        obstacle = new GameObject("Colliding assembly B");
        FallingScrap a = MakeAssembly(pieceObject);
        FallingScrap b = MakeAssembly(obstacle);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(a, null);
        Assert.That(pieceObject.transform.Find("Scrap structure").childCount, Is.EqualTo(1));
        Assert.That(obstacle.transform.Find("Scrap structure").childCount, Is.EqualTo(1));
        Assert.That(pieceObject.transform.position.y, Is.LessThan(TestPosition.y + 100f));
        foreach (FallingScrap scrap in new[] { a, b })
            typeof(FallingScrap).GetField("nextScrapImpactAt", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(scrap, 0f);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(a, null);
        Assert.That(pieceObject.transform.Find("Scrap structure").childCount, Is.EqualTo(0));
        Assert.That(obstacle.transform.Find("Scrap structure").childCount, Is.EqualTo(0));
        yield return null;
        Assert.That(pieceObject == null && obstacle == null, Is.True);
    }

    [UnityTest]
    public IEnumerator DetachedPhysicsMetalCanBeDestroyedByMoreFallingScrap()
    {
        pieceObject = new GameObject("Physical breakaway source");
        pieceObject.transform.position = TestPosition + Vector3.up * 100f;
        GameObject structure = new GameObject("Scrap structure");
        structure.transform.SetParent(pieceObject.transform, false);
        GameObject metal = GameObject.CreatePrimitive(PrimitiveType.Cube);
        metal.transform.SetParent(structure.transform, false);
        metal.transform.localScale = Vector3.one * 0.4f;
        GameObject remaining = GameObject.CreatePrimitive(PrimitiveType.Cube);
        remaining.transform.SetParent(structure.transform, false);
        remaining.transform.localPosition = Vector3.right * 3f;
        FallingScrap source = pieceObject.AddComponent<FallingScrap>();
        source.enabled = false;
        source.Initialize(FallingScrap.ScrapSize.Large, Vector3.one * 4f, 19f, 1);
        typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(source, 1f);
        Physics.SyncTransforms();
        typeof(FallingScrap).GetMethod("BreakOff", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(source, new object[] { metal.GetComponent<Collider>(), metal.transform.position });
        ScrapPhysicsFragment fragment = metal.GetComponent<ScrapPhysicsFragment>();
        Assert.That(fragment, Is.Not.Null);
        Assert.That(metal.transform.parent, Is.Null);
        Assert.That(metal.GetComponent<Rigidbody>().isKinematic, Is.False);
        Assert.That(metal.GetComponent<Collider>().isTrigger, Is.False);
        fragment.TakeDamage(0, null);
        Assert.That(metal.GetComponent<Collider>().enabled, Is.True);
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = metal.transform.position;
        obstacle.transform.localScale = Vector3.one * 0.1f;
        obstacle.GetComponent<Collider>().isTrigger = true;
        FallingScrap attacker = obstacle.AddComponent<FallingScrap>();
        attacker.enabled = false;
        attacker.Initialize(FallingScrap.ScrapSize.Small, Vector3.one * 0.1f, 24f, 1);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(attacker, null);
        Assert.That(metal.GetComponent<Collider>().enabled, Is.True);
        yield return null;
        Assert.That(obstacle == null, Is.True);
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = metal.transform.position;
        obstacle.transform.localScale = Vector3.one * 0.1f;
        attacker = obstacle.AddComponent<FallingScrap>();
        attacker.enabled = false;
        attacker.Initialize(FallingScrap.ScrapSize.Medium, Vector3.one * 0.1f, 24f, 1);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(attacker, null);
        Assert.That(metal.GetComponent<Collider>().enabled, Is.False);
        Assert.That(structure.transform.childCount, Is.EqualTo(1));
        yield return null;
        Assert.That(metal == null, Is.True);
    }

    [UnityTest]
    public IEnumerator AtomicScrapOnBothSidesFadesAfterImpact()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        pieceObject.transform.position = TestPosition + Vector3.up * 10f;
        pieceObject.AddComponent<BoxCollider>().isTrigger = true;
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = TestPosition + Vector3.up * 8f;
        obstacle.GetComponent<Collider>().isTrigger = true;
        FallingScrap other = obstacle.AddComponent<FallingScrap>();
        other.enabled = false;
        other.Initialize(FallingScrap.ScrapSize.Medium, Vector3.one, 1f, 1);
        Physics.SyncTransforms();

        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(obstacle.GetComponent<Collider>().enabled, Is.False);
        Material fading = obstacle.GetComponent<Renderer>().sharedMaterial;
        float initialAlpha = fading.GetColor("_BaseColor").a;
        yield return null;
        Assert.That(obstacle != null, Is.True);
        Assert.That(pieceObject != null, Is.True);
        float impactHeight = pieceObject.transform.position.y;
        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(pieceObject.transform.position.y, Is.EqualTo(impactHeight));
        Assert.That(pieceObject.GetComponent<Collider>().enabled, Is.False);
        yield return new WaitForSeconds(0.5f);
        Assert.That(fading.GetColor("_BaseColor").a, Is.LessThan(initialAlpha));
        float timeout = Time.time + 4f;
        while (obstacle != null && Time.time < timeout)
            yield return null;
        Assert.That(obstacle == null, Is.True);
    }

    [UnityTest]
    public IEnumerator ScrapImpactBreaksOnlyOneSectionOfSolidDebris()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        pieceObject.transform.position = TestPosition + Vector3.up * 10f;
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = pieceObject.transform.position;
        FallingScrap other = obstacle.AddComponent<FallingScrap>();
        other.enabled = false;
        other.Initialize(FallingScrap.ScrapSize.Large, Vector3.one, 1f, 1);
        typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(other, 0f);
        Physics.SyncTransforms();

        FixedUpdateMethod.Invoke(piece, null);
        Transform structure = obstacle.transform.Find("Scrap structure");
        Assert.That(structure, Is.Not.Null);
        Assert.That(structure.childCount, Is.EqualTo(3));
        Assert.That(obstacle.GetComponent<Collider>().enabled, Is.False);
        float missingX = 0f;
        for (int i = 0; i < 4; i++)
        {
            float x = -0.5f + (i + 0.5f) * 0.25f;
            bool present = false;
            foreach (Transform section in structure)
                present |= Mathf.Abs(section.localPosition.x - x) < 0.001f;
            if (!present) missingX = x;
        }
        spawnerObject = new GameObject("Following scrap");
        spawnerObject.transform.position = obstacle.transform.position + new Vector3(missingX, 2f, 0f);
        FallingScrap following = spawnerObject.AddComponent<FallingScrap>();
        following.enabled = false;
        following.Initialize(FallingScrap.ScrapSize.Small, Vector3.one * 0.08f, 200f, 1);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(following, null);
        Assert.That(spawnerObject.transform.position.y, Is.LessThan(obstacle.transform.position.y));
        Assert.That(structure.childCount, Is.EqualTo(3), "The missing section must not leave a collision proxy.");
        yield return null;
        Assert.That(obstacle != null, Is.True);
        Assert.That(pieceObject != null, Is.True);
        yield return new WaitForSeconds(3f);
    }

    [UnityTest]
    public IEnumerator HollowScrapDoesNotBreakOtherScrapInsideItsEmptySpace()
    {
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.position = TestPosition + Vector3.up * 30f;
        pieceObject.transform.localScale = Vector3.one * 7f;
        pieceObject.GetComponent<Collider>().isTrigger = true;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateHallway", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { pieceObject.transform, false, effectsMaterial, false });
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(FallingScrap.ScrapSize.Large, Vector3.one * 7f, 1f, 1);
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = pieceObject.transform.position;
        obstacle.transform.localScale = Vector3.one * 0.2f;
        obstacle.GetComponent<Collider>().isTrigger = true;
        FallingScrap other = obstacle.AddComponent<FallingScrap>();
        other.enabled = false;
        other.Initialize(FallingScrap.ScrapSize.Small, Vector3.one * 0.2f, 1f, 1);
        Physics.SyncTransforms();

        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(obstacle.GetComponent<Collider>().enabled, Is.True);
        Assert.That(obstacle.GetComponent("ScrapBreakaway"), Is.Null);
        yield return null;
    }

    [UnityTest]
    public IEnumerator EmbeddedSolidScrapKeepsRemainingSectionsSolid()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        pieceObject.transform.position = TestPosition + Vector3.up * 10f;
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = pieceObject.transform.position;
        FallingScrap other = obstacle.AddComponent<FallingScrap>();
        other.enabled = false;
        other.Initialize(FallingScrap.ScrapSize.Large, Vector3.one, 1f, 1);
        typeof(FallingScrap).GetField("impacted", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(other, true);
        Physics.SyncTransforms();

        FixedUpdateMethod.Invoke(piece, null);
        Transform structure = obstacle.transform.Find("Scrap structure");
        Assert.That(structure.childCount, Is.EqualTo(3));
        foreach (Collider part in structure.GetComponentsInChildren<Collider>())
        {
            Assert.That(part.enabled, Is.True);
            Assert.That(part.isTrigger, Is.False);
        }
        yield return new WaitForSeconds(3f);
    }

    [UnityTest]
    public IEnumerator SmallScrapDisappearsWithoutChippingHallway()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Small);
        pieceObject.transform.position = TestPosition + Vector3.up * 36f;
        pieceObject.AddComponent<BoxCollider>().isTrigger = true;
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = TestPosition + Vector3.up * 30f;
        obstacle.transform.localScale = Vector3.one * 7f;
        obstacle.GetComponent<Collider>().isTrigger = true;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateHallway", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { obstacle.transform, false, effectsMaterial, false });
        Transform hallway = obstacle.transform.Find("Hallway structure");
        int originalCount = hallway.childCount;
        Transform ceiling = hallway.Find("Ceiling");
        FallingScrap other = obstacle.AddComponent<FallingScrap>();
        other.enabled = false;
        other.Initialize(FallingScrap.ScrapSize.Large, Vector3.one * 7f, 1f, 1);
        typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(other, 0f);
        Physics.SyncTransforms();

        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(hallway.childCount, Is.EqualTo(originalCount));
        Assert.That(ceiling.parent, Is.EqualTo(hallway));
        Assert.That(ceiling.GetComponent<Collider>().enabled, Is.True);
        Assert.That(ceiling.GetComponent("ScrapBreakaway"), Is.Null);
        Assert.That(pieceObject.GetComponent<Collider>().enabled, Is.False);
        float height = obstacle.transform.position.y;
        FixedUpdateMethod.Invoke(other, null);
        Assert.That(obstacle.transform.position.y, Is.LessThan(height));
        yield return null;
        Assert.That(ceiling != null, Is.True);
        Assert.That(pieceObject == null, Is.True);
        Assert.That(obstacle != null, Is.True);
    }

    [UnityTest]
    public IEnumerator MediumScrapNeedsTwoHitsToChipAnAssemblyPanel()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        pieceObject.transform.position = TestPosition + new Vector3(-6f, 44f, -6f);
        pieceObject.AddComponent<BoxCollider>().isTrigger = true;
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = TestPosition + Vector3.up * 30f;
        obstacle.transform.localScale = Vector3.one * 24f;
        obstacle.GetComponent<Collider>().isTrigger = true;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        System.Type shapeType = typeof(FallingScrapSpawner)
            .GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
        object shape = System.Enum.Parse(shapeType, "Block");
        typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)obstacle.transform, effectsMaterial, shape });
        Transform assembly = obstacle.transform.Find("Ship assembly");
        int originalCount = assembly.childCount;
        FallingScrap other = obstacle.AddComponent<FallingScrap>();
        other.enabled = false;
        other.Initialize(FallingScrap.ScrapSize.ShipAssembly, Vector3.one * 24f, 1f, 1);
        typeof(FallingScrapSpawner).GetMethod("ConfigureAssemblyCollision", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { (object)other, shape });
        Physics.SyncTransforms();

        FixedUpdateMethod.Invoke(piece, null);
        Assert.That(assembly.childCount, Is.EqualTo(originalCount));
        var damaged = (Dictionary<Collider, int>)typeof(FallingScrap)
            .GetField("partDamage", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(other);
        Assert.That(damaged.Count, Is.EqualTo(1));
        Collider panel = null;
        foreach (Collider part in damaged.Keys) panel = part;
        Assert.That(panel.name, Is.EqualTo("Panel"));
        typeof(FallingScrap).GetMethod("BreakOff", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(other, new object[] { panel, panel.transform.position });
        Assert.That(assembly.childCount, Is.EqualTo(originalCount - 1));
        Assert.That(obstacle != null, Is.True);
        yield return new WaitForSeconds(3f);
    }

    [UnityTest]
    public IEnumerator BothAssemblySizesRequireTwoHitsPerPartAndCanDisintegrateInAir()
    {
        foreach (var size in new[] { FallingScrap.ScrapSize.ShipAssembly, FallingScrap.ScrapSize.ShipWreck })
        {
            pieceObject = new GameObject("Two-hit assembly");
            pieceObject.transform.position = TestPosition + Vector3.up * 100f;
            GameObject structure = new GameObject("Ship assembly");
            structure.transform.SetParent(pieceObject.transform, false);
            for (int i = 0; i < 2; i++)
            {
                GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.transform.SetParent(structure.transform, false);
                part.transform.localPosition = Vector3.right * i;
            }
            FallingScrap scrap = pieceObject.AddComponent<FallingScrap>();
            scrap.enabled = false;
            scrap.Initialize(size, Vector3.one * 2f, 12f, 1);
            typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(scrap, 0f);
            MethodInfo breakOff = typeof(FallingScrap).GetMethod("BreakOff", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int remaining = 2; remaining > 0; remaining--)
            {
                Collider part = structure.transform.GetChild(0).GetComponent<Collider>();
                breakOff.Invoke(scrap, new object[] { part, part.transform.position });
                Assert.That(structure.transform.childCount, Is.EqualTo(remaining));
                Assert.That(part.enabled, Is.True);
                breakOff.Invoke(scrap, new object[] { part, part.transform.position });
                Assert.That(structure.transform.childCount, Is.EqualTo(remaining - 1));
                Object.Destroy(part.gameObject);
            }
            yield return null;
            Assert.That(pieceObject == null, Is.True);
        }
    }

    [UnityTest]
    public IEnumerator FallingScrapDoesNotDestroyScrapBehindAnObstacle()
    {
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        pieceObject.transform.position = TestPosition + Vector3.up * 10f;
        spawnerObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        spawnerObject.transform.position = TestPosition + Vector3.up * 8.5f;
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = TestPosition + Vector3.up * 7f;
        FallingScrap other = obstacle.AddComponent<FallingScrap>();
        other.enabled = false;
        other.Initialize(FallingScrap.ScrapSize.Large, Vector3.one, 1f, 1);
        Physics.SyncTransforms();

        FixedUpdateMethod.Invoke(piece, null);
        yield return null;
        Assert.That(pieceObject == null, Is.True);
        Assert.That(obstacle != null, Is.True);
        Assert.That(obstacle.GetComponent<Collider>().enabled, Is.True);
    }

    [UnityTest]
    public IEnumerator LandedDudBarrelUsesGroundFlamesAndStopsThemWhenDestroyed()
    {
        effectsMaterial = new Material(Resources.Load<Shader>("ScrapParticles"));
        obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = TestPosition + Vector3.down * 0.5f;
        obstacle.transform.localScale = new Vector3(20f, 1f, 20f);
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pieceObject.transform.SetPositionAndRotation(TestPosition + new Vector3(4f, 2f, 0f), Quaternion.identity);
        pieceObject.transform.localScale = new Vector3(0.9f, 0.7f, 0.9f);
        FlamingBarrel barrel = pieceObject.AddComponent<FlamingBarrel>();
        barrel.Initialize(false, 30f, 2f, effectsMaterial, 1f, TestPosition.y - 100f, false);
        FieldInfo ground = typeof(FlamingBarrel).GetField("groundFire", BindingFlags.Instance | BindingFlags.NonPublic);
        explosion = (GameObject)typeof(FlamingBarrel).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(barrel);
        Physics.SyncTransforms();
        Time.captureDeltaTime = 1f / 60f;
        float until = Time.time + 3f;
        while (Time.time < until && ground.GetValue(barrel) == null)
            yield return null;
        trail = (GameObject)ground.GetValue(barrel);
        Assert.That(trail, Is.Not.Null,
            $"A landed burning barrel must switch to ground fire. Position: {pieceObject.transform.position}, " +
            $"velocity: {pieceObject.GetComponent<Rigidbody>().linearVelocity}, " +
            $"armed: {typeof(FlamingBarrel).GetField("armed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(barrel)}.");
        Assert.That(typeof(FlamingBarrel).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(barrel), Is.Null);
        ParticleSystem flames = trail.transform.Find("Ground flames").GetComponent<ParticleSystem>();
        Assert.That(flames.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.SameAs(Resources.Load<Material>("ChemicalFire")));
        Assert.That(pieceObject.transform.Find("Chemical ooze leak"), Is.Not.Null);
        Assert.That(trail.transform.Find("Chemical ooze puddle"), Is.Not.Null);
        Assert.That(trail.transform.Find("Chemical ooze puddle").GetComponent<Renderer>().sharedMaterial,
            Is.SameAs(Resources.Load<Material>("ChemicalOoze")));
        Assert.That(trail.transform.Find("Ground smoke").GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.SameAs(effectsMaterial));
        flames.Simulate(0.4f, false, false);
        Assert.That(flames.particleCount, Is.GreaterThan(0));
        Assert.That(flames.noise.enabled, Is.True);
        Rigidbody body = pieceObject.GetComponent<Rigidbody>();
        body.isKinematic = true;
        pieceObject.transform.position += Vector3.right * 2f;
        typeof(FlamingBarrel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(barrel, null);
        Assert.That(trail.transform.position.x, Is.EqualTo(pieceObject.transform.position.x).Within(0.05f));
        Assert.That(trail.transform.position.y, Is.EqualTo(TestPosition.y + 0.04f).Within(0.05f));
        ParticleSystem[] systems = trail.GetComponentsInChildren<ParticleSystem>();
        Object.Destroy(pieceObject);
        yield return null;
        foreach (ParticleSystem system in systems) Assert.That(system.isEmitting, Is.False);
        until = Time.time + 2.6f;
        while (Time.time < until) yield return null;
        Assert.That(trail == null, Is.True);
    }

    [UnityTest]
    public IEnumerator ImpactProducesAnExplosionAndLetsTheTrailFade()
    {
        Shader shader = Shader.Find("Hidden/Internal-Colored");
        Assert.That(shader, Is.Not.Null);
        effectsMaterial = new Material(shader);
        FallingScrap piece = CreatePiece(FallingScrap.ScrapSize.Medium);
        piece.InitializeEffects(effectsMaterial, 1f);
        trail = (GameObject)typeof(FallingScrap).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(piece);
        ParticleSystem[] trailSystems = trail.GetComponentsInChildren<ParticleSystem>();
        Assert.That(trailSystems.Length, Is.EqualTo(2));
        foreach (ParticleSystem system in trailSystems)
            system.Simulate(0.3f, false, false);
        Assert.That(trailSystems[0].particleCount, Is.GreaterThan(0));
        Assert.That(trailSystems[1].particleCount, Is.GreaterThan(0),
            $"Smoke time: {trailSystems[1].time}, emitting: {trailSystems[1].isEmitting}, rate: {trailSystems[1].emission.rateOverTime.constant}");

        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        explosion = GameObject.Find("Scrap impact explosion");
        Assert.That(explosion, Is.Not.Null);
        Assert.That(explosion.transform.position.y, Is.EqualTo(TestPosition.y + 0.55f).Within(0.1f));
        Assert.That(trail.transform.parent, Is.Null);
        Assert.That(trailSystems[0].isEmitting, Is.False);
        ParticleSystem[] impactSystems = explosion.GetComponentsInChildren<ParticleSystem>();
        Assert.That(impactSystems.Length, Is.EqualTo(3));
        foreach (ParticleSystem system in impactSystems)
            system.Simulate(0.1f, false, false);
        Assert.That(impactSystems[0].particleCount, Is.GreaterThan(0));
        Assert.That(impactSystems[1].particleCount, Is.GreaterThan(0));
        Assert.That(impactSystems[2].particleCount, Is.GreaterThan(0));
        float finishTime = Time.time + 3f;
        while (Time.time < finishTime)
            yield return null;
        Assert.That(trail == null, Is.True);
        Assert.That(explosion == null, Is.True);
    }

    [UnityTest]
    public IEnumerator LargeScrapHasLargerFlamesAndAForwardCompressionFireball()
    {
        yield return CheckHeavyScrapFlames(FallingScrap.ScrapSize.Large, 10f);
    }

    [UnityTest]
    public IEnumerator GiantScrapHasEvenLargerFlamesAndAForwardCompressionFireball()
    {
        yield return CheckHeavyScrapFlames(FallingScrap.ScrapSize.Giant, 18f);
    }

    private IEnumerator CheckHeavyScrapFlames(FallingScrap.ScrapSize size, float minimumFlameSize)
    {
        Shader shader = Shader.Find("Hidden/Internal-Colored");
        Assert.That(shader, Is.Not.Null);
        effectsMaterial = new Material(shader);
        FallingScrap piece = CreatePiece(size);
        pieceObject.transform.rotation = Quaternion.Euler(35f, 60f, 20f);
        piece.InitializeEffects(effectsMaterial, 1f);
        trail = (GameObject)typeof(FallingScrap).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(piece);
        ParticleSystem fire = trail.transform.Find("Fire").GetComponent<ParticleSystem>();
        ParticleSystem compression = trail.transform.Find("Compression fire").GetComponent<ParticleSystem>();
        Assert.That(fire.main.startSize.constantMax, Is.GreaterThan(minimumFlameSize));
        Assert.That(compression.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.Local));
        Assert.That(compression.shape.shapeType, Is.EqualTo(ParticleSystemShapeType.Sphere));
        Assert.That(compression.transform.position.y, Is.LessThan(piece.transform.position.y));
        Assert.That(compression.transform.position.x, Is.EqualTo(piece.transform.position.x).Within(0.001f));
        Assert.That(compression.transform.position.z, Is.EqualTo(piece.transform.position.z).Within(0.001f));
        compression.Simulate(0.3f, false, false);
        Assert.That(compression.particleCount, Is.GreaterThan(0));
        piece.transform.position += Vector3.down * 2f;
        typeof(FallingScrap).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(piece, null);
        Assert.That(compression.transform.position.y, Is.LessThan(piece.transform.position.y));
        FallingScrapEffects.StopTrail(trail);
        Assert.That(compression.isEmitting, Is.False);
        float finishTime = Time.time + 3f;
        while (Time.time < finishTime)
            yield return null;
        Assert.That(trail == null, Is.True);
    }

    [UnityTest]
    public IEnumerator LargeTerrainImpactCreatesRuntimeCraterAndEmbeddedDebris()
    {
        yield return CheckHeavyTerrainImpact(FallingScrap.ScrapSize.Large, 13.2f, 8f);
    }

    [UnityTest]
    public IEnumerator GiantTerrainImpactCreatesLargerCraterAndEmbeddedDebris()
    {
        yield return CheckHeavyTerrainImpact(FallingScrap.ScrapSize.Giant, 22.5f, 7f);
    }

    [UnityTest]
    public IEnumerator ShipAssemblyImpactEmbedsItsModulesInLargerCrater()
    {
        yield return CheckHeavyTerrainImpact(FallingScrap.ScrapSize.ShipAssembly, 33f, 5.5f);
    }

    private IEnumerator CheckHeavyTerrainImpact(FallingScrap.ScrapSize size, float explosionSize, float craterFloor)
    {
        terrainData = new TerrainData { heightmapResolution = 65, size = new Vector3(64f, 20f, 64f) };
        float[,] heights = new float[65, 65];
        for (int z = 0; z < 65; z++)
        for (int x = 0; x < 65; x++)
            heights[z, x] = 0.5f;
        terrainData.SetHeights(0, 0, heights);
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.transform.position = TestPosition + new Vector3(100f, 0f, 0f);
        Vector3 terrainOrigin = terrainObject.transform.position;
        Terrain terrain = terrainObject.GetComponent<Terrain>();
        TerrainCollider ground = terrainObject.GetComponent<TerrainCollider>();
        NavMeshSurface surface = terrainObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        NavMeshData originalNavMesh = surface.navMeshData;
        navigationData = originalNavMesh;
        Assert.That(originalNavMesh, Is.Not.Null);

        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.GetComponent<Collider>().enabled = false;
        pieceObject.transform.position = terrainObject.transform.position + new Vector3(32f, 13f, 32f);
        float pieceSize = size == FallingScrap.ScrapSize.ShipAssembly ? 24f :
            size == FallingScrap.ScrapSize.Giant ? 12f : 7f;
        pieceObject.transform.localScale = Vector3.one * pieceSize;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        if (size == FallingScrap.ScrapSize.ShipAssembly)
        {
            System.Type shapeType = typeof(FallingScrapSpawner)
                .GetNestedType("ShipAssemblyShape", BindingFlags.NonPublic);
            typeof(FallingScrapSpawner).GetMethod("CreateShipAssembly", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new[] { (object)pieceObject.transform, effectsMaterial, System.Enum.Parse(shapeType, "Block") });
        }
        else
            typeof(FallingScrapSpawner).GetMethod("CreateHallway", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { pieceObject.transform, false, effectsMaterial, false });
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(size, Vector3.one * pieceSize, 200f, 1);
        piece.InitializeEffects(effectsMaterial, 1f);
        trail = (GameObject)typeof(FallingScrap).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(piece);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);

        Assert.That(GameObject.Find("Scrap impact explosion"), Is.Null);
        Assert.That(terrain.terrainData, Is.SameAs(terrainData));
        Vector3 contact = piece.transform.position;
        typeof(FallingScrap).GetMethod("AdvancePenetration", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(piece, new object[] { 0.0005f });
        Assert.That(piece.transform.position.y, Is.LessThan(contact.y));
        Assert.That(GameObject.Find("Scrap impact explosion"), Is.Null);
        typeof(FallingScrap).GetMethod("AdvancePenetration", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(piece, new object[] { 1f });
        explosion = GameObject.Find("Scrap impact explosion");
        Assert.That(explosion, Is.Not.Null);
        ParticleSystem impactFire = explosion.transform.Find("Explosion fire").GetComponent<ParticleSystem>();
        Assert.That(impactFire.main.startSize.constantMax, Is.EqualTo(explosionSize).Within(0.01f));
        Assert.That(trail.transform.parent, Is.Null);
        Assert.That(pieceObject.name, Is.EqualTo("Embedded ship debris"));
        Assert.That(pieceObject.GetComponent<Collider>().enabled, Is.False);
        string structureName = size == FallingScrap.ScrapSize.ShipAssembly ? "Ship assembly" : "Hallway structure";
        foreach (Collider wallCollider in pieceObject.transform.Find(structureName).GetComponentsInChildren<Collider>())
        {
            Assert.That(wallCollider.enabled, Is.True);
            Assert.That(wallCollider.isTrigger, Is.False);
        }
        Assert.That(pieceObject.GetComponent<NavMeshObstacle>(), Is.Null);
        Assert.That(terrain.terrainData, Is.Not.SameAs(terrainData));
        Assert.That(ground.terrainData, Is.SameAs(terrain.terrainData));
        Assert.That(terrainData.GetHeight(32, 32), Is.EqualTo(10f).Within(0.01f));
        Vector3 craterOffset = explosion.transform.position - (terrainOrigin + new Vector3(32f, 10f, 32f));
        if (size == FallingScrap.ScrapSize.ShipAssembly)
            craterFloor = pieceObject.transform.position.y - terrainOrigin.y - pieceSize * 0.5f;
        float craterRadius = size == FallingScrap.ScrapSize.ShipAssembly ? 22f :
            size == FallingScrap.ScrapSize.Giant ? 15f : 9f;
        float bowl = Mathf.Clamp01(1f -
                                   (craterOffset.x * craterOffset.x + craterOffset.z * craterOffset.z) /
                                   (craterRadius * craterRadius));
        float expectedHeight = 10f - (10f - craterFloor) * bowl * bowl;
        Assert.That(terrain.terrainData.GetHeight(32, 32) + terrainObject.transform.position.y - terrainOrigin.y,
            Is.EqualTo(expectedHeight).Within(0.01f));
        Assert.That(terrain.terrainData.GetHeight(0, 0) + terrainObject.transform.position.y - terrainOrigin.y,
            Is.EqualTo(10f).Within(0.01f));
        Time.captureDeltaTime = 1f / 60f;
        piece.enabled = true;
        float settleTime = Time.time + 0.7f;
        while (Time.time < settleTime)
            yield return null;
        float craterHeight = terrain.SampleHeight(pieceObject.transform.position) + terrainObject.transform.position.y;
        Assert.That(pieceObject.transform.position.y - craterHeight,
            Is.EqualTo(pieceSize * 0.5f * (size == FallingScrap.ScrapSize.ShipAssembly ? 1f : 0.15f)).Within(0.02f));

        Assert.That(surface.navMeshData, Is.SameAs(originalNavMesh));
        Object.Destroy(pieceObject);
        Object.Destroy(terrainObject.GetComponent<ScrapImpactTerrain>());
        yield return null;
        Assert.That(terrain.terrainData, Is.SameAs(terrainData));
        Assert.That(ground.terrainData, Is.SameAs(terrainData));
        Assert.That(surface.navMeshData, Is.SameAs(originalNavMesh));
    }

    [UnityTest]
    public IEnumerator RaisedWallJunctionsCollideBeyondTheOriginalWallThickness()
    {
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.position = TestPosition + Vector3.right * 200f;
        pieceObject.transform.localScale = new Vector3(7f, 7f, 0.63f);
        pieceObject.GetComponent<Renderer>().enabled = false;
        pieceObject.GetComponent<Collider>().isTrigger = true;
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        typeof(FallingScrapSpawner).GetMethod("CreateFramedTile", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { pieceObject.transform, "Scrap structure", Vector3.zero,
                Quaternion.Euler(90f, 0f, 0f), Vector3.one, 0.09f, effectsMaterial });
        FallingScrap scrap = pieceObject.AddComponent<FallingScrap>();
        scrap.enabled = false;
        scrap.Initialize(FallingScrap.ScrapSize.Large, pieceObject.transform.localScale, 19f, 1);
        obstacle = new GameObject("Obstacle touching only the raised junction");
        obstacle.transform.position = pieceObject.transform.position + new Vector3(3.185f, 3.185f, 0.4f);
        obstacle.AddComponent<BoxCollider>().size = Vector3.one * 0.02f;
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(scrap, null);
        Assert.That((bool)typeof(FallingScrap).GetField("impacted", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(scrap), Is.True);
        yield return null;
        Assert.That(pieceObject == null, Is.True);
    }

    [UnityTest]
    public IEnumerator WreckDescendsBeforeCrateringAndExploding()
    {
        terrainData = new TerrainData { heightmapResolution = 65, size = new Vector3(256f, 100f, 256f) };
        var heights = new float[65, 65];
        for (int z = 0; z < 65; z++)
        for (int x = 0; x < 65; x++) heights[z, x] = 0.5f;
        terrainData.SetHeights(0, 0, heights);
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.transform.position = TestPosition + Vector3.right * 200f;
        Terrain ground = terrainObject.GetComponent<Terrain>();
        Vector3 surface = terrainObject.transform.position + new Vector3(128f, 50f, 128f);
        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.localScale = new Vector3(96f, 48f, 48f);
        pieceObject.transform.position = surface + Vector3.up * 24f;
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(FallingScrap.ScrapSize.ShipWreck, pieceObject.transform.localScale, 8f, 1);
        effectsMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        piece.InitializeEffects(effectsMaterial, 1f);
        trail = (GameObject)typeof(FallingScrap).GetField("trail", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(piece);
        typeof(FallingScrap).GetMethod("Impact", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(piece, new object[] { terrainObject.GetComponent<TerrainCollider>(), surface + Vector3.right * 48f,
                Vector3.up, pieceObject.transform.position });
        MethodInfo descend = typeof(FallingScrap).GetMethod("AdvancePenetration", BindingFlags.Instance | BindingFlags.NonPublic);
        descend.Invoke(piece, new object[] { 0.5f });
        Assert.That(pieceObject.transform.position.y, Is.EqualTo(surface.y + 20f).Within(0.01f));
        Assert.That(ground.terrainData, Is.SameAs(terrainData));
        Assert.That(GameObject.Find("Scrap impact explosion"), Is.Null);
        descend.Invoke(piece, new object[] { 2.1f });
        Assert.That(pieceObject.transform.position.y, Is.EqualTo(surface.y + 14.4f).Within(0.01f));
        explosion = GameObject.Find("Scrap impact explosion");
        Assert.That(explosion, Is.Not.Null);
        Assert.That(ground.SampleHeight(surface) + ground.transform.position.y, Is.EqualTo(surface.y - 9.6f).Within(0.01f));
        typeof(FallingScrap).GetMethod("AdvanceEmbedding", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(piece, new object[] { 0.6f });
        Assert.That(pieceObject.transform.position.y, Is.EqualTo(surface.y + 14.4f).Within(0.01f));
        yield return null;
    }

    [UnityTest]
    public IEnumerator RotatedLargeFragmentSettlesSmoothlyIntoCrater()
    {
        yield return CheckRotatedHeavyFragment(FallingScrap.ScrapSize.Large, new Vector3(7f, 2.6f, 6f));
    }

    [UnityTest]
    public IEnumerator RotatedGiantFragmentSettlesSmoothlyIntoCrater()
    {
        yield return CheckRotatedHeavyFragment(FallingScrap.ScrapSize.Giant, new Vector3(12f, 4.5f, 10f));
    }

    private IEnumerator CheckRotatedHeavyFragment(FallingScrap.ScrapSize size, Vector3 dimensions)
    {
        terrainData = new TerrainData { heightmapResolution = 65, size = new Vector3(64f, 20f, 64f) };
        float[,] heights = new float[65, 65];
        for (int z = 0; z < 65; z++)
        for (int x = 0; x < 65; x++)
            heights[z, x] = 0.5f;
        terrainData.SetHeights(0, 0, heights);
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.transform.position = TestPosition + new Vector3(100f, 0f, 0f);
        Terrain terrain = terrainObject.GetComponent<Terrain>();

        pieceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieceObject.transform.localScale = dimensions;
        pieceObject.transform.rotation = Quaternion.Euler(65f, 40f, 30f);
        pieceObject.GetComponent<Collider>().enabled = false;
        Vector3 center = terrainObject.transform.position + new Vector3(32f, 25f, 32f);
        pieceObject.transform.position = center;
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(size, dimensions, 200f, 1);
        Physics.SyncTransforms();
        for (int i = 0; i < 20 && pieceObject.name != "Embedded ship debris"; i++)
            FixedUpdateMethod.Invoke(piece, null);
        Assert.That(pieceObject.name, Is.EqualTo("Embedded ship debris"));
        Assert.That(pieceObject.GetComponent<Collider>().isTrigger, Is.False);

        Vector3 extents = dimensions * 0.5f;
        Quaternion rotation = pieceObject.transform.rotation;
        float verticalExtent = Mathf.Abs((rotation * Vector3.right).y) * extents.x
                               + Mathf.Abs((rotation * Vector3.up).y) * extents.y
                               + Mathf.Abs((rotation * Vector3.forward).y) * extents.z;
        float groundHeight = terrain.SampleHeight(pieceObject.transform.position) + terrainObject.transform.position.y;
        float contactHeight = terrainObject.transform.position.y + 10f + verticalExtent;
        float targetHeight = groundHeight + verticalExtent * 0.15f;
        float startHeight = pieceObject.transform.position.y;
        Assert.That(startHeight, Is.LessThan(contactHeight - verticalExtent * 0.5f),
            "The fragment must descend well past its first ground contact before settling.");
        Assert.That(startHeight, Is.GreaterThan(targetHeight + 0.5f));

        Time.captureDeltaTime = 1f / 60f;
        piece.enabled = true;
        float previousHeight = startHeight;
        float settleTime = Time.time + 0.7f;
        bool moved = false;
        while (Time.time < settleTime)
        {
            yield return null;
            float currentHeight = pieceObject.transform.position.y;
            Assert.That(currentHeight, Is.LessThanOrEqualTo(previousHeight + 0.001f));
            Assert.That(previousHeight - currentHeight, Is.LessThan((startHeight - targetHeight) * 0.1f + 0.01f),
                "The fragment should move gradually rather than jump into the crater.");
            moved |= currentHeight < startHeight - 0.01f && currentHeight > targetHeight + 0.01f;
            previousHeight = currentHeight;
        }
        Assert.That(moved, Is.True, "The fragment should visibly descend before settling.");
        Assert.That(pieceObject.transform.position.y - groundHeight,
            Is.EqualTo(verticalExtent * 0.15f).Within(0.02f));
        Assert.That(pieceObject.transform.position.y - verticalExtent, Is.LessThan(groundHeight - 0.5f));
        Time.captureDeltaTime = 1f;
        float expiryTime = Time.time + 91f;
        while (Time.time < expiryTime)
            yield return null;
        Assert.That(pieceObject != null, Is.True, "Embedded scrap should remain until another piece destroys it.");
    }

    [UnityTest]
    public IEnumerator RepeatedCratersKeepUnaffectedAgentsMoving()
    {
        Time.captureDeltaTime = 1f / 60f;
        terrainData = new TerrainData { heightmapResolution = 65, size = new Vector3(64f, 20f, 64f) };
        float[,] heights = new float[65, 65];
        for (int z = 0; z < 65; z++)
        for (int x = 0; x < 65; x++)
            heights[z, x] = 0.5f;
        terrainData.SetHeights(0, 0, heights);
        terrainObject = Terrain.CreateTerrainGameObject(terrainData);
        terrainObject.transform.position = TestPosition + new Vector3(100f, 0f, 0f);
        NavMeshSurface surface = terrainObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        navigationData = surface.navMeshData;

        GameObject walker = new GameObject("Unaffected navigation agent");
        walker.transform.SetParent(terrainObject.transform, false);
        walker.transform.position = terrainObject.transform.position + new Vector3(8f, 10f, 8f);
        NavMeshAgent agent = walker.AddComponent<NavMeshAgent>();
        agent.speed = 4f;
        agent.acceleration = 40f;
        Assert.That(agent.isOnNavMesh, Is.True);
        Assert.That(agent.SetDestination(terrainObject.transform.position + new Vector3(56f, 10f, 8f)), Is.True);
        float timeout = Time.realtimeSinceStartup + 5f;
        while ((agent.pathPending || !agent.hasPath) && Time.realtimeSinceStartup < timeout)
            yield return null;
        Assert.That(agent.hasPath, Is.True);
        float finishTime = Time.time + 0.25f;
        while (Time.time < finishTime)
            yield return null;

        ScrapImpactTerrain craters = terrainObject.AddComponent<ScrapImpactTerrain>();
        for (int i = 0; i < 16; i++)
        {
            if (i % 4 == 0)
                craters.CreateCrater(terrainObject.transform.position + new Vector3(18f + i * 2f, 10f, 32f), 6f, 1.4f);

            Vector3 previousPosition = walker.transform.position;
            finishTime = Time.time + 0.25f;
            while (Time.time < finishTime)
                yield return null;
            Assert.That(surface.navMeshData, Is.SameAs(navigationData));
            Assert.That(agent.isOnNavMesh, Is.True);
            Assert.That(agent.hasPath, Is.True);
            Assert.That(agent.isStopped, Is.False);
            Assert.That(agent.pathStatus, Is.EqualTo(NavMeshPathStatus.PathComplete));
            Assert.That(walker.transform.position.x - previousPosition.x, Is.GreaterThan(0.4f),
                $"A crater away from this route interrupted the moving agent at step {i}. " +
                $"Velocity: {agent.velocity}, desired: {agent.desiredVelocity}, remaining: {agent.remainingDistance}, " +
                $"position: {walker.transform.position - terrainObject.transform.position}, delta time: {Time.deltaTime}.");
        }
    }

    private IEnumerator CheckImpact(FallingScrap.ScrapSize size, int expectedHealth, bool expectedDead)
    {
        FallingScrap piece = CreatePiece(size);
        Physics.SyncTransforms();
        FixedUpdateMethod.Invoke(piece, null);
        FixedUpdateMethod.Invoke(piece, null);
        PlayerStats stats = playerObject.GetComponent<PlayerStats>();
        Assert.That(stats.CurrentHealth, Is.EqualTo(expectedHealth));
        Assert.That(stats.dead, Is.EqualTo(expectedDead));
        yield return null;
        Assert.That(pieceObject == null, Is.True);
    }

    private FallingScrap CreatePiece(FallingScrap.ScrapSize size)
    {
        pieceObject = new GameObject("Test Scrap");
        pieceObject.transform.position = TestPosition + Vector3.up * 3f;
        FallingScrap piece = pieceObject.AddComponent<FallingScrap>();
        piece.enabled = false;
        piece.Initialize(size, Vector3.one, 200f, 1);
        typeof(FallingScrap).GetField("physicsFragmentChance", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(piece, 0f);
        return piece;
    }
}