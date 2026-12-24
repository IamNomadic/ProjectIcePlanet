using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class TitleAsteroidField : MonoBehaviour
{
    private const int DistantGroupCount = 14;
    private const int FarHalfFirstGroup = 5;
    private const int AsteroidLayer = 31;
    private const float PlanetDepth = 42.2f;
    private int nearAsteroidCount = 4;
    private int asteroidsPerGroup = 8;
    private int largeBackgroundAsteroidCount = 5;
    private int largerBackgroundAsteroidCount = 5;
    private int originalAsteroidCount;
    private int backgroundLayerStart;
    private int largerBackgroundLayerStart;
    private float nearRespawnDelay;
    private float distantRespawnDelay;
    private Transform[] asteroids;
    private Mesh[] meshes;
    private Vector2[] pathStarts;
    private Vector2[] pathEnds;
    private float[] pathTimes;
    private float[] pathDurations;
    private float[] spinOffsets;
    private System.Random pathRandom;
    private Camera asteroidCamera;
    private RenderTexture renderTexture;
    private RawImage image;
    private Material asteroidMaterial;
    private GameObject cameraObject;
    private int screenWidth;
    private int screenHeight;
    private Vector2 planetOffset;
    public float PlanetSpin { get; set; }
    public float PlanetFloatSpeed { get; set; } = 0.15f;
    private int draggedAsteroid = -1;
    private Vector2 draggedViewport;

    public Vector2 PlanetOffset
    {
        get { return planetOffset; }
        set { planetOffset = value; }
    }

    public Vector2 PlanetCenter
    {
        get
        {
            float aspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
            return CalculatePlanetCenter(Time.time, aspect, planetOffset, PlanetFloatSpeed);
        }
    }

    private static Vector2 CalculatePlanetCenter(float time, float aspect, Vector2 offset, float speed)
    {
        // Leave room for the atmosphere, including clouds separated while dragging.
        float margin = 0.27f * Mathf.Min(1f, aspect);
        Vector2 orbitRadius = new Vector2(aspect, 1f) * 0.5f - Vector2.one * margin;
        Vector2 center = new Vector2(-Mathf.Cos(time * speed), Mathf.Sin(time * speed));
        center = Vector2.Scale(center, orbitRadius) + Vector2.Scale(offset, new Vector2(aspect, 1f));
        center.x = Mathf.Clamp(center.x, -orbitRadius.x, orbitRadius.x);
        center.y = Mathf.Clamp(center.y, -orbitRadius.y, orbitRadius.y);
        return new Vector2(0.5f + center.x / aspect, 0.5f + center.y);
    }

    public int PickAsteroid(Vector2 viewport)
    {
        if (asteroidCamera == null || asteroids == null)
            return -1;

        float aspect = asteroidCamera.aspect;
        Vector2 planetDelta = viewport - PlanetCenter;
        planetDelta.x *= aspect;
        bool overPlanet = planetDelta.magnitude < 0.21f * Mathf.Min(1f, aspect);
        int picked = -1;
        float closestDepth = float.PositiveInfinity;
        for (int i = 0; i < asteroids.Length; i++)
        {
            if (!asteroids[i].gameObject.activeSelf)
                continue;
            Vector3 center = asteroidCamera.WorldToViewportPoint(asteroids[i].position);
            if (center.z <= 0f || center.z >= closestDepth || (overPlanet && center.z > PlanetDepth))
                continue;
            float radius = meshes[i].bounds.extents.magnitude * asteroids[i].lossyScale.x;
            Vector3 edge = asteroidCamera.WorldToViewportPoint(asteroids[i].position + asteroidCamera.transform.right * radius);
            float pixelRadius = Mathf.Max(5f, Mathf.Abs(edge.x - center.x) * Screen.width);
            Vector2 pixelDelta = Vector2.Scale(viewport - new Vector2(center.x, center.y),
                new Vector2(Screen.width, Screen.height));
            if (pixelDelta.sqrMagnitude <= pixelRadius * pixelRadius)
            {
                picked = i;
                closestDepth = center.z;
            }
        }
        return picked;
    }

    public Vector2 BeginAsteroidDrag(int index)
    {
        draggedAsteroid = index;
        Vector3 viewport = asteroidCamera.WorldToViewportPoint(asteroids[index].position);
        draggedViewport = new Vector2(viewport.x, viewport.y);
        return draggedViewport;
    }

    public void MoveAsteroid(Vector2 viewport)
    {
        draggedViewport = new Vector2(Mathf.Clamp01(viewport.x), Mathf.Clamp01(viewport.y));
    }

    public void AddDragSpin(float degrees)
    {
        if (draggedAsteroid >= 0)
            spinOffsets[draggedAsteroid] = Mathf.Repeat(spinOffsets[draggedAsteroid] + degrees, 360f);
    }

    public void EndAsteroidDrag()
    {
        if (draggedAsteroid < 0)
            return;
        int index = draggedAsteroid;
        Vector2 path = pathEnds[index] - pathStarts[index];
        float speed = path.magnitude / pathDurations[index];
        Vector2 direction = path.normalized;
        float margin = 0.2f / Mathf.Min(1f, asteroidCamera.aspect);
        float exitX = direction.x > 0f ? 1f + margin : -margin;
        float exitY = direction.y > 0f ? 1f + margin : -margin;
        float distanceX = Mathf.Abs(direction.x) > 0.0001f ? (exitX - draggedViewport.x) / direction.x : float.PositiveInfinity;
        float distanceY = Mathf.Abs(direction.y) > 0.0001f ? (exitY - draggedViewport.y) / direction.y : float.PositiveInfinity;
        float distance = Mathf.Min(distanceX, distanceY);
        pathStarts[index] = draggedViewport;
        pathEnds[index] = draggedViewport + direction * distance;
        pathDurations[index] = Mathf.Max(0.01f, distance / speed);
        pathTimes[index] = 0f;
        draggedAsteroid = -1;
    }

    public void Configure(int nearCount, int perDistantGroup, float nearDelay, float distantDelay,
        int largeBackgroundCount = 5, int largerBackgroundCount = 5)
    {
        nearAsteroidCount = Mathf.Clamp(nearCount, 0, 16);
        asteroidsPerGroup = Mathf.Clamp(perDistantGroup, 0, 32);
        largeBackgroundAsteroidCount = Mathf.Clamp(largeBackgroundCount, 0, 16);
        largerBackgroundAsteroidCount = Mathf.Clamp(largerBackgroundCount, 0, 16);
        nearRespawnDelay = Mathf.Max(0f, nearDelay);
        distantRespawnDelay = Mathf.Max(0f, distantDelay);
    }

    private void Start()
    {
        Shader shader = Resources.Load<Shader>("TitleAsteroid");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogError("The title asteroid shader is missing or unsupported.");
            enabled = false;
            return;
        }

        originalAsteroidCount = nearAsteroidCount + DistantGroupCount * asteroidsPerGroup;
        backgroundLayerStart = originalAsteroidCount + (DistantGroupCount - FarHalfFirstGroup) * asteroidsPerGroup;
        largerBackgroundLayerStart = backgroundLayerStart + largeBackgroundAsteroidCount;
        int asteroidCount = largerBackgroundLayerStart + largerBackgroundAsteroidCount;
        asteroids = new Transform[asteroidCount];
        meshes = new Mesh[asteroidCount];
        pathStarts = new Vector2[asteroidCount];
        pathEnds = new Vector2[asteroidCount];
        pathTimes = new float[asteroidCount];
        pathDurations = new float[asteroidCount];
        spinOffsets = new float[asteroidCount];

        asteroidMaterial = new Material(shader);
        pathRandom = new System.Random();
        cameraObject = new GameObject("TitleAsteroidCamera");
        cameraObject.transform.position = new Vector3(1000f, 1000f, 1000f);
        asteroidCamera = cameraObject.AddComponent<Camera>();
        asteroidCamera.clearFlags = CameraClearFlags.SolidColor;
        asteroidCamera.backgroundColor = Color.clear;
        asteroidCamera.cullingMask = 1 << AsteroidLayer;
        asteroidCamera.nearClipPlane = 0.1f;
        asteroidCamera.farClipPlane = 100f;
        asteroidCamera.fieldOfView = 50f;
        asteroidCamera.allowHDR = false;
        asteroidCamera.allowMSAA = false;

        GameObject imageObject = new GameObject("AsteroidOverlay");
        imageObject.transform.SetParent(transform, false);
        imageObject.transform.SetSiblingIndex(1);
        RectTransform rect = imageObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        image = imageObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        ResizeRenderTexture();

        for (int i = 0; i < asteroids.Length; i++)
        {
            GameObject asteroid = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            asteroid.name = "TitleAsteroid_" + i;
            asteroid.layer = AsteroidLayer;
            asteroid.transform.SetParent(cameraObject.transform, false);
            Destroy(asteroid.GetComponent<Collider>());
            MeshFilter filter = asteroid.GetComponent<MeshFilter>();
            meshes[i] = CreateRockMesh(filter.sharedMesh, i, i < nearAsteroidCount || i >= backgroundLayerStart);
            filter.sharedMesh = meshes[i];
            asteroid.GetComponent<MeshRenderer>().sharedMaterial = asteroidMaterial;
            asteroids[i] = asteroid.transform;
            CreatePath(i, true);
        }
    }

    private float RandomValue(float min, float max)
    {
        return Mathf.Lerp(min, max, (float)pathRandom.NextDouble());
    }

    private Vector2 EdgePoint(int edge, float margin, float along)
    {
        switch (edge)
        {
            case 0: return new Vector2(-margin, along);
            case 1: return new Vector2(1f + margin, along);
            case 2: return new Vector2(along, -margin);
            default: return new Vector2(along, 1f + margin);
        }
    }

    private void CreatePath(int index, bool initial)
    {
        float margin = 0.2f / Mathf.Min(1f, asteroidCamera.aspect);
        int entry = pathRandom.Next(4);
        int exit = (entry + 1 + pathRandom.Next(3)) % 4;
        Vector2 start = EdgePoint(entry, margin, RandomValue(0.06f, 0.94f));
        Vector2 end = EdgePoint(exit, margin, RandomValue(0.06f, 0.94f));
        Vector2 delta = end - start;
        float extension = margin / Mathf.Min(Mathf.Abs(delta.x) + 0.0001f, Mathf.Abs(delta.y) + 0.0001f);
        extension = Mathf.Min(extension, 1f);
        pathStarts[index] = start - delta * extension;
        pathEnds[index] = end + delta * extension;
        float distance = (pathEnds[index] - pathStarts[index]).magnitude;
        float speed = index < nearAsteroidCount ? RandomValue(0.014f, 0.022f) : RandomValue(0.006f, 0.013f);
        pathDurations[index] = distance / speed;
        pathTimes[index] = initial ? RandomValue(0f, pathDurations[index]) : 0f;
    }

    private static Mesh CreateRockMesh(Mesh source, int index, bool near)
    {
        Mesh mesh = Instantiate(source);
        mesh.name = "TitleRock_" + index;
        if (near)
            SubdivideRockMesh(mesh);
        Vector3[] vertices = mesh.vertices;
        float seed = index * 7.31f;
        bool irregular = index % 7 == 0;
        Vector3 shape;
        switch (index % 4)
        {
            case 1: shape = new Vector3(1f, 0.62f, 0.70f); break;
            case 2: shape = new Vector3(0.74f, 1f, 0.68f); break;
            case 3: shape = new Vector3(0.88f, 0.56f, 1f); break;
            default: shape = new Vector3(1f, 0.8f + (index % 8) * 0.025f, 0.9f); break;
        }
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 direction = vertices[i].normalized;
            float xy = Mathf.PerlinNoise(direction.x * 2.2f + seed + 20f, direction.y * 2.2f + 20f);
            float yz = Mathf.PerlinNoise(direction.y * 3.4f + seed + 20f, direction.z * 3.4f + 20f);
            float zx = Mathf.PerlinNoise(direction.z * 5.5f + seed + 20f, direction.x * 5.5f + 20f);
            float roughness = 0.72f + xy * 0.32f + yz * 0.22f + zx * 0.1f;
            if (near)
            {
                float detail = Mathf.PerlinNoise(direction.x * 11f + seed + 20f, direction.z * 11f + direction.y * 4f + 20f);
                roughness += (detail - 0.5f) * 0.13f;
            }
            if (irregular)
            {
                float lobe = Mathf.Max(0f, Vector3.Dot(direction, new Vector3(0.65f, 0.55f, 0.52f)));
                float notch = Mathf.Max(0f, Vector3.Dot(direction, new Vector3(-0.2f, 0.8f, -0.56f)));
                roughness *= 0.65f + 0.35f * lobe * lobe - 0.35f * notch * notch;
            }
            vertices[i] = Vector3.Scale(direction * roughness, shape);
        }
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SubdivideRockMesh(Mesh mesh)
    {
        Vector3[] source = mesh.vertices;
        int[] triangles = mesh.triangles;
        List<Vector3> vertices = new List<Vector3>();
        Dictionary<Vector3Int, int> weldedVertices = new Dictionary<Vector3Int, int>();
        int[] sourceIndices = new int[source.Length];
        for (int i = 0; i < source.Length; i++)
            sourceIndices[i] = AddRockVertex(source[i].normalized, vertices, weldedVertices);

        Dictionary<ulong, int> midpoints = new Dictionary<ulong, int>();
        int[] indices = new int[triangles.Length * 4];
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = sourceIndices[triangles[i]];
            int b = sourceIndices[triangles[i + 1]];
            int c = sourceIndices[triangles[i + 2]];
            int ab = RockMidpoint(a, b, vertices, weldedVertices, midpoints);
            int bc = RockMidpoint(b, c, vertices, weldedVertices, midpoints);
            int ca = RockMidpoint(c, a, vertices, weldedVertices, midpoints);
            int triangle = i * 4;
            indices[triangle] = a;
            indices[triangle + 1] = ab;
            indices[triangle + 2] = ca;
            indices[triangle + 3] = ab;
            indices[triangle + 4] = b;
            indices[triangle + 5] = bc;
            indices[triangle + 6] = ca;
            indices[triangle + 7] = bc;
            indices[triangle + 8] = c;
            indices[triangle + 9] = ab;
            indices[triangle + 10] = bc;
            indices[triangle + 11] = ca;
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.triangles = indices;
    }

    private static int AddRockVertex(Vector3 vertex, List<Vector3> vertices, Dictionary<Vector3Int, int> weldedVertices)
    {
        Vector3Int key = new Vector3Int(Mathf.RoundToInt(vertex.x * 100000f),
            Mathf.RoundToInt(vertex.y * 100000f), Mathf.RoundToInt(vertex.z * 100000f));
        int index;
        if (weldedVertices.TryGetValue(key, out index))
            return index;
        index = vertices.Count;
        vertices.Add(vertex);
        weldedVertices.Add(key, index);
        return index;
    }

    private static int RockMidpoint(int a, int b, List<Vector3> vertices,
        Dictionary<Vector3Int, int> weldedVertices, Dictionary<ulong, int> midpoints)
    {
        ulong key = ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
        int midpoint;
        if (midpoints.TryGetValue(key, out midpoint))
            return midpoint;
        midpoint = AddRockVertex((vertices[a] + vertices[b]).normalized, vertices, weldedVertices);
        midpoints.Add(key, midpoint);
        return midpoint;
    }

    private void Update()
    {
        if (asteroidCamera == null)
            return;

        if (screenWidth != Screen.width || screenHeight != Screen.height)
            ResizeRenderTexture();

        float screenScale = Mathf.Min(1f, asteroidCamera.aspect);
        Vector2 planetCenter = PlanetCenter;
        Vector3 planetLight = asteroidCamera.ViewportToWorldPoint(new Vector3(planetCenter.x, planetCenter.y, PlanetDepth));
        asteroidMaterial.SetVector("_PlanetLightPosition", planetLight);
        asteroidMaterial.SetVector("_PlanetViewport", new Vector4(planetCenter.x, planetCenter.y, asteroidCamera.aspect, 0.21f * screenScale));
        asteroidMaterial.SetFloat("_PlanetDepth", PlanetDepth);
        asteroidMaterial.SetFloat("_PlanetSpin", PlanetSpin);

        for (int i = 0; i < asteroids.Length; i++)
        {
            float seed = Mathf.Repeat(i * 0.618034f + 0.17f, 1f);
            bool near = i < nearAsteroidCount;
            bool largeBackground = i >= backgroundLayerStart;
            bool largerBackground = i >= largerBackgroundLayerStart;
            float depth;
            if (near)
                depth = 7f + seed * 3f;
            else if (largeBackground)
                depth = 50f + seed * 8f;
            else
            {
                int distantIndex = i < originalAsteroidCount
                    ? i - nearAsteroidCount
                    : (i - originalAsteroidCount) + FarHalfFirstGroup * asteroidsPerGroup;
                int group = distantIndex / asteroidsPerGroup;
                int member = distantIndex % asteroidsPerGroup;
                depth = 24f + group * 4f + member * 0.2f;
            }
            if (i != draggedAsteroid)
                pathTimes[i] += Time.deltaTime;
            if (pathTimes[i] >= pathDurations[i])
            {
                CreatePath(i, false);
                pathTimes[i] = -(near ? nearRespawnDelay : distantRespawnDelay);
            }
            if (pathTimes[i] < 0f)
            {
                asteroids[i].gameObject.SetActive(false);
                continue;
            }
            if (!asteroids[i].gameObject.activeSelf)
                asteroids[i].gameObject.SetActive(true);
            Vector2 viewport = i == draggedAsteroid
                ? draggedViewport
                : Vector2.Lerp(pathStarts[i], pathEnds[i], pathTimes[i] / pathDurations[i]);
            asteroids[i].position = asteroidCamera.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, depth));
            float size = largerBackground ? 0.20f + seed * 0.04f :
                largeBackground ? 0.12f + seed * 0.04f :
                near ? 0.12f + seed * 0.08f : 0.13f + seed * 0.13f;
            if (near && i == nearAsteroidCount - 1)
                size = 0.31f;
            else if (!largeBackground && depth > PlanetDepth)
                size = 0.06f + seed * 0.025f;
            asteroids[i].localScale = Vector3.one * size;
            asteroids[i].localRotation = Quaternion.Euler(Time.time * (7f + seed * 5f) + spinOffsets[i],
                i * 41f + Time.time * 5f + spinOffsets[i], i * 73f);
        }
    }

    private void ResizeRenderTexture()
    {
        screenWidth = Screen.width;
        screenHeight = Screen.height;
        int width = Mathf.Max(1, screenWidth);
        int height = Mathf.Max(1, screenHeight);
        RenderTexture previous = renderTexture;
        renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        renderTexture.name = "TitleAsteroids";
        renderTexture.Create();
        asteroidCamera.targetTexture = renderTexture;
        image.texture = renderTexture;
        if (previous != null)
        {
            previous.Release();
            Destroy(previous);
        }
    }

    private void OnDestroy()
    {
        if (asteroidCamera != null)
            asteroidCamera.targetTexture = null;
        if (cameraObject != null)
            Destroy(cameraObject);
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
        if (asteroidMaterial != null)
            Destroy(asteroidMaterial);
        if (meshes == null)
            return;
        foreach (Mesh mesh in meshes)
        {
            if (mesh != null)
                Destroy(mesh);
        }
    }
}
