using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

public class EnemyNavigationTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private readonly Vector3 offset = new Vector3(10000f, 100f, 10000f);
    private NavMeshData data;
    private NavMeshDataInstance instance;
    private HoverController hover;
    private StateMachineContext ctx;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return new EnterPlayMode();
        var sources = new List<NavMeshBuildSource>();
        AddFloor(sources, Vector3.zero, new Vector3(10f, 1f, 10f));
        AddFloor(sources, new Vector3(0f, 4f, 0f), new Vector3(3f, 1f, 3f));
        AddFloor(sources, new Vector3(15f, 0f, 0f), new Vector3(6f, 1f, 6f));
        AddFloor(sources, new Vector3(2.5f, 2.5f, 0f), new Vector3(1f, 2.5f, 4f));
        var settings = NavMesh.GetSettingsByID(0);
        data = NavMeshBuilder.BuildNavMeshData(settings, sources,
            new Bounds(offset, new Vector3(50f, 20f, 50f)), Vector3.zero, Quaternion.identity);
        Assert.That(data, Is.Not.Null);
        instance = NavMesh.AddNavMeshData(data);
        Physics.SyncTransforms();
    }

    private void AddFloor(List<NavMeshBuildSource> sources, Vector3 top, Vector3 size)
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(floor);
        floor.transform.position = offset + top - Vector3.up * size.y * 0.5f;
        floor.transform.localScale = size;
        sources.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box,
            transform = floor.transform.localToWorldMatrix,
            size = Vector3.one,
            area = 0
        });
    }

    private EnemyNavigation CreateEnemy(Vector3 ground)
    {
        var body = new GameObject("Navigation test enemy");
        objects.Add(body);
        body.SetActive(false);
        body.transform.position = offset + ground;
        var rb = body.AddComponent<Rigidbody>();
        var agent = body.AddComponent<NavMeshAgent>();
        agent.updatePosition = false;
        hover = body.AddComponent<HoverController>();
        var serialized = new SerializedObject(hover);
        serialized.FindProperty("generateTempBody").boolValue = false;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        body.SetActive(true);
        rb.position = offset + ground + Vector3.up * 1.1f;
        Physics.SyncTransforms();
        ctx = new StateMachineContext { agent = agent, rb3D = rb, transform = body.transform };
        return new EnemyNavigation(ctx, 3f, 0.25f, 20f, 8f);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        for (int i = objects.Count - 1; i >= 0; i--)
            Object.DestroyImmediate(objects[i]);
        objects.Clear();
        if (instance.valid) instance.Remove();
        if (data != null) Object.DestroyImmediate(data);
        yield return new ExitPlayMode();
    }

    [Test]
    public void GroundProbeIgnoresOwnSolidCollider()
    {
        CreateEnemy(new Vector3(-3f, 0f, 0f));
        Assert.That(hover.TryGetGroundBelow(ctx.rb3D.position, 4f, out var hit), Is.True);
        Assert.That(hit.point.y, Is.EqualTo(offset.y).Within(0.01f));
        Assert.That(ctx.transform.GetComponent<CapsuleCollider>().isTrigger, Is.False);
    }

    [Test]
    public void GroundProbeDoesNotTreatAnEdgeBesideTheBodyAsSupport()
    {
        CreateEnemy(new Vector3(-3f, 0f, 0f));
        Assert.That(hover.TryGetGroundBelow(offset + new Vector3(5.2f, 2f, 0f), 4f, out _), Is.False);
    }

    [Test]
    public void SlopeLimitRejectsSteepTerrain()
    {
        CreateEnemy(new Vector3(-3f, 0f, 0f));
        Assert.That(hover.IsWalkable(Quaternion.AngleAxis(44f, Vector3.forward) * Vector3.up), Is.True);
        Assert.That(hover.IsWalkable(Quaternion.AngleAxis(46f, Vector3.forward) * Vector3.up), Is.False);
    }

    [Test]
    public void DestinationUsesGroundBelowPlayerNotFloorAbove()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, 0f));
        Assert.That(navigation.TrySetDestination(offset + new Vector3(0f, 2.4f, 0f), 4f), Is.True);
        Assert.That(ctx.agent.destination.y, Is.EqualTo(offset.y).Within(0.2f));
    }

    [Test]
    public void DisconnectedDestinationStopsInsteadOfFollowingPartialPath()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, 0f));
        Assert.That(navigation.TrySetDestination(offset + new Vector3(-2f, 2f, 0f), 4f), Is.True);
        LogAssert.Expect(LogType.Warning,
            "[EnemyNavigation] Enemy destination is unreachable; refusing a partial path.");
        Assert.That(navigation.TrySetDestination(offset + new Vector3(15f, 2f, 0f), 4f), Is.False);
        Assert.That(ctx.agent.hasPath, Is.False);
        Assert.That(ctx.agent.isStopped, Is.True);
    }

    [Test]
    public void DestinationDoesNotSnapSidewaysAcrossGap()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, 0f));
        LogAssert.Expect(LogType.Warning,
            "[EnemyNavigation] Enemy destination has no walkable ground/NavMesh directly below it.");
        Assert.That(navigation.TrySetDestination(offset + new Vector3(6f, 2f, 0f), 4f), Is.False);
        Assert.That(ctx.agent.hasPath, Is.False);
    }

    [Test]
    public void NavigationEnablesAvoidanceAndDisablesUnimplementedLinks()
    {
        CreateEnemy(new Vector3(-3f, 0f, 0f));
        Assert.That(ctx.agent.obstacleAvoidanceType, Is.EqualTo(ObstacleAvoidanceType.HighQualityObstacleAvoidance));
        Assert.That(ctx.agent.autoTraverseOffMeshLink, Is.False);
        Assert.That(ctx.agent.areaMask & (1 << NavMesh.GetAreaFromName("Jump")), Is.Zero);
    }

    [Test]
    public void FixedMovementPreservesSuspensionVelocity()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, 0f));
        ctx.transform.SendMessage("FixedUpdate");
        Assert.That(hover.IsGrounded, Is.True);
        ctx.rb3D.linearVelocity = Vector3.up;
        navigation.FixedExecute();
        Assert.That(ctx.rb3D.linearVelocity.y, Is.EqualTo(1f).Within(0.001f));
    }

    [Test]
    public void AgentSynchronizesToBodyInsteadOfRunningAhead()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, 0f));
        ctx.agent.nextPosition = offset + new Vector3(-2f, 0f, 0f);
        Assert.That(navigation.Synchronize(), Is.True);
        Assert.That(ctx.agent.nextPosition.x, Is.EqualTo(ctx.rb3D.position.x).Within(0.05f));
    }

    [Test]
    public void MomentumCannotCarryBodyOffNavMesh()
    {
        var navigation = CreateEnemy(new Vector3(4f, 0f, 0f));
        ctx.transform.SendMessage("FixedUpdate");
        ctx.rb3D.linearVelocity = Vector3.right * 32f;
        navigation.FixedExecute();
        Assert.That(ctx.rb3D.linearVelocity.x, Is.Zero);
    }

    [Test]
    public void SteepGroundDoesNotApplyUpwardSuspension()
    {
        CreateEnemy(new Vector3(-3f, 0f, 0f));
        var slope = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(slope);
        slope.transform.position = offset + new Vector3(-15f, 0f, 0f);
        slope.transform.localScale = new Vector3(10f, 1f, 10f);
        slope.transform.rotation = Quaternion.Euler(0f, 0f, 60f);
        ctx.rb3D.position = offset + new Vector3(-15f, 2.1f, 0f);
        Physics.SyncTransforms();
        ctx.transform.SendMessage("FixedUpdate");
        Assert.That(hover.IsGrounded, Is.False);
        Assert.That(ctx.rb3D.GetAccumulatedForce().y, Is.LessThan(0f));
    }

    [UnityTest]
    public IEnumerator FollowsPathFacesTravelDirectionAndStopsAtStandOff()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, -3f));
        Vector3 goal = offset + new Vector3(-3f, 2f, 3f);
        Assert.That(navigation.TrySetDestination(goal, 4f), Is.True);
        float finishTime = Time.time + 4f;
        float lastFixedTime = -1f;
        while (Time.time < finishTime)
        {
            if (Time.fixedTime > lastFixedTime)
            {
                navigation.FixedExecute();
                lastFixedTime = Time.fixedTime;
            }
            yield return null;
        }

        Vector3 difference = ctx.rb3D.position - goal;
        difference.y = 0f;
        Assert.That(difference.magnitude, Is.InRange(0.15f, 0.5f));
        Assert.That(Vector3.Dot(ctx.transform.forward, Vector3.forward), Is.GreaterThan(0.9f));
        Assert.That(ctx.rb3D.position.y, Is.EqualTo(offset.y + 1.1f).Within(0.15f));
    }

    [UnityTest]
    public IEnumerator FollowsRouteAroundWallWithoutCuttingThroughIt()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, 0f));
        Vector3 goal = offset + new Vector3(4f, 2f, 0f);
        Assert.That(navigation.TrySetDestination(goal, 4f), Is.True);
        float finishTime = Time.time + 6f;
        float lastFixedTime = -1f;
        while (Time.time < finishTime)
        {
            if (Time.fixedTime > lastFixedTime)
            {
                navigation.FixedExecute();
                lastFixedTime = Time.fixedTime;
                Vector3 position = ctx.rb3D.position - offset;
                Assert.That(position.x > 2f && position.x < 3f && Mathf.Abs(position.z) < 2f,
                    Is.False, "Enemy cut through the wall.");
            }
            yield return null;
        }
        Vector3 difference = ctx.rb3D.position - goal;
        difference.y = 0f;
        Assert.That(difference.magnitude, Is.LessThan(0.5f),
            $"Stopped at {ctx.rb3D.position - offset}; steering {ctx.agent.desiredVelocity}; remaining {ctx.agent.remainingDistance}");
    }

    [UnityTest]
    public IEnumerator ClimbsWalkableSlopeWithoutLosingGroundSupport()
    {
        instance.Remove();
        Object.DestroyImmediate(data);
        var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(ramp);
        ramp.transform.position = offset + new Vector3(-15f, 0f, 0f);
        ramp.transform.localScale = new Vector3(6f, 1f, 6f);
        ramp.transform.rotation = Quaternion.Euler(0f, 0f, 30f);
        var sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = ramp.transform.localToWorldMatrix,
                size = Vector3.one,
                area = 0
            }
        };
        data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
            new Bounds(ramp.transform.position, Vector3.one * 20f), Vector3.zero, Quaternion.identity);
        instance = NavMesh.AddNavMeshData(data);
        Physics.SyncTransforms();
        float rise = Mathf.Tan(30f * Mathf.Deg2Rad);
        var navigation = CreateEnemy(new Vector3(-16.5f, rise * -1.5f + rise, 0f));
        Vector3 goal = offset + new Vector3(-13.5f, rise * 1.5f + rise + 2f, 0f);
        Assert.That(navigation.TrySetDestination(goal, 4f), Is.True);
        float finishTime = Time.time + 4f;
        float lastFixedTime = -1f;
        while (Time.time < finishTime)
        {
            if (Time.fixedTime > lastFixedTime)
            {
                navigation.FixedExecute();
                lastFixedTime = Time.fixedTime;
            }
            yield return null;
        }
        Assert.That(ctx.rb3D.position.x, Is.InRange(goal.x - 0.6f, goal.x));
        Assert.That(hover.IsGrounded, Is.True);
        Assert.That(ctx.rb3D.position.y - hover.FeetY, Is.EqualTo(1.1f).Within(0.15f));
    }

    [Test]
    public void ChaseCannotUseDownhillTraversalToClimbDisconnectedLedge()
    {
        var navigation = CreateEnemy(new Vector3(-3f, 0f, 0f));
        LogAssert.Expect(LogType.Warning,
            "[EnemyNavigation] Chase target cannot be reached by walking or descending.");
        Assert.That(navigation.TrySetChaseDestination(offset + new Vector3(0f, 5f, 0f), 4f), Is.False);
        Assert.That(navigation.IsDescending, Is.False);
        Assert.That(ctx.agent.hasPath, Is.False);
    }

    [UnityTest]
    public IEnumerator ChaseDropsToLowerIslandAndResumesWalking()
    {
        var navigation = CreateEnemy(new Vector3(0f, 4f, 0f));
        Vector3 goal = offset + new Vector3(0f, 1.1f, -3f);
        Assert.That(navigation.TrySetChaseDestination(goal, 4f), Is.True);
        float finishTime = Time.time + 5f;
        float lastFixedTime = -1f;
        bool descended = false;
        while (Time.time < finishTime)
        {
            if (Time.fixedTime > lastFixedTime)
            {
                navigation.FixedExecute();
                descended |= navigation.IsDescending;
                lastFixedTime = Time.fixedTime;
            }
            yield return null;
        }
        Assert.That(descended, Is.True, "Chase never left the upper NavMesh island.");
        Assert.That(ctx.rb3D.position.y, Is.EqualTo(goal.y).Within(0.2f));
        Assert.That(Vector3.Distance(ctx.rb3D.position, goal), Is.LessThan(0.6f));
        Assert.That(navigation.IsDescending, Is.False);
        Assert.That(ctx.agent.isOnNavMesh, Is.True);
    }

    [UnityTest]
    public IEnumerator ChaseDescendsSlopeTooSteepToClimb()
    {
        instance.Remove();
        Object.DestroyImmediate(data);
        var sources = new List<NavMeshBuildSource>();
        AddFloor(sources, new Vector3(-12.5f, 2.8f, 0f), new Vector3(3f, 1f, 6f));
        AddFloor(sources, new Vector3(-17f, -2f, 0f), new Vector3(4f, 1f, 6f));
        var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        objects.Add(ramp);
        ramp.transform.position = offset + new Vector3(-15f, 0f, 0f);
        ramp.transform.localScale = new Vector3(6f, 1f, 6f);
        ramp.transform.rotation = Quaternion.Euler(0f, 0f, 60f);
        sources.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box,
            transform = ramp.transform.localToWorldMatrix,
            size = Vector3.one,
            area = 0
        });
        data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
            new Bounds(offset + Vector3.left * 15f, Vector3.one * 20f), Vector3.zero, Quaternion.identity);
        instance = NavMesh.AddNavMeshData(data);
        Physics.SyncTransforms();
        var navigation = CreateEnemy(new Vector3(-12.5f, 2.8f, 0f));
        Vector3 goal = offset + new Vector3(-17f, -0.9f, 0f);
        Assert.That(navigation.TrySetChaseDestination(goal, 4f), Is.True);
        float finishTime = Time.time + 5f;
        float lastFixedTime = -1f;
        bool descended = false;
        while (Time.time < finishTime)
        {
            if (Time.fixedTime > lastFixedTime)
            {
                navigation.FixedExecute();
                descended |= navigation.IsDescending;
                lastFixedTime = Time.fixedTime;
            }
            yield return null;
        }
        Assert.That(descended, Is.True);
        Assert.That(Vector3.Distance(ctx.rb3D.position, goal), Is.LessThan(0.6f),
            $"Stopped at {ctx.rb3D.position - offset}");
        Assert.That(navigation.IsDescending, Is.False);
    }
}