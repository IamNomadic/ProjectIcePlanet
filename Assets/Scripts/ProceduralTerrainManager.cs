using System.Collections.Generic;
using UnityEngine;

public class ProceduralTerrainManager : MonoBehaviour
{
    [Header("Player & Generation Range")]
    public Transform playerTransform;
    public int chunksBehindPlayer = 3; 
    public int chunksAheadOfPlayer = 6; 

    [Header("Chunk Base Settings")]
    public Material terrainMaterial; 
    public float chunkLength = 50f;
    public float chunkWidth = 250f; 
    public int xResolution = 100;   
    public int zResolution = 20;

    [Header("Grid Alignment (Structure Mode)")]
    public bool alignToGrid = false;
    public float gridSize = 10f;
    
    [Header("Ravine Shape Morphing")]
    public float profileChangeSpeed = 0.01f;
    public float depthGrowthRate = 0.002f;
    [Range(0f, 1f)] public float depthStretchPercentage = 0.5f;
    [Range(0f, 1f)] public float widthExpansionPercentage = 0.25f;
[Range(0f, 1f)] public float obstacleSizeGrowthPercentage = 0.25f;
    [Range(-1f, 1f)] public float obstacleSpawnChanceGrowth = 0.1f;

    [Header("Zones (1-6 Base, 7 Depth)")]
    public float minCenterWidth = 10f;
    public float maxCenterWidth = 25f;
    public float minLowerWallHeight = 10f;
    public float maxLowerWallHeight = 25f;
    [Range(10f, 90f)] public float minLowerWallAngle = 45f;
    [Range(10f, 90f)] public float maxLowerWallAngle = 75f;
    public float minLowerLedgeWidth = 0f; 
    public float maxLowerLedgeWidth = 15f;
    public float minMiddleWallHeight = 10f;
    public float maxMiddleWallHeight = 25f;
    [Range(10f, 90f)] public float minMiddleWallAngle = 45f;
    [Range(10f, 90f)] public float maxMiddleWallAngle = 75f;
    public float minUpperLedgeWidth = 0f; 
    public float maxUpperLedgeWidth = 15f;
    public float minUpperWallHeight = 15f;
    public float maxUpperWallHeight = 40f;
    [Range(10f, 90f)] public float minUpperWallAngle = 70f;
    [Range(10f, 90f)] public float maxUpperWallAngle = 90f; 
    public float minDepthWallBaseHeight = 5f;
    public float maxDepthWallBaseHeight = 15f;
    [Range(10f, 90f)] public float minDepthWallAngle = 75f;
    [Range(10f, 90f)] public float maxDepthWallAngle = 85f;

    [Header("Noise & Bending")]
    public float wallNoiseFrequency = 0.2f;
    public float wallNoiseStrength = 3f;
    public float bendFrequency = 0.005f; 
    public float bendAmplitude = 40f;    
    public float seed = 0f;              

    [Header("Floor Elevation & Tilt (Hills)")]
    public float globalTiltBias = 0.1f; 
    public float macroHillFrequency = 0.002f; 
    public float minMacroHillHeight = 15f;
    public float maxMacroHillHeight = 35f;
    public float hillFrequency = 0.01f;       
    public float minHillHeight = 5f;
    public float maxHillHeight = 15f;
    public float microBumpFrequency = 0.05f;  
    public float minMicroBumpStrength = 0.5f; 
    public float maxMicroBumpStrength = 2.5f; 

    [Header("Global Obstacle Settings")]
    public float obstacleMaterialTiling = 0.2f;

    [Header("Obstacles (Seamless Floor Ramps)")]
    public bool generateRamps = true;
    public Material rampMaterial;
    [Range(0f, 1f)] public float rampSpawnChance = 0.55f;
    public float minRampSpacing = 10f, maxRampSpacing = 30f;
    public float minRampWidth = 6f, maxRampWidth = 12f;
    public float minRampRise = 3f, maxRampRise = 6f;                 // Elevation above floor
    public float minRampSlantLength = 12f, maxRampSlantLength = 22f;  // Incline run
    public float minRampPlatformLength = 10f, maxRampPlatformLength = 20f;
    public float rampGroundEmbedDepth = 3.5f;                         // Extends deep into the ground

    [Header("Obstacles (Pillars)")]
    public bool generatePillars = true; 
    public Material pillarMaterial; 
    [Range(0f, 1f)] public float pillarSpawnChance = 0.55f;
    public float minPillarWidth = 2f, maxPillarWidth = 10f;
    public float minPillarHeight = 2f, maxPillarHeight = 10f;
    public float minPillarLength = 2f, maxPillarLength = 10f;
    public float minPillarSpawnHeight = 2f, maxPillarSpawnHeight = 60f; 
    [Range(0f, 1f)] public float pillarEmbedRatio = 0.5f; 

