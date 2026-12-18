using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class FlamingBarrelTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private static readonly Vector3 Origin = new Vector3(200000f, 1000f, 200000f);

    private FlamingBarrel MakeBarrel(bool impact, Vector3 offset = default, bool canExplode = true)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.hideFlags = HideFlags.HideAndDontSave;
        obj.transform.position = Origin + offset;
        objects.Add(obj);
        FlamingBarrel barrel = obj.AddComponent<FlamingBarrel>();
        barrel.Initialize(impact, 3f, 24f, null, 1f, Origin.y - 100f, canExplode);
        return barrel;
    }

    private static void Invoke(FlamingBarrel barrel, string name, params object[] args)
    {
        typeof(FlamingBarrel).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(barrel, args);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject obj in objects) if (obj != null) Object.DestroyImmediate(obj);
        objects.Clear();
    }

    [Test]
    public void ImpactBarrelExplodesOnItsFirstCollision()
    {
        FlamingBarrel barrel = MakeBarrel(true);
        Invoke(barrel, "HitSurface");
        Assert.That(barrel == null, Is.True);
    }

    [Test]
    public void BouncingBarrelStartsItsFuseAtFirstImpactAndDoesNotResetIt()
    {
        FlamingBarrel barrel = MakeBarrel(false);
        Invoke(barrel, "AdvanceTime", 4f);
        Assert.That(barrel != null, Is.True, "The fuse must not expire during the fall.");
        PhysicsMaterial material = barrel.GetComponent<Collider>().sharedMaterial;
        Assert.That(material.bounciness, Is.InRange(0f, 0.1f));
        Assert.That(material.bounceCombine, Is.EqualTo(PhysicsMaterialCombine.Minimum));
        Invoke(barrel, "HitSurface");
        Invoke(barrel, "AdvanceTime", 2f);
        Invoke(barrel, "HitSurface");
        Assert.That(barrel != null, Is.True);
        Invoke(barrel, "AdvanceTime", 1.1f);
        Assert.That(barrel == null, Is.True);
    }

    [Test]
    public void BarrelExplosionDamagesEachPlayerOnceAndRespectsItsRadius()
    {
        var players = new List<PlayerStats>();
        foreach (float distance in new[] { 9f, 14f })
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.hideFlags = HideFlags.HideAndDontSave;
            obj.transform.position = Origin + Vector3.right * distance;
            objects.Add(obj);
            obj.AddComponent<BoxCollider>();
            obj.AddComponent<Rigidbody>().isKinematic = true;
            PlayerStats player = obj.AddComponent<PlayerStats>();
            player.MaxHealth = player.CurrentHealth = 20;
            players.Add(player);
        }
        FlamingBarrel barrel = MakeBarrel(true);
        barrel.TakeDamage(1, null);
        Assert.That(players[0].CurrentHealth, Is.EqualTo(18));
        Assert.That(players[1].CurrentHealth, Is.EqualTo(20));
    }

    [Test]
    public void DudNeverExplodesOnImpactFuseOrDamage()
    {
        FlamingBarrel impactDud = MakeBarrel(true);
        FlamingBarrel fuseDud = MakeBarrel(false, Vector3.right * 2f, false);
        FlamingBarrel firstDud = MakeBarrel(true, Vector3.right * 4f, false);
        Invoke(firstDud, "HitSurface");
        Invoke(fuseDud, "HitSurface");
        Invoke(fuseDud, "AdvanceTime", 4f);
        firstDud.TakeDamage(1, null);
        impactDud.TakeDamage(1, null);
        Assert.That(firstDud != null && fuseDud != null, Is.True);
    }

    [Test]
    public void ExplodingBarrelsChainWithoutRepeatedExplosionsOrDestroyedColliderAccess()
    {
        FlamingBarrel first = MakeBarrel(true);
        FlamingBarrel second = MakeBarrel(false, Vector3.right * 2f);
        first.TakeDamage(0, null);
        Assert.That(first != null, Is.True);
        first.TakeDamage(1, null);
        Assert.That(first == null && second == null, Is.True);
    }

    [Test]
    public void BarrelsSpawnAboveThePlayerAndCountTowardTheActiveLimit()
    {
        GameObject playerObject = new GameObject("Barrel spawn player") { hideFlags = HideFlags.HideAndDontSave };
        playerObject.transform.position = Origin;
        objects.Add(playerObject);
        PlayerStats player = playerObject.AddComponent<PlayerStats>();
        GameObject obj = new GameObject("Barrel spawner test") { hideFlags = HideFlags.HideAndDontSave };
        objects.Add(obj);
        FallingScrapSpawner spawner = obj.AddComponent<FallingScrapSpawner>();
        spawner.enabled = false;
        void Set(string name, object value) =>
            typeof(FallingScrapSpawner).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(spawner, value);
        Set("player", player);
        Set("enableEffects", false);
        Set("wreckChance", 0f);
        Set("assemblyChance", 0f);
        Set("giantChance", 0f);
        Set("largeChance", 0f);
        Set("mediumChance", 0f);
        Set("barrelChance", 1f);
        Set("spawnHeight", 50f);
        Set("spawnRadius", 0f);
        Set("maxActivePieces", 1);
        MethodInfo update = typeof(FallingScrapSpawner).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        update.Invoke(spawner, null);
        Assert.That(obj.transform.childCount, Is.EqualTo(1));
        FlamingBarrel barrel = obj.GetComponentInChildren<FlamingBarrel>();
        Assert.That(barrel, Is.Not.Null);
        Assert.That(barrel.transform.position.y, Is.EqualTo(Origin.y + 50f));
        Assert.That(barrel.GetComponent<Rigidbody>().linearVelocity.y, Is.EqualTo(-24f));
        Set("nextSpawnTime", 0f);
        update.Invoke(spawner, null);
        Assert.That(obj.transform.childCount, Is.EqualTo(1));
    }
}
