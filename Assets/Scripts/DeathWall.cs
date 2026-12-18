using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class DeathWall : MonoBehaviour
{
    [Header("Targeting")]
    [Tooltip("The player the wall is chasing. Auto-detects if left empty.")]
    public Transform player;

    [Header("Speed & Progression")]
    [Tooltip("Starting distance behind the player along the chase direction.")]
    [Min(0f)] public float startDistanceBehind = 30f;
    [Tooltip("The starting speed of the wall.")]
    public float initialSpeed = 8f;
    [Tooltip("How much the wall's speed increases every second.")]
    public float speedAcceleration = 0.2f;
    
    [Header("Rubber-Banding (Catch-Up)")]
    [Tooltip("The maximum distance the wall is allowed to fall behind the player.")]
    public float maxDistanceBehind = 80f;
    [Tooltip("How much extra speed to add when trying to catch up to the player.")]
    public float catchUpSpeedBoost = 15f;

    [Header("Damage")]
    [Min(1)] public int damagePerTick = 1;
    [Min(0.1f)] public float damageInterval = 1f;

    [Header("Visuals (URP)")]
    [Tooltip("Assign a pre-made URP Material here. If empty, the script will try to generate one.")]
    public Material customURPMaterial;
    public Color wallColor = new Color(1f, 0.4f, 0f, 0.6f); // Translucent orange
    public Vector3 wallSize = new Vector3(500f, 500f, 10f);

    private float currentBaseSpeed;
    private Rigidbody playerRb;
    private PlayerStats playerStats;
    private float nextDamageAt;
    private Material dynamicallyCreatedMaterial;
    private BoxCollider col;
    private PlayerWakeUp wakeUp;

    void Start()
    {
        currentBaseSpeed = initialSpeed;

        if (player == null)
        {
            PlayerController pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        if (player != null)
        {
            playerRb = player.GetComponent<Rigidbody>();
            playerStats = player.GetComponentInParent<PlayerStats>();
            wakeUp = player.GetComponentInChildren<PlayerWakeUp>();
            if (playerStats == null)
                Debug.LogError("DeathWall requires PlayerStats on the target player.", this);
            transform.position = player.position - Vector3.forward * Mathf.Max(0f, startDistanceBehind);
        }
        else
            Debug.LogError("DeathWall could not find a player to chase.", this);

        SetupVisualsAndPhysics();
    }

    private void SetupVisualsAndPhysics()
    {
        transform.localScale = wallSize;

        col = GetComponent<BoxCollider>();
        col.isTrigger = true;

        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf.sharedMesh == null)
        {
            GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mf.sharedMesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tempCube);
        }

        MeshRenderer mr = GetComponent<MeshRenderer>();

        // URP Material Handling
        if (customURPMaterial != null)
        {
            mr.material = customURPMaterial;
            // Optionally override the color if you still want the script to control the tint
            mr.material.SetColor("_BaseColor", wallColor); 
        }
        else
        {
            // Fallback: Attempt to generate a URP Unlit Transparent material via code
            Shader urpShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpShader != null)
            {
                dynamicallyCreatedMaterial = new Material(urpShader);
                
                // URP specific properties for transparency
                dynamicallyCreatedMaterial.SetFloat("_Surface", 1.0f); // 1 = Transparent
                dynamicallyCreatedMaterial.SetFloat("_Blend", 0.0f);   // 0 = Alpha Blending
                dynamicallyCreatedMaterial.SetFloat("_ZWrite", 0.0f);  // ZWrite Off
                dynamicallyCreatedMaterial.SetColor("_BaseColor", wallColor);
                
                // Standard Unity rendering blends
                dynamicallyCreatedMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                dynamicallyCreatedMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                dynamicallyCreatedMaterial.renderQueue = 3000;

                mr.material = dynamicallyCreatedMaterial;
            }
            else
            {
                Debug.LogError("URP Shader not found! Ensure your project is setup for URP or assign a custom material.");
            }
        }
    }

    void Update()
    {
        if (wakeUp != null && wakeUp.IsWakingUp) return;
        if (player == null) return;

        currentBaseSpeed += speedAcceleration * Time.deltaTime;
        float actualMoveSpeed = currentBaseSpeed;

        float distanceBehind = player.position.z - transform.position.z;

        if (distanceBehind > maxDistanceBehind)
        {
            float playerZVelocity = (playerRb != null) ? Mathf.Max(0, playerRb.linearVelocity.z) : 0f;
            float requiredCatchupSpeed = playerZVelocity + catchUpSpeedBoost;
            actualMoveSpeed = Mathf.Max(currentBaseSpeed, requiredCatchupSpeed);
        }

        Vector3 newPos = transform.position;
        newPos.z += actualMoveSpeed * Time.deltaTime;
        newPos.x = Mathf.Lerp(newPos.x, player.position.x, Time.deltaTime * 3f);
        newPos.y = Mathf.Lerp(newPos.y, player.position.y, Time.deltaTime * 3f);
        transform.position = newPos;

        if (transform.position.z + (transform.lossyScale.z / 2f) >= player.position.z)
        {
            if (playerStats != null && Time.time >= nextDamageAt)
            {
                playerStats.TakeDamage(Mathf.Max(1, damagePerTick));
                nextDamageAt = Time.time + Mathf.Max(0.1f, damageInterval);
            }
        }
        else
            nextDamageAt = 0f;
    }
}