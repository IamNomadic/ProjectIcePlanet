using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class PlayerDeathTests
{
    private GameObject player;
    private PlayerStats stats;
    private PlayerController controller;
    private Rigidbody body;
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return new EnterPlayMode();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        player = Object.Instantiate(prefab, new Vector3(10000f, 1000f, 10000f), Quaternion.identity);
        stats = player.GetComponent<PlayerStats>();
        controller = player.GetComponent<PlayerController>();
        body = player.GetComponent<Rigidbody>();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (player != null) Object.Destroy(player);
        yield return null;
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator LethalDamageStopsPlayerAndDisablesControls()
    {
        body.linearVelocity = new Vector3(5f, 4f, 12f);
        stats.TakeDamage(1);
        Assert.That(controller.enabled, Is.True);
        Assert.That(body.linearVelocity.magnitude, Is.GreaterThan(0f));

        GrapplingGun grapple = player.GetComponent<GrapplingGun>();
        grapple.Equip();
        grapple.StartSwing(player.transform.position + Vector3.up * 10f);
        stats.TakeDamage(2);
        Assert.That(stats.dead, Is.True);
        Assert.That(body.linearVelocity, Is.EqualTo(Vector3.zero));
        Assert.That(body.angularVelocity, Is.EqualTo(Vector3.zero));
        Assert.That(body.constraints, Is.EqualTo(RigidbodyConstraints.FreezeAll));
        Assert.That(controller.enabled, Is.False);
        Assert.That(grapple.enabled, Is.False);
        Assert.That(player.GetComponent<ToolManager>().enabled, Is.False);
        Assert.That(player.GetComponent<PlayerInput>().inputIsActive, Is.False);
        Assert.That(player.GetComponent<LineRenderer>().positionCount, Is.Zero);

        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Title"));
    }

    [UnityTest]
    public IEnumerator DeathInterruptsAnActiveMantle()
    {
        IEnumerator mantle = (IEnumerator)typeof(PlayerController).GetMethod("MantleRoutine", PrivateInstance)
            .Invoke(controller, new object[] { player.transform.position + Vector3.up * 10f });
        controller.StartCoroutine(mantle);
        Assert.That(controller.IsMantling, Is.True);
        Assert.That(body.isKinematic, Is.True);

        stats.TakeDamage(3);
        Assert.That(controller.enabled, Is.False);
        Assert.That(stats.dead, Is.True);
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Title"));
    }
}
