using UnityEngine;

[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Rigidbody))]
public class HoverController : MonoBehaviour
{
    [Header("Body")] [SerializeField] private float bodyHeight = 2f;
    [SerializeField] private float bodyRadius = 0.5f;

    [Tooltip("Replace the enemy's visuals with a primitive capsule stand-in body (existing renderers are disabled).")]
    [SerializeField]
    private bool generateTempBody = true;

    [SerializeField] private Color tempBodyColor = new Color(0.8f, 0.2f, 0.2f);

    [Header("Suspension (Hover/Stand)")] [SerializeField]
    private bool hoverEnabled = true;

    [SerializeField] private LayerMask groundLayer = ~0;
    [Tooltip("Body-centre height above ground. Keep at least half the body height.")]
    [SerializeField] private float rideHeight = 1.1f;
    [SerializeField] private float rideSpringStrength = 150f;
    [SerializeField] private float rideDamping = 25f;
    [SerializeField] private float groundSnapExtra = 0.75f;
    [SerializeField] private float maxSuspensionForce = 120f;

    [Header("Environment")] [Range(0f, 90f)] [SerializeField]
    private float slopeLimitDegrees = 45f;

    [SerializeField] private float gravityScale = 3f;
    [SerializeField] private float maxFallSpeed = 50f;

    public bool IsGrounded { get; private set; }

    public Vector3 GroundNormal { get; private set; } = Vector3.up;

    // Height of the surface under the body; the NavMeshAgent must be kept here, not at the body's bottom (which floats rideHeight above it)
    public float FeetY { get; private set; }
    public float BodyRadius => bodyRadius;
    public float BodyHeight => bodyHeight;
    public float NavigationHeight => Mathf.Max(bodyHeight, RideHeight + bodyHeight * 0.5f);
    public float SlopeLimitDegrees => slopeLimitDegrees;
    public float StandingHeight => RideHeight;
    private float RideHeight => Mathf.Max(rideHeight, bodyHeight * 0.5f);

    private Rigidbody rb;
    private readonly RaycastHit[] groundHits = new RaycastHit[32];
    private bool warnedAboutProbe;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        FeetY = transform.position.y - RideHeight;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        rb.freezeRotation = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        CapsuleCollider bodyCollider = null;
        foreach (var capsule in GetComponents<CapsuleCollider>())
            if (!capsule.isTrigger)
            {
                bodyCollider = capsule;
                break;
            }

        if (bodyCollider == null)
            bodyCollider = gameObject.AddComponent<CapsuleCollider>();
        bodyCollider.enabled = true;
        bodyCollider.center = Vector3.zero;
        bodyCollider.direction = 1;
        bodyCollider.radius = bodyRadius;
        bodyCollider.height = Mathf.Max(bodyHeight, bodyRadius * 2f);

        if (generateTempBody)
            CreateTempBody();
    }

    private void CreateTempBody()
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            r.enabled = false;

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "TempBody";
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(transform, false);
        body.transform.localPosition = Vector3.zero;
        // Unity's capsule is 2 units tall and 1 wide
        body.transform.localScale = new Vector3(bodyRadius * 2f, bodyHeight * 0.5f, bodyRadius * 2f);
        body.GetComponent<Renderer>().material.color = tempBodyColor;
    }

    private void FixedUpdate()
    {
        rb.useGravity = false;

        if (hoverEnabled)
            ApplySuspension();
        else
        {
            IsGrounded = false;
            GroundNormal = Vector3.up;
        }

        if (IsGrounded)
        {
            rb.AddForce(Vector3.down * 5f, ForceMode.Acceleration);
        }
        else
        {
            rb.AddForce(Physics.gravity * gravityScale, ForceMode.Acceleration);
        }

        if (rb.linearVelocity.y < -maxFallSpeed)
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, -maxFallSpeed, rb.linearVelocity.z);
    }

    private void ApplySuspension()
    {
        float snapExtra = IsGrounded ? groundSnapExtra : 0f;
        // Extend the probe by this step's downward travel so fast falls can't skip past thin ground
        float fallReach = Mathf.Max(0f, -rb.linearVelocity.y) * Time.fixedDeltaTime;
        float maxDist = RideHeight + 0.5f + snapExtra + fallReach;

        FeetY = rb.position.y - RideHeight;

        if (TryGetGroundBelow(rb.position, maxDist, out RaycastHit hit))
        {
            GroundNormal = hit.normal;
            FeetY = hit.point.y;
            IsGrounded = IsWalkable(hit.normal) &&
                         hit.distance <= RideHeight + 0.5f + snapExtra;
            if (!IsGrounded) return;

            float offset = RideHeight - hit.distance;
            // Damp only motion into/away from the surface, so climbing a slope isn't treated as vertical motion to resist
            float velAlongNormal = Vector3.Dot(rb.linearVelocity, GroundNormal);
            float force = Mathf.Clamp(offset * rideSpringStrength - velAlongNormal * rideDamping, -maxSuspensionForce,
                maxSuspensionForce);
            rb.AddForce(Vector3.up * force, ForceMode.Acceleration);
        }
        else
        {
            IsGrounded = false;
            GroundNormal = Vector3.up;
        }
    }

    public bool IsWalkable(Vector3 normal)
    {
        return Vector3.Angle(normal, Vector3.up) <= slopeLimitDegrees;
    }

    public bool TryGetGroundBelow(Vector3 origin, float distance, out RaycastHit hit)
    {
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, distance,
            groundLayer, QueryTriggerInteraction.Ignore);
        hit = default;
        if (count == groundHits.Length)
        {
            if (!warnedAboutProbe)
            {
                Debug.LogWarning("Enemy ground probe overflowed. Check overlapping environment colliders.", this);
                warnedAboutProbe = true;
            }

            return false;
        }

        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var candidate = groundHits[i];
            if (candidate.collider.attachedRigidbody == rb ||
                candidate.collider.GetComponentInParent<HoverController>() != null ||
                candidate.distance >= nearest)
                continue;
            nearest = candidate.distance;
            hit = candidate;
        }

        return nearest < float.PositiveInfinity;
    }

    public void SetHoverEnabled(bool enabled)
    {
        hoverEnabled = enabled;
    }
}