    [Header("Obstacles (Walls - Tall & Thin)")]
    public bool generateWalls = true;
    public Material wallMaterial;
    [Range(0f, 1f)] public float wallSpawnChance = 0.45f;
    public float minWallWidth = 2f, maxWallWidth = 5f;
    public float minWallHeight = 14f, maxWallHeight = 32f;
    public float minWallLength = 10f, maxWallLength = 25f;
    public float minWallSpawnHeight = 2f, maxWallSpawnHeight = 60f; 
    [Range(0f, 1f)] public float wallEmbedRatio = 0.5f;
    [Range(1, 10)] public int minWallBunchSize = 2;
    [Range(1, 10)] public int maxWallBunchSize = 5;

    [Header("Obstacles (Floors - Wide & Short Platforms)")]
    public bool generateFloors = true;
    public Material floorMaterial;
    [Range(0f, 1f)] public float floorSpawnChance = 0.45f;
    public float minFloorWidth = 8f, maxFloorWidth = 18f;
    public float minFloorHeight = 1f, maxFloorHeight = 3f;
    public float minFloorLength = 8f, maxFloorLength = 22f;
    public float minFloorSpawnHeight = 2f, maxFloorSpawnHeight = 60f; 
    [Range(0f, 1f)] public float floorEmbedRatio = 0.5f;
    [Range(1, 10)] public int minFloorBunchSize = 2;
    [Range(1, 10)] public int maxFloorBunchSize = 5;

    [Header("Obstacles (Ledges)")]
    public bool generateLedges = true;
    public Material ledgeMaterial;
    [Range(0f, 1f)] public float ledgeSpawnChance = 0.8f;
    public float minLedgeWidth = 5f, maxLedgeWidth = 15f;
    public float minLedgeHeight = 1f, maxLedgeHeight = 4f;
    public float minLedgeLength = 10f, maxLedgeLength = 30f;
    [Range(0f, 1f)] public float ledgeEmbedRatio = 0.5f;
    public float ledgeVerticalOffset = -1f;

    private float spawnZ = 0.0f;
    private readonly Dictionary<int, ProceduralRavineChunk> activeChunks = new Dictionary<int, ProceduralRavineChunk>();
    private readonly List<int> chunksToRecycle = new List<int>();
    
    [HideInInspector] public float nextLeftLedgeZ = 0f;
    [HideInInspector] public float nextRightLedgeZ = 0f;
    [HideInInspector] public float nextRampZ = 0f;
    [HideInInspector] public float[] nextPathRampZ = new float[5];

    public int[] cachedTriangles { get; private set; }
    public Vector2[] baseCubeUVs { get; private set; }
    public Vector3[] baseCubeNormals { get; private set; }

    private Queue<ProceduralRavineChunk> chunkPool = new Queue<ProceduralRavineChunk>();
    private Queue<GameObject> pillarPool = new Queue<GameObject>();
    private Queue<GameObject> wallPool = new Queue<GameObject>();
    private Queue<GameObject> floorPool = new Queue<GameObject>();
    private Queue<GameObject> ledgePool = new Queue<GameObject>();
    private Queue<GameObject> rampPool = new Queue<GameObject>();

    void Awake()
    {
        int trisCount = 0;
        cachedTriangles = new int[xResolution * zResolution * 6];
        for (int z = 0, vert = 0; z < zResolution; z++, vert++)
        {
            for (int x = 0; x < xResolution; x++, vert++, trisCount += 6)
            {
                cachedTriangles[trisCount + 0] = vert + 0;
                cachedTriangles[trisCount + 1] = vert + xResolution + 1;
                cachedTriangles[trisCount + 2] = vert + 1;
                cachedTriangles[trisCount + 3] = vert + 1;
                cachedTriangles[trisCount + 4] = vert + xResolution + 1;
                cachedTriangles[trisCount + 5] = vert + xResolution + 2;
            }
        }

        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Mesh cubeMesh = temp.GetComponent<MeshFilter>().sharedMesh;
        baseCubeUVs = cubeMesh.uv;
        baseCubeNormals = cubeMesh.normals;
        Destroy(temp);
    }

    void Start()
    {
        seed = Random.Range(0f, 10000f);
        if (playerTransform == null || chunkLength <= 0f)
        {
            Debug.LogError("ProceduralTerrainManager requires a player and a positive chunk length.", this);
            enabled = false;
            return;
        }

        int playerChunk = Mathf.FloorToInt(playerTransform.position.z / chunkLength);
        spawnZ = (playerChunk - Mathf.Max(0, chunksBehindPlayer)) * chunkLength;
        ResetObstaclePositions(spawnZ);
        UpdateChunks();
    }

    void Update()
    {
        UpdateChunks();
    }

