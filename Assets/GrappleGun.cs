using UnityEngine;
using UnityEngine.InputSystem;

public class GrapplingGun : MonoBehaviour
{
    [Header("State")]
    [SerializeField] private bool isEquipped = false;

    [Header("References")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Transform gunTip;
    [SerializeField] private Transform cam;
    [SerializeField] private LineRenderer lineRenderer;

    [Header("Settings")]
    [SerializeField] private GameObject hookPrefab;
    [SerializeField] private float shootForce = 30f;
    [Tooltip("Scales both the grapple swing acceleration and the maximum speed gained from swing input.")]
    [SerializeField, Min(0f)] private float swingSpeedModifier = 1.5f;
    [SerializeField] private LayerMask grappleableLayers;
    [SerializeField] private LayerMask obstacleLayers;

    [Header("Retraction")]
    [SerializeField] private float maxRetractSpeed = 15f; // Renamed for clarity
    [SerializeField] private float retractAcceleration = 25f; // How quickly it reaches max speed
    [SerializeField] private float minRopeLength = 2f;

    [Tooltip("How much of the speed lost when the rope first goes taut is redirected into the swing. 0 = old behavior, 1 = keep full speed.")]
    [SerializeField, Range(0f, 1f)] private float momentumConservation = 0.8f;

    [Header("Rope Bending")]
    [SerializeField] private int maxBends = 3;
    [SerializeField] private float bendSkinWidth = 0.05f; // Pushes bend points off the surface to avoid re-detecting it

    [Header("Input")]
    [SerializeField] private InputActionReference grappleAction;
    [SerializeField] private InputActionReference retractAction;

    private Vector3 currentGrapplePoint;
    private GrappleProjectile currentHook;
    private bool isGrappling;

    private bool wasTaut;
    private const float TautTolerance = 0.05f;

    private const int MaxBendsPerStep = 3;
    private const int SweepSamples = 4;
    private const float PivotClearance = 0.1f;
    private const float PlayerClearance = 0.2f;

    private readonly System.Collections.Generic.List<Vector3> bendPoints = new();
    private readonly System.Collections.Generic.List<Vector3> bendTurnAxes = new();
    private Vector3 lastClearPos;

    private float ropeLength;
    private float currentRetractSpeed; // Tracks the buildup of speed
    private Rigidbody playerRb;
    private Vector3 prevPlayerPos;

    private void Awake()
    {
        if (lineRenderer == null) lineRenderer = GetComponent<LineRenderer>();
    }

    private void Start()
    {
        if (playerController != null)
        {
            playerRb = playerController.GetComponent<Rigidbody>();
        }
    }

    private void OnEnable()
    {
        GameSettings.BindingsChanged += ApplyBindings;
        ApplyBindings();
        if (grappleAction != null)
        {
            grappleAction.action.Enable();
            grappleAction.action.performed += OnGrapplePressed;
            grappleAction.action.canceled += OnGrappleReleased;
        }

        if (retractAction != null)
        {
            retractAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        GameSettings.BindingsChanged -= ApplyBindings;
        if (grappleAction != null)
        {
            grappleAction.action.performed -= OnGrapplePressed;
            grappleAction.action.canceled -= OnGrappleReleased;
            grappleAction.action.Disable();
        }

        if (retractAction != null)
        {
            retractAction.action.Disable();
        }
    }

    public void Equip()
    {
        isEquipped = true;
    }

    public void Unequip()
    {
        isEquipped = false;
        StopGrapple();
    }

    private void FixedUpdate()
    {
        if (!isEquipped) return;

        if (isGrappling || currentHook != null)
        {
            CheckLineOfSight();
        }

        if (isGrappling)
        {
            HandleRetraction();
            ApplyRigidGrappleConstraint();

            if (playerController != null) playerController.UpdateGrappleConstraint(GetActivePivot());
        }

        if (playerRb != null) prevPlayerPos = playerRb.position;
    }

    private void LateUpdate()
    {
        DrawRope();
    }

    private void ApplyBindings()
    {
        if (grappleAction != null) GameSettings.LoadBinding(grappleAction.action);
        if (retractAction != null) GameSettings.LoadBinding(retractAction.action);
    }

    private void OnGrapplePressed(InputAction.CallbackContext context)
    {
        if (Time.timeScale == 0f) return;
        if (!isEquipped) return;
        ShootHook();
    }

    private void OnGrappleReleased(InputAction.CallbackContext context)
    {
        if (!isEquipped) return;
        StopGrapple();
    }

    private void ShootHook()
    {
        if (isGrappling) StopGrapple();
        if (currentHook != null) Destroy(currentHook.gameObject);

        // --- NEW AIMING LOGIC ---
        // Raycast from the center of the camera forward to find what we're looking at
        Vector3 targetPoint;
        if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 1000f))
        {
            targetPoint = hit.point;
        }
        else
        {
            // If the raycast doesn't hit anything, pick a point really far away in the looking direction
            targetPoint = cam.position + cam.forward * 1000f;
        }

        // Get the direction from the gun tip to the target point
        Vector3 shootDirection = (targetPoint - gunTip.position).normalized;

        // Instantiate the hook facing the actual target point instead of just the camera's raw rotation
        GameObject hookObj = Instantiate(hookPrefab, gunTip.position, Quaternion.LookRotation(shootDirection));
        // ------------------------

        currentHook = hookObj.GetComponent<GrappleProjectile>();
        currentHook.Initialize(this, shootForce, grappleableLayers);
    }

    public void StartSwing(Vector3 hitPoint)
    {
        isGrappling = true;
        currentGrapplePoint = hitPoint;
        currentRetractSpeed = 0f; // Reset speed when a new swing starts
        wasTaut = false;
        bendPoints.Clear();
        bendTurnAxes.Clear();

        if (playerController != null)
        {
            playerController.UpdateGrappleConstraint(hitPoint);
            playerController.SetGrappleState(true);
            playerController.SetGrappleSwingSpeedModifier(swingSpeedModifier);
            ropeLength = Vector3.Distance(playerController.transform.position, hitPoint);
        }

        if (playerRb != null) prevPlayerPos = lastClearPos = playerRb.position;
    }

    public void StopGrapple()
    {
        isGrappling = false;
        currentRetractSpeed = 0f; // Clear stored speed
        bendPoints.Clear();
        bendTurnAxes.Clear();

        if (playerController != null)
        {
            playerController.SetGrappleState(false);
            playerController.SetGrappleSwingSpeedModifier(1f);
        }

        if (currentHook != null) Destroy(currentHook.gameObject);
        if (lineRenderer != null) lineRenderer.positionCount = 0;
    }

    // The pivot the player currently swings around: the last bend if the rope has wrapped, otherwise the anchor.
    private Vector3 GetActivePivot()
    {
        return bendPoints.Count > 0 ? bendPoints[^1] : currentGrapplePoint;
    }

    private void CheckLineOfSight()
    {
        if (!isGrappling)
        {
            // Hook still in flight/attached but not yet swinging: break the shot if the view is blocked.
            Vector3 startPos = gunTip.position;
            Vector3 targetPos = currentHook.transform.position;
            Vector3 dir = (targetPos - startPos).normalized;
            float dist = Vector3.Distance(startPos, targetPos) - 0.2f;

            if (dist > 0 && Physics.Raycast(startPos, dir, out RaycastHit hit, dist, obstacleLayers))
            {
                StopGrapple();
            }
            return;
        }

        TryUnwrapBend();
        TryAddBend();
    }

    private void TryAddBend()
    {
        if (playerRb == null) return;

        Vector3 playerPos = playerRb.position;

        // Sweep from the last position known to have a clear rope, not just last frame's, so a rope that was already
        // blocked for a frame still bends at the edge instead of on whatever face the ray happens to hit.
        Vector3 from = lastClearPos;

        // A single step can wrap around more than one edge, so keep adding bends until the rope is clear.
        for (int i = 0; i < MaxBendsPerStep; i++)
        {
            Vector3 pivot = GetActivePivot();
            bool found = FindBlockingHit(pivot, from, playerPos, out RaycastHit hit, out Vector3 blockedPos);

            Debug.DrawLine(playerPos, pivot, found ? Color.red : Color.green);

            if (!found)
            {
                lastClearPos = playerPos;
                return;
            }

            if (bendPoints.Count >= maxBends)
            {
                // Too many creases for the rope to hold any longer.
                StopGrapple();
                return;
            }

            Vector3 bend = hit.point + hit.normal * bendSkinWidth;
            bendPoints.Add(bend);
            bendTurnAxes.Add(Vector3.Cross(bend - pivot, playerPos - bend).normalized);

            // Relative to the new bend, the edge crossing point is the last known-clear spot.
            from = blockedPos;
        }
    }

    // Finds the first obstacle hit, nearest the pivot, as the player moves from 'from' to 'to'.
    // Intermediate samples catch thin obstacles that sit between the two positions, and bisection narrows the hit to the edge being crossed.
    private bool FindBlockingHit(Vector3 pivot, Vector3 from, Vector3 to, out RaycastHit hit, out Vector3 blockedPos)
    {
        hit = default;
        blockedPos = from;

        if (LineBlocked(pivot, from, out hit)) return true;

        float clearT = 0f;
        float blockedT = -1f;
        for (int i = 1; i <= SweepSamples; i++)
        {
            float t = (float)i / SweepSamples;
            if (LineBlocked(pivot, Vector3.Lerp(from, to, t), out _))
            {
                blockedT = t;
                break;
            }
            clearT = t;
        }

        if (blockedT < 0f) return false;

        for (int i = 0; i < 6; i++)
        {
            float mid = (clearT + blockedT) * 0.5f;
            if (LineBlocked(pivot, Vector3.Lerp(from, to, mid), out _)) blockedT = mid;
            else clearT = mid;
        }

        blockedPos = Vector3.Lerp(from, to, blockedT);
        return LineBlocked(pivot, blockedPos, out hit);
    }

    private void TryUnwrapBend()
    {
        if (bendPoints.Count == 0 || playerRb == null) return;

        Vector3 playerPos = playerRb.position;
        Vector3 previousPivot = bendPoints.Count > 1 ? bendPoints[^2] : currentGrapplePoint;
        Vector3 bend = bendPoints[^1];

        // The rope only unwraps once it has swung back across the bend; a merely clear line (e.g. grazing the corner) isn't enough.
        Vector3 turn = Vector3.Cross(bend - previousPivot, playerPos - bend);
        if (Vector3.Dot(turn, bendTurnAxes[^1]) > 0f) return;

        bool blockedNow = LineBlocked(previousPivot, playerPos, out _);
        bool blockedPrev = LineBlocked(previousPivot, prevPlayerPos, out _);
        bool blocked = blockedNow || blockedPrev;

        Debug.DrawLine(playerPos, previousPivot, blocked ? Color.yellow : Color.cyan);

        // Only release the bend once the path is clear from both this frame and last, to avoid releasing mid-sweep.
        if (!blocked)
        {
            bendPoints.RemoveAt(bendPoints.Count - 1);
            bendTurnAxes.RemoveAt(bendTurnAxes.Count - 1);
            lastClearPos = playerPos;
        }
    }

    // Casts from the pivot toward the player so the nearest obstacle to the pivot is reported, which is where the rope should bend.
    // Starting just off the pivot avoids re-hitting the surface the anchor or bend sits on.
    private bool LineBlocked(Vector3 pivot, Vector3 target, out RaycastHit hit)
    {
        hit = default;
        Vector3 offset = target - pivot;
        float length = offset.magnitude;
        float dist = length - PivotClearance - PlayerClearance;
        if (dist <= 0f) return false;

        Vector3 dir = offset / length;
        return Physics.Raycast(pivot + dir * PivotClearance, dir, out hit, dist, obstacleLayers, QueryTriggerInteraction.Ignore);
    }

    private void OnDrawGizmos()
    {
        if (bendPoints.Count == 0) return;

        Gizmos.color = Color.magenta;
        for (int i = 0; i < bendPoints.Count; i++)
        {
            Gizmos.DrawSphere(bendPoints[i], 0.15f);
        }

        Gizmos.color = Color.white;
        Vector3 prev = currentGrapplePoint;
        foreach (Vector3 bend in bendPoints)
        {
            Gizmos.DrawLine(prev, bend);
            prev = bend;
        }
        if (gunTip != null) Gizmos.DrawLine(prev, gunTip.position);
    }

    private void HandleRetraction()
    {
        if (retractAction != null && retractAction.action.IsPressed())
        {
            // Smoothly build up speed towards the max limit
            currentRetractSpeed = Mathf.MoveTowards(currentRetractSpeed, maxRetractSpeed, retractAcceleration * Time.fixedDeltaTime);

            ropeLength -= currentRetractSpeed * Time.fixedDeltaTime;
            ropeLength = Mathf.Max(ropeLength, minRopeLength);
        }
        else
        {
            // Instantly drop the speed to zero when the player lets go
            currentRetractSpeed = 0f;
        }
    }

    private void ApplyRigidGrappleConstraint()
    {
        if (playerRb == null) return;

        Vector3 pivot = GetActivePivot();
        float remainingLength = Mathf.Max(ropeLength - GetBendChainLength(), minRopeLength);

        Vector3 playerPos = playerRb.position;
        float currentDistance = Vector3.Distance(playerPos, pivot);

        bool isTaut = currentDistance >= remainingLength - TautTolerance;

        if (currentDistance > remainingLength)
        {
            Vector3 ropeDir = (playerPos - pivot).normalized;
            playerRb.position = pivot + ropeDir * remainingLength;

            Vector3 velocity = playerRb.linearVelocity;
            float outwardVelocity = Vector3.Dot(velocity, ropeDir);
            if (outwardVelocity > 0f)
            {
                Vector3 tangential = velocity - ropeDir * outwardVelocity;

                if (!wasTaut && tangential.sqrMagnitude > 0.0001f)
                {
                    // Rope just caught the player: redirect part of the lost radial speed into the swing.
                    float tangentialSpeed = tangential.magnitude;
                    float targetSpeed = Mathf.Lerp(tangentialSpeed, velocity.magnitude, momentumConservation);
                    tangential = tangential / tangentialSpeed * targetSpeed;
                }

                playerRb.linearVelocity = tangential;
            }
        }

        wasTaut = isTaut;
    }

    // Total length already "used up" by the fixed anchor-to-bend segments.
    private float GetBendChainLength()
    {
        if (bendPoints.Count == 0) return 0f;

        float length = Vector3.Distance(currentGrapplePoint, bendPoints[0]);
        for (int i = 1; i < bendPoints.Count; i++)
        {
            length += Vector3.Distance(bendPoints[i - 1], bendPoints[i]);
        }
        return length;
    }

    private void DrawRope()
    {
        if (isGrappling)
        {
            // currentHook stays non-null while stuck in the wall, so isGrappling must be checked first.
            lineRenderer.positionCount = bendPoints.Count + 2;
            lineRenderer.SetPosition(0, gunTip.position);
            for (int i = 0; i < bendPoints.Count; i++)
            {
                lineRenderer.SetPosition(i + 1, bendPoints[bendPoints.Count - 1 - i]);
            }
            lineRenderer.SetPosition(bendPoints.Count + 1, currentGrapplePoint);
        }
        else if (currentHook != null)
        {
            lineRenderer.positionCount = 2;
            lineRenderer.SetPosition(0, gunTip.position);
            lineRenderer.SetPosition(1, currentHook.transform.position);
        }
        else
        {
            lineRenderer.positionCount = 0;
        }
    }
}