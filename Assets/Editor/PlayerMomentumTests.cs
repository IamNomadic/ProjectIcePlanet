using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class PlayerMomentumTests
{
    private GameObject prefab;
    private PlayerController player;
    private Rigidbody body;
    private float previousFixedDeltaTime;
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        previousFixedDeltaTime = Time.fixedDeltaTime;
        Time.fixedDeltaTime = 0.02f;
        prefab = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Player.prefab");
        player = prefab.GetComponentInChildren<PlayerController>(true);
        body = player.GetComponent<Rigidbody>();
        SetField("rb", body);
        SetField("isGrounded", true);
        SetField("slideTimer", 10f);
    }

    [TearDown]
    public void TearDown()
    {
        if (prefab != null)
            PrefabUtility.UnloadPrefabContents(prefab);
        Time.fixedDeltaTime = previousFixedDeltaTime;
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void OneSecondOnARampDoesNotMaxOrKillMomentum(float direction)
    {
        Vector3 normal = Quaternion.AngleAxis(30f, Vector3.right) * Vector3.up;
        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal).normalized;
        SetField("groundNormal", normal);
        body.linearVelocity = downhill * (20f * direction);

        for (int i = 0; i < 50; i++)
            Invoke("HandleSlidingMovement");

        Assert.That(body.linearVelocity.magnitude, Is.InRange(10f, 32f));
        Assert.That(Vector3.Dot(body.linearVelocity.normalized, downhill) * direction, Is.GreaterThan(0.99f));
    }

    [TestCase(89f, 90f)]
    [TestCase(110f, 110f)]
    public void RampsCapTheirOwnGainWithoutClippingExternalBoosts(float initialSpeed, float limit)
    {
        Vector3 normal = Quaternion.AngleAxis(45f, Vector3.right) * Vector3.up;
        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal).normalized;
        SetField("groundNormal", normal);
        body.linearVelocity = downhill * initialSpeed;

        for (int i = 0; i < 50; i++)
            Invoke("HandleSlidingMovement");

        Assert.That(body.linearVelocity.magnitude, Is.LessThanOrEqualTo(limit + 0.001f));
        Assert.That(body.linearVelocity.magnitude, Is.GreaterThan(0.75f * initialSpeed));
    }

    [Test]
    public void SlidingOnFlatGroundRetainsMostSpeedAfterOneSecond()
    {
        SetField("groundNormal", Vector3.up);
        body.linearVelocity = Vector3.forward * 20f;

        for (int i = 0; i < 50; i++)
            Invoke("HandleSlidingMovement");

        Assert.That(body.linearVelocity.magnitude, Is.InRange(15f, 20f));
    }

    [Test]
    public void FrictionStaysTangentToTheRamp()
    {
        Vector3 normal = Quaternion.AngleAxis(30f, Vector3.right) * Vector3.up;
        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal).normalized;
        SetField("groundNormal", normal);
        body.linearVelocity = downhill * 20f;
        Invoke("ApplyFriction", 0.25f);

        Assert.That(Vector3.Dot(body.linearVelocity, normal), Is.EqualTo(0f).Within(0.001f));
    }

    [TestCase(-1f)]
    [TestCase(1f)]
    public void MatchingAirStrafeAndCameraTurnGraduallyGainSpeed(float direction)
    {
        player.transform.rotation = Quaternion.identity;
        SetField("moveInput", new Vector2(direction, 1f));
        SetField("airYawDelta", direction * 1.8f);
        body.linearVelocity = new Vector3(0f, -5f, 20f);

        Invoke("HandleAirMovement");

        Assert.That(Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude,
            Is.InRange(20.01f, 20.061f));
        Assert.That(body.linearVelocity.y, Is.EqualTo(-5f));
        Assert.That(body.linearVelocity.x * direction, Is.GreaterThan(0f));
    }

    [TestCase(1f, 1f, 0f)]
    [TestCase(1f, 1f, -1.8f)]
    [TestCase(0f, 1f, 1.8f)]
    [TestCase(1f, 0f, 1.8f)]
    public void AirStrafeBonusRequiresForwardStrafeAndMatchingTurn(float strafe, float forward, float turn)
    {
        player.transform.rotation = Quaternion.identity;
        SetField("moveInput", new Vector2(strafe, forward));
        SetField("airYawDelta", turn);
        body.linearVelocity = Vector3.forward * 20f;

        Invoke("HandleAirMovement");

        Assert.That(body.linearVelocity, Is.EqualTo(Vector3.forward * 20f));
    }

    [TestCase(44.99f, 45f)]
    [TestCase(60f, 60f)]
    public void AirStrafeRespectsItsCapAndPreservesExternalMomentum(float speed, float expectedSpeed)
    {
        player.transform.rotation = Quaternion.identity;
        SetField("moveInput", new Vector2(1f, 1f));
        SetField("airYawDelta", 1.8f);
        body.linearVelocity = Vector3.forward * speed;

        Invoke("HandleAirMovement");

        Assert.That(body.linearVelocity.magnitude, Is.EqualTo(expectedSpeed).Within(0.001f));
    }

    [TestCase(0.01f)]
    [TestCase(0.02f)]
    [TestCase(0.04f)]
    public void SustainedAirStrafingGainsSpeedConsistentlyAcrossPhysicsRates(float step)
    {
        Time.fixedDeltaTime = step;
        SetField("moveInput", new Vector2(1f, 1f));
        SetField("airYawDelta", 30f * step);
        body.linearVelocity = Vector3.forward * 20f;
        int steps = Mathf.RoundToInt(1f / step);

        for (int i = 0; i < steps; i++)
        {
            player.transform.rotation = Quaternion.Euler(0f, 30f * step * (i + 1), 0f);
            Invoke("HandleAirMovement");
        }

        Assert.That(body.linearVelocity.magnitude, Is.EqualTo(21f).Within(0.01f));
    }

    [TestCase(false, 0.2f)]
    [TestCase(false, -0.2f)]
    [TestCase(true, 0.2f)]
    [TestCase(true, -0.2f)]
    public void SuspensionNeverPullsAlongASlope(bool sliding, float heightOffset)
    {
        Vector3 normal = Quaternion.AngleAxis(30f, Vector3.right) * Vector3.up;
        Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, normal).normalized;
        SetField("groundNormal", normal);
        SetField("isSliding", sliding);
        body.linearVelocity = downhill * 20f;

        Vector3 acceleration = (Vector3)typeof(PlayerController)
            .GetMethod("CalculateSuspensionAcceleration", PrivateInstance)
            .Invoke(player, new object[] { heightOffset });

        Assert.That(Vector3.ProjectOnPlane(acceleration, normal).magnitude, Is.LessThan(0.001f));
        Assert.That(Vector3.Dot(acceleration, normal) * Mathf.Sign(heightOffset), Is.GreaterThan(0f));
    }

    [Test]
    public void SuspensionDoesNotBrakeDownhillMomentumAtRideHeight()
    {
        Vector3 normal = Quaternion.AngleAxis(30f, Vector3.right) * Vector3.up;
        SetField("groundNormal", normal);
        body.linearVelocity = Vector3.ProjectOnPlane(Vector3.down, normal).normalized * 20f;

        Vector3 acceleration = (Vector3)typeof(PlayerController)
            .GetMethod("CalculateSuspensionAcceleration", PrivateInstance)
            .Invoke(player, new object[] { 0f });

        Assert.That(acceleration.magnitude, Is.LessThan(0.001f));
    }

    private void SetField(string name, object value)
    {
        typeof(PlayerController).GetField(name, PrivateInstance).SetValue(player, value);
    }

    private void Invoke(string name, params object[] arguments)
    {
        typeof(PlayerController).GetMethod(name, PrivateInstance).Invoke(player, arguments);
    }
}