    private void UpdateChunks()
    {
        int playerChunk = Mathf.FloorToInt(playerTransform.position.z / chunkLength);
        int first = playerChunk - Mathf.Max(0, chunksBehindPlayer);
        int last = playerChunk + Mathf.Max(0, chunksAheadOfPlayer);

        chunksToRecycle.Clear();
        foreach (var entry in activeChunks)
        {
            if (entry.Key < first || entry.Key > last)
                chunksToRecycle.Add(entry.Key);
        }
        foreach (int index in chunksToRecycle)
            RecycleChunk(index);

        for (int index = first; index <= last; index++)
        {
            if (!activeChunks.ContainsKey(index))
                SpawnChunk(index);
        }
    }

    private void ResetObstaclePositions(float startZ)
    {
        nextLeftLedgeZ = startZ;
        nextRightLedgeZ = startZ;
        nextRampZ = startZ;
        if (nextPathRampZ == null || nextPathRampZ.Length != 5) nextPathRampZ = new float[5];
        for (int i = 0; i < nextPathRampZ.Length; i++) nextPathRampZ[i] = startZ;
    }

    private void SpawnChunk(int index)
    {
        float startZ = index * chunkLength;
        bool generatingBehind = startZ < spawnZ;
        float savedLeft = nextLeftLedgeZ;
        float savedRight = nextRightLedgeZ;
        float savedRamp = nextRampZ;
        float[] savedPathRamps = generatingBehind ? (float[])nextPathRampZ.Clone() : null;
        if (generatingBehind || startZ > spawnZ)
            ResetObstaclePositions(startZ);

        ProceduralRavineChunk chunk;
        if (chunkPool.Count > 0)
        {
            chunk = chunkPool.Dequeue();
            chunk.gameObject.SetActive(true);
        }
        else
        {
            GameObject chunkObj = new GameObject("RavineChunk");
            chunkObj.transform.SetParent(transform);
            MeshRenderer renderer = chunkObj.AddComponent<MeshRenderer>();
            renderer.material = terrainMaterial;
            chunk = chunkObj.AddComponent<ProceduralRavineChunk>();
            chunk.Initialize(this); 
        }

        chunk.transform.position = new Vector3(0, 0, startZ);
        chunk.gameObject.name = "RavineChunk_" + startZ;

        chunk.GenerateChunk(this, startZ);

        bool isSafeZone = startZ >= -chunkLength && startZ <= chunkLength * 2;
        if (generateRamps && !isSafeZone) chunk.GenerateRamps(this, startZ);
        if (generatePillars && !isSafeZone) chunk.GeneratePillars(this, startZ);
        if (generateWalls && !isSafeZone) chunk.GenerateWalls(this, startZ);
        if (generateFloors && !isSafeZone) chunk.GenerateFloors(this, startZ);
        if (generateLedges && !isSafeZone) chunk.GenerateLedges(this, startZ);

        activeChunks.Add(index, chunk);
        if (generatingBehind)
        {
            nextLeftLedgeZ = savedLeft;
            nextRightLedgeZ = savedRight;
            nextRampZ = savedRamp;
            nextPathRampZ = savedPathRamps;
        }
        else
            spawnZ = startZ + chunkLength;
    }

    private void RecycleChunk(int index)
    {
        ProceduralRavineChunk oldChunk = activeChunks[index];
        activeChunks.Remove(index);
        oldChunk.ReturnObstaclesToPools(this);
        oldChunk.gameObject.SetActive(false);
        chunkPool.Enqueue(oldChunk);
    }

    public GameObject GetObstacle(Queue<GameObject> pool, Material mat)
    {
        if (pool.Count > 0)
        {
            GameObject obj = pool.Dequeue();
            obj.SetActive(true);
            return obj;
        }

        GameObject newObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        newObj.GetComponent<MeshFilter>().mesh = Instantiate(newObj.GetComponent<MeshFilter>().sharedMesh);
        if (mat != null) newObj.GetComponent<MeshRenderer>().material = mat;
        return newObj;
    }

    public GameObject GetRampObstacle(Material mat)
    {
        if (rampPool.Count > 0)
        {
            GameObject obj = rampPool.Dequeue();
            obj.SetActive(true);
            return obj;
        }

        GameObject newObj = new GameObject("ProceduralRampMesh");
        MeshFilter mf = newObj.AddComponent<MeshFilter>();
        Mesh m = new Mesh();
        m.MarkDynamic();
        mf.sharedMesh = m;
        MeshRenderer mr = newObj.AddComponent<MeshRenderer>();
        mr.material = (mat != null) ? mat : terrainMaterial;
        newObj.AddComponent<MeshCollider>();
        return newObj;
    }

    public void ReturnObstacle(GameObject obj, Queue<GameObject> pool)
    {
        obj.SetActive(false);
        pool.Enqueue(obj);
    }

    public Queue<GameObject> PillarPool => pillarPool;
    public Queue<GameObject> WallPool => wallPool;
    public Queue<GameObject> FloorPool => floorPool;
    public Queue<GameObject> LedgePool => ledgePool;
    public Queue<GameObject> RampPool => rampPool;
}