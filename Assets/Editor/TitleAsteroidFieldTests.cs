using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class TitleAsteroidFieldTests
{
    [TestCase(0.5625f)]
    [TestCase(1f)]
    [TestCase(1.7777778f)]
    [TestCase(2.3333333f)]
    public void PlanetOrbitSpansWindowWithoutClippingAtmosphere(float aspect)
    {
        MethodInfo calculateCenter = typeof(TitleAsteroidField)
            .GetMethod("CalculatePlanetCenter", BindingFlags.Static | BindingFlags.NonPublic);
        float margin = 0.27f * Mathf.Min(1f, aspect);
        Vector2 minimum = Vector2.one;
        Vector2 maximum = Vector2.zero;
        for (int step = 0; step <= 128; step++)
        {
            float time = step * Mathf.PI * 2f / 128f;
            Vector2 center = (Vector2)calculateCenter.Invoke(null, new object[] { time, aspect, Vector2.zero, 1f });
            Assert.That(center.x, Is.InRange(margin / aspect - 0.00001f, 1f - margin / aspect + 0.00001f));
            Assert.That(center.y, Is.InRange(margin - 0.00001f, 1f - margin + 0.00001f));
            float ellipseX = (center.x - 0.5f) / (0.5f - margin / aspect);
            float ellipseY = (center.y - 0.5f) / (0.5f - margin);
            Assert.That(ellipseX * ellipseX + ellipseY * ellipseY, Is.EqualTo(1f).Within(0.00001f));
            minimum = Vector2.Min(minimum, center);
            maximum = Vector2.Max(maximum, center);
        }
        Assert.That(minimum.x, Is.EqualTo(margin / aspect).Within(0.00001f));
        Assert.That(maximum.x, Is.EqualTo(1f - margin / aspect).Within(0.00001f));
        Assert.That(minimum.y, Is.EqualTo(margin).Within(0.00001f));
        Assert.That(maximum.y, Is.EqualTo(1f - margin).Within(0.00001f));
    }

    [TestCase(0.5625f)]
    [TestCase(1.7777778f)]
    public void DraggedPlanetRemainsInsideWindowThroughoutOrbit(float aspect)
    {
        MethodInfo calculateCenter = typeof(TitleAsteroidField)
            .GetMethod("CalculatePlanetCenter", BindingFlags.Static | BindingFlags.NonPublic);
        float margin = 0.27f * Mathf.Min(1f, aspect);
        foreach (Vector2 offset in new[] { new Vector2(-1f, -1f), new Vector2(1f, 1f) })
        {
            for (int step = 0; step <= 32; step++)
            {
                float time = step * Mathf.PI * 2f / 32f;
                Vector2 center = (Vector2)calculateCenter.Invoke(null, new object[] { time, aspect, offset, 1f });
                Assert.That(center.x, Is.InRange(margin / aspect - 0.00001f, 1f - margin / aspect + 0.00001f));
                Assert.That(center.y, Is.InRange(margin - 0.00001f, 1f - margin + 0.00001f));
            }
        }
    }

    [Test]
    public void RockMeshesHaveDifferentSilhouettes()
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Mesh source = sphere.GetComponent<MeshFilter>().sharedMesh;
        MethodInfo createMesh = typeof(TitleAsteroidField)
            .GetMethod("CreateRockMesh", BindingFlags.Static | BindingFlags.NonPublic);
        Mesh elongated = (Mesh)createMesh.Invoke(null, new object[] { source, 1, true });
        Mesh tall = (Mesh)createMesh.Invoke(null, new object[] { source, 2, true });
        Mesh flattened = (Mesh)createMesh.Invoke(null, new object[] { source, 3, true });

        Assert.That(elongated.bounds.size.x / elongated.bounds.size.y, Is.GreaterThan(1.3f));
        Assert.That(tall.bounds.size.y / tall.bounds.size.x, Is.GreaterThan(1.15f));
        Assert.That(flattened.bounds.size.z / flattened.bounds.size.y, Is.GreaterThan(1.4f));

        Object.DestroyImmediate(elongated);
        Object.DestroyImmediate(tall);
        Object.DestroyImmediate(flattened);
        Object.DestroyImmediate(sphere);
    }

    [Test]
    public void SomeRockMeshesHaveStronglyAsymmetricShapes()
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Mesh source = sphere.GetComponent<MeshFilter>().sharedMesh;
        MethodInfo createMesh = typeof(TitleAsteroidField)
            .GetMethod("CreateRockMesh", BindingFlags.Static | BindingFlags.NonPublic);
        Mesh irregular = (Mesh)createMesh.Invoke(null, new object[] { source, 0, true });

        Vector3 lobeDirection = new Vector3(0.65f, 0.55f, 0.52f).normalized;
        Vector3 notchDirection = new Vector3(-0.2f, 0.8f, -0.56f).normalized;
        float lobeRadius = 0f;
        float notchRadius = 0f;
        foreach (Vector3 vertex in irregular.vertices)
        {
            Vector3 direction = new Vector3(vertex.x, vertex.y / 0.8f, vertex.z / 0.9f);
            float radius = direction.magnitude;
            direction /= radius;
            if (Vector3.Dot(direction, lobeDirection) > 0.98f)
                lobeRadius = Mathf.Max(lobeRadius, radius);
            if (Vector3.Dot(direction, notchDirection) > 0.98f)
                notchRadius = Mathf.Max(notchRadius, radius);
        }
        Assert.That(notchRadius, Is.GreaterThan(0f));
        Assert.That(lobeRadius, Is.GreaterThan(notchRadius * 1.8f));

        Object.DestroyImmediate(irregular);
        Object.DestroyImmediate(sphere);
    }

    [UnityTest]
    public IEnumerator LargeBackgroundAsteroidsMoveBehindPlanetAndRemainDraggable()
    {
        yield return new EnterPlayMode();

        GameObject canvas = new GameObject("Asteroid test canvas", typeof(Canvas));
        TitleAsteroidField field = canvas.AddComponent<TitleAsteroidField>();
        field.Configure(0, 0, 0f, 0f, 1, 0);
        yield return null;

        Camera camera = (Camera)typeof(TitleAsteroidField)
            .GetField("asteroidCamera", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(field);
        Assert.That(camera, Is.Not.Null);
        Assert.That(camera.transform.childCount, Is.EqualTo(1));
        Transform asteroid = camera.transform.GetChild(0);
        Vector3 viewport = camera.WorldToViewportPoint(asteroid.position);
        Assert.That(viewport.z, Is.InRange(50f, 58f));
        Assert.That(asteroid.localScale.x, Is.InRange(0.12f, 0.16f));

        Vector3 initialPosition = asteroid.position;
        yield return new WaitForSeconds(0.1f);
        Assert.That(Vector3.Distance(asteroid.position, initialPosition), Is.GreaterThan(0f));

        asteroid.position = camera.ViewportToWorldPoint(new Vector3(field.PlanetCenter.x, field.PlanetCenter.y, viewport.z));
        Assert.That(field.PickAsteroid(field.PlanetCenter), Is.EqualTo(-1));
        Vector2 visiblePosition = new Vector2(0.9f, 0.9f);
        asteroid.position = camera.ViewportToWorldPoint(new Vector3(visiblePosition.x, visiblePosition.y, viewport.z));
        Assert.That(field.PickAsteroid(visiblePosition), Is.EqualTo(0));
        field.BeginAsteroidDrag(0);
        field.MoveAsteroid(new Vector2(0.8f, 0.8f));
        yield return null;
        Vector3 draggedPosition = camera.WorldToViewportPoint(asteroid.position);
        Assert.That(draggedPosition.x, Is.EqualTo(0.8f).Within(0.001f));
        Assert.That(draggedPosition.y, Is.EqualTo(0.8f).Within(0.001f));
        field.EndAsteroidDrag();

        Object.Destroy(canvas);
        yield return null;
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator BackgroundKeepsDistantGroupsAndUsesLargerSizeTiers()
    {
        yield return new EnterPlayMode();

        GameObject canvas = new GameObject("Asteroid tier test canvas", typeof(Canvas));
        TitleAsteroidField field = canvas.AddComponent<TitleAsteroidField>();
        field.Configure(2, 32, 0f, 0f, 5, 5);
        yield return null;

        Camera camera = (Camera)typeof(TitleAsteroidField)
            .GetField("asteroidCamera", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(field);
        Assert.That(camera, Is.Not.Null);
        int distantCount = 0;
        int frontDistantCount = 0;
        int largeCount = 0;
        int largerCount = 0;
        foreach (Transform asteroid in camera.transform)
        {
            float depth = camera.WorldToViewportPoint(asteroid.position).z;
            int index = asteroid.GetSiblingIndex();
            if (index < 2)
                continue;
            if (index < 2 + 23 * 32)
            {
                int distantIndex = index < 2 + 14 * 32
                    ? index - 2
                    : index - (2 + 14 * 32) + 5 * 32;
                float expectedDepth = 24f + (distantIndex / 32) * 4f + (distantIndex % 32) * 0.2f;
                Assert.That(depth, Is.EqualTo(expectedDepth).Within(0.001f));
                if (expectedDepth <= 42.2f)
                    frontDistantCount++;
                else
                {
                    Assert.That(asteroid.localScale.x, Is.InRange(0.06f, 0.085f));
                    distantCount++;
                }
                continue;
            }
            Assert.That(depth, Is.InRange(50f, 58f));
            if (asteroid.localScale.x < 0.2f)
            {
                Assert.That(asteroid.localScale.x, Is.InRange(0.12f, 0.16f));
                largeCount++;
            }
            else
            {
                Assert.That(asteroid.localScale.x, Is.InRange(0.20f, 0.24f));
                largerCount++;
            }
        }
        Assert.That(frontDistantCount, Is.EqualTo(4 * 32 + 12));
        Assert.That(distantCount, Is.EqualTo(23 * 32 - frontDistantCount));
        Assert.That(largeCount, Is.EqualTo(5));
        Assert.That(largerCount, Is.EqualTo(5));

        Object.Destroy(canvas);
        yield return null;
        yield return new ExitPlayMode();
    }
}
