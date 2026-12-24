using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInput))]
[RequireComponent(typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviour
{
    // ==========================================
    // STYLE & UI EVENTS
    // ==========================================
    public struct TechniqueInfo
    {
        public string name;
        public int stylePoints;
        public Color color;
        public string subText;

        public TechniqueInfo(string name, int points, Color color, string subText = "")
        {
            this.name = name;
            this.stylePoints = points;
            this.color = color;
            this.subText = subText;
        }
    }

    public event Action<TechniqueInfo> OnTechniqueUsed;
    public event Action OnDoubleJumpConsumed;
    public event Action OnDoubleJumpRestored;

    [Header("Input Preferences")]
    [SerializeField] private bool holdToCrouch = false;

    [Header("Movement Settings")]
    [SerializeField] private float maxSpeed = 10f;
    [SerializeField] private float sprintSpeed = 18f;
    [SerializeField] private float crouchSpeed = 5f;
    [SerializeField] private float groundAcceleration = 10.5f;
    [SerializeField] private float airAcceleration = 2f;
    [SerializeField] private float groundFriction = 4.5f;
    [Tooltip("Speed (as 0-1 of max speed; 0 = stopped, 1 = max walk speed or faster) -> friction multiplier.")]
    [SerializeField] private AnimationCurve groundFrictionCurve = new AnimationCurve(
        new Keyframe(0f, 3f), new Keyframe(0.35f, 1.5f), new Keyframe(1f, 1f));
    [SerializeField] private float stopSpeed = 0.5f;

    [Header("Air Strafing")]
    [Tooltip("Maximum extra horizontal speed gained per second by holding forward and strafe while turning in the same direction.")]
    [SerializeField, Min(0f)] private float airStrafeSpeedGain = 3f;
    [Tooltip("Air strafing stops adding speed here, but does not remove momentum from ramps or boosts.")]
    [SerializeField, Min(0f)] private float airStrafeMaxSpeed = 45f;

    [Header("Grapple Physics")]
    [SerializeField] private float swingStrafeForce = 15f;
    [SerializeField] private float maxSwingInputSpeed = 15f;
    private float grappleSwingSpeedModifier = 1f;

    [Header("Suspension (Hover/Stand)")]
    [SerializeField] private float rideHeight = 1.1f;
    [SerializeField] private float groundCheckRadius = 0.4f;
    [SerializeField] private float rideSpringStrength = 150f;
    [SerializeField] private float rideDamping = 25f;
    [SerializeField] private float normalSmoothSpeed = 15f;
    [SerializeField] private float groundSnapExtra = 0.75f;
    [SerializeField] private float maxSuspensionForce = 120f;

    [Header("Mantling")]
    [SerializeField] private bool autoMantle = true;
    [SerializeField] private float mantleReach = 2.5f;
    [SerializeField] private float mantleCheckDist = 0.8f;
    [SerializeField] private float minMantleHeight = 0.5f;
    [SerializeField] private float mantleSpeed = 9f;
    [SerializeField] private float mantleSlideBoost = 4f; 
    [SerializeField] private LayerMask mantleLayer;

    [Header("Superglide")]
    [SerializeField] private float superglideForwardForce = 25f;
    [SerializeField] private float superglideUpForce = 5f;
    [Range(0f, 1f)] [SerializeField] private float superglideWindowStart = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float superglideWindowEnd = 1f;

    [Header("Apex Sliding")]
    [SerializeField] private float slideEntrySpeed = 4f;
    [SerializeField] private float slideSpeedBoost = 4.8f;
    [SerializeField] private float slideGravityBoost = 25f;
    [SerializeField] private float slideUphillSlow = 4f;
    [SerializeField] private float slideMomentumBoost = 0.6f;
    [SerializeField] private float slideMaxSpeed = 45f;
    [Tooltip("Scales downhill acceleration and uphill speed loss together, including gravity. Lower values make ramps change momentum more gradually.")]
    [SerializeField, Range(0f, 1f)] private float slideSlopeResponse = 0.25f;
    [SerializeField] private float slideColliderHeight = 1f;
    [SerializeField] private float normalColliderHeight = 2f;
    [SerializeField] private float crouchColliderHeight = 1f;

    [Header("Slide Friction")]
    [SerializeField] private float minSlideFriction = 0.125f;
    [SerializeField] private float maxSlideFriction = 7.2f;
    [SerializeField] private float slideBrakingThreshold = 10f;
    [SerializeField] private float frictionCurve = 2.5f;

    [Header("Slide Steering")]
    [SerializeField] private float slideControlDuration = 1.0f;
    [SerializeField] private float slideControlForce = 50f;
    [SerializeField] private float slideControlDecay = 2f;

    [Header("Slide Jump Bonus")]
    [SerializeField] private float bonusWindowStart = 0f;
    [SerializeField] private float bonusWindowEnd = 0.65f;
    [SerializeField] private float bonusJumpForwardForce = 15f;
    [SerializeField] private float bonusJumpUpForce = 5f;
    [SerializeField] private float boostVerticalDampening = 0.3f;

    [Header("Apex Wall Jump")]
    [SerializeField] private float wallDetectionRadius = 1.5f;
    [SerializeField] private float wallJumpOutForce = 10f;
    [SerializeField] private float wallJumpUpForce = 12f;
    [Range(0f, 1f)] [SerializeField] private float wallJumpLookInfluence = 0.65f;
    [SerializeField] private LayerMask wallLayer;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 12f;
    [SerializeField] private bool autoBunnyHop = false;
    [SerializeField] private float jumpCooldownDuration = 0.2f;

    [Header("Double Jump")]
    [SerializeField] private float doubleJumpForce = 10f;
    [SerializeField] private float doubleJumpCooldownDuration = 1.5f;

    [Header("Environment")]
    [SerializeField] private float predictionTime = 0.05f;
    [SerializeField] private float wallRepulsionForce = 10f;
    [SerializeField] private float predictionRadius = 0.25f;
    [SerializeField] private LayerMask groundLayer;
    [Range(0f, 90f)] [SerializeField] private float slopeLimitDegrees = 45f;
    [Range(0f, 90f)] [SerializeField] private float slideSlopeLimitDegrees = 80f;
    [SerializeField] private float gravityScale = 3f;

    [Header("Camera")]
    [Tooltip("Play the waking eyes and camera rise sequence when entering a level.")]
    [SerializeField] private bool playWakeUp = true;
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private float crouchCameraHeight = 0.5f;
    [SerializeField] private float cameraHeightSmoothSpeed = 10f;
    private float standingCameraHeight;
    [SerializeField] private float mouseSensitivity = 0.05f;
    [SerializeField] private bool invertY = false;
    [SerializeField] private float minPitch = -89f;
    [SerializeField] private float maxPitch = 89f;

    [Header("Speed FOV")]
    [SerializeField] private float sprintFovIncrease = 8f;
    [SerializeField] private float extraFovIncrease = 8f;
    [SerializeField] private float fovMaxSpeed = 35f;
    [SerializeField] private float fovSmoothSpeed = 8f;

    // References
    private Rigidbody rb;
    private PlayerInput playerInput;
    private CapsuleCollider col;
    private InputAction sprintAction;
    private InputAction crouchAction;

    // Inputs
    private Vector2 moveInput;
    private Vector2 lookInput;
    
    // UI Public Accessors
    public bool IsMantling => isMantling;
    public bool CanSuperglide => canSuperglide;
    public bool IsSliding => isSliding || canSuperglide || jumpBoostCharged;
    public float CurrentSlideTimer => (canSuperglide || jumpBoostCharged) ? (bonusWindowStart + 0.01f) : slideTimer;
    public Vector2 SlideJumpWindow => new Vector2(bonusWindowStart, bonusWindowEnd);

    // ==========================================
    // UI ACCESSORS & COMPATIBILITY
    // ==========================================

    // Aliases
    public float SlideTimer => slideTimer;

    // States
    private bool isSprinting;
    private bool wantsToCrouch;
    private bool isGrounded;
    private bool isSliding;
    private bool isCrouching;
    private bool isNearWall;
    private bool isMantling;
    private bool canSuperglide;
    private bool jumpBoostCharged = false;
    private bool isGrappling;
    private bool canDoubleJump = true;
    private bool prevCanDoubleJump = true;

    // Constraint Data
    private Vector3 currentGrapplePoint;

    // Timing & Helpers
    private float slideTimer = 0f;
    private Vector3 wallNormal;
    private Collider closestWall;
    private Vector3 groundNormal = Vector3.up;
    private Vector3 smoothedNormal = Vector3.up;
    private RaycastHit groundHit;
    private bool jumpKeyHeld;
    private bool jumpQueued;
    private bool jumpPressedInAir;
    private float jumpCooldownTimer = 0f;
    private float doubleJumpCooldownTimer = 0f;
    private float yaw, pitch;
    private float previousPhysicsYaw;
    private float airYawDelta;
    private Camera playerCamera;
    private float baseFov;
    private float airTime = 0f;

    // UI Public Accessors
    public float CurrentSpeed => rb != null ? rb.linearVelocity.magnitude : 0f;
    public bool IsGrounded => isGrounded;
    public bool IsNearWall => isNearWall;

    public bool IsGrappling => isGrappling;
    public bool IsSprinting => isSprinting;
    public bool IsCrouching => isCrouching;
    public bool IsBoostCharged => jumpBoostCharged;
    public bool CanDoubleJump => canDoubleJump && doubleJumpCooldownTimer <= 0f;
    public float DoubleJumpCooldownNormalized => Mathf.Clamp01(doubleJumpCooldownTimer / Mathf.Max(0.01f, doubleJumpCooldownDuration));

    public string CurrentStanceName
    {
        get
        {
            if (isMantling) return "MANTLING";
            if (isGrappling) return "GRAPPLING";
            if (isNearWall) return "WALL CONTACT";
            if (isSliding) return "SLIDING";
            if (!isGrounded) return "AIRBORNE";
            if (isCrouching) return "CROUCHING";
            if (isSprinting) return "SPRINTING";
            return "STAND";
        }
    }

    public void RegisterTechnique(string techName, int points, Color color, string subText = "")
    {
        OnTechniqueUsed?.Invoke(new TechniqueInfo(techName, points, color, subText));
    }

    private void SetDoubleJumpAvailable(bool available)
    {
        if (canDoubleJump != available)
        {
            canDoubleJump = available;
            if (canDoubleJump)
            {
                OnDoubleJumpRestored?.Invoke();
            }
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerInput = GetComponent<PlayerInput>();
        GameSettings.LoadBindings(playerInput.actions);
        GameSettings.Changed += ApplySettings;
        GameSettings.BindingsChanged += ApplyBindings;
        GameSettings.Apply();
        col = GetComponent<CapsuleCollider>();

        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.useGravity = false;

        playerInput.actions["Jump"].performed += OnJump;
        playerInput.actions["Jump"].canceled += OnJumpCanceled;
        sprintAction = playerInput.actions.FindAction("Sprint");
        crouchAction = playerInput.actions.FindAction("Crouch");

        if (cameraPivot == null)
        {
            var cam = GetComponentInChildren<Camera>(true);
            if (cam != null) cameraPivot = cam.transform;
        }

        yaw = transform.eulerAngles.y;
        previousPhysicsYaw = yaw;
        if (cameraPivot != null)
        {
            playerCamera = cameraPivot.GetComponent<Camera>();
            if (playerCamera == null) playerCamera = cameraPivot.GetComponentInChildren<Camera>();
            if (playerCamera != null) baseFov = playerCamera.fieldOfView;
            standingCameraHeight = cameraPivot.localPosition.y;
            float x = cameraPivot.localEulerAngles.x;
            pitch = (x > 180f) ? x - 360f : x;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        ApplySettings();
        if (playWakeUp && Application.isPlaying && playerCamera != null && GetComponent<PlayerWakeUp>() == null)
            gameObject.AddComponent<PlayerWakeUp>();
    }

    private void OnDestroy()
    {
        GameSettings.Changed -= ApplySettings;
        GameSettings.BindingsChanged -= ApplyBindings;
        if (playerInput != null)
        {
            playerInput.actions["Jump"].performed -= OnJump;
            playerInput.actions["Jump"].canceled -= OnJumpCanceled;
        }
    }

    public void SetHoldToCrouch(bool isHold)
    {
        GameSettings.SetBool("HoldToCrouch", isHold);
        wantsToCrouch = false;
    }

    private void ApplySettings()
    {
        if (holdToCrouch != GameSettings.HoldToCrouch) wantsToCrouch = false;
        holdToCrouch = GameSettings.HoldToCrouch;
        mouseSensitivity = GameSettings.Sensitivity;
        invertY = GameSettings.InvertY;
        baseFov = GameSettings.FieldOfView;
        if (playerCamera != null) playerCamera.fieldOfView = baseFov;
    }

    private void ApplyBindings()
    {
        if (playerInput != null) GameSettings.LoadBindings(playerInput.actions);
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        moveInput = playerInput.actions["Move"].ReadValue<Vector2>();
        lookInput = playerInput.actions["Look"].ReadValue<Vector2>();

        if (isSliding) slideTimer += Time.deltaTime;
        else slideTimer = 0f;

        if (!isGrounded) airTime += Time.deltaTime;
        else airTime = 0f;

        if (!isGrounded && !isMantling && !isGrappling && moveInput.y > 0.1f) TryDetectMantle();

        if (crouchAction != null)
        {
            if (holdToCrouch)
            {
                wantsToCrouch = crouchAction.IsPressed();
            }
            else
            {
                if (crouchAction.WasPressedThisFrame()) wantsToCrouch = !wantsToCrouch;
            }
        }

        bool sprintInputDetected = sprintAction != null && (sprintAction.WasPressedThisFrame() || sprintAction.IsPressed());
        bool isMoving = moveInput.magnitude > 0.1f;

        if (sprintInputDetected && isMoving)
        {
            isSprinting = true;
            if (wantsToCrouch && !holdToCrouch) 
            {
                wantsToCrouch = false;
                StopSlide();
                StopCrouch();
            }
        }

        if (!isMoving) isSprinting = false;

        if (autoBunnyHop && jumpKeyHeld && !jumpBoostCharged && !jumpPressedInAir && isGrounded)
        {
            jumpQueued = true;
        }

        HandleLook();
        UpdateSprintFov();

        if (!isMantling) ManageStanceState();
    }

    private void UpdateSprintFov()
    {
        if (playerCamera == null) return;
        float speed = rb.linearVelocity.magnitude;
        float walkToSprint = Mathf.InverseLerp(maxSpeed, sprintSpeed, speed);
        float beyondSprint = Mathf.InverseLerp(sprintSpeed, Mathf.Max(fovMaxSpeed, sprintSpeed + 0.01f), speed);
        float target = baseFov + walkToSprint * sprintFovIncrease + beyondSprint * extraFovIncrease;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, target, 1f - Mathf.Exp(-fovSmoothSpeed * Time.deltaTime));
    }

    private void FixedUpdate()
    {
        airYawDelta = Mathf.DeltaAngle(previousPhysicsYaw, transform.eulerAngles.y);
        previousPhysicsYaw = transform.eulerAngles.y;
        if (isMantling) return;

        PreventHighSpeedTunneling();

        if (jumpCooldownTimer > 0f) jumpCooldownTimer -= Time.fixedDeltaTime;
        if (doubleJumpCooldownTimer > 0f) doubleJumpCooldownTimer -= Time.fixedDeltaTime;
        
        bool isJumping = jumpCooldownTimer > 0f;

        if (isJumping || isGrappling)
        {
            isGrounded = false;
            groundHit = new RaycastHit();
            groundNormal = Vector3.up;
            smoothedNormal = Vector3.up;
        }
        else
        {
            bool wasGrounded = isGrounded;
            Vector3 previousNormal = groundNormal;
            ApplySuspensionPhysics();

            if (isGrounded)
            {
                SetDoubleJumpAvailable(true); // Refreshes double jump on ground touch
                // Follow connected ground without repeatedly losing speed to normal changes.
                rb.linearVelocity = wasGrounded
                    ? Quaternion.FromToRotation(previousNormal, groundNormal)
                        * Vector3.ProjectOnPlane(rb.linearVelocity, previousNormal)
                    : Vector3.ProjectOnPlane(rb.linearVelocity, groundNormal);
            }
        }

        rb.useGravity = false;

        if (isJumping || isGrappling)
        {
            rb.AddForce(Physics.gravity * gravityScale, ForceMode.Acceleration);
        }
        else if (isGrounded)
        {
            rb.AddForce(-groundNormal * 5f, ForceMode.Acceleration);
        }
        else if (groundHit.collider != null)
        {
            Vector3 gravity = Physics.gravity * gravityScale + Vector3.down * 8f;
            Vector3 tangentGravity = Vector3.ProjectOnPlane(gravity, groundNormal);
            rb.AddForce(gravity - tangentGravity + tangentGravity * slideSlopeResponse, ForceMode.Acceleration);
        }
        else
        {
            rb.AddForce(Physics.gravity * gravityScale, ForceMode.Acceleration);
        }

        if (!isGrounded && !isGrappling)
        {
            DetectWalls();
            if (isNearWall) HandleWallSlidePhysics();
        }
        else
        {
            isNearWall = false;
        }

        if (isGrounded)
        {
            if (isSliding) HandleSlidingMovement();
            else if (isCrouching) { ApplyFriction(GetCurvedGroundFriction()); HandleCrouchWalking(); }
            else { ApplyFriction(GetCurvedGroundFriction()); HandleStandardMovement(); }

            if (jumpQueued) PerformJump(false);
        }
        else if (isGrappling)
        {
            Vector3 wishDir = (transform.forward * moveInput.y + transform.right * moveInput.x).normalized;
            wishDir = ApplyGrappleInputConstraint(wishDir);

            float currentSpeedInWishDir = Vector3.Dot(rb.linearVelocity, wishDir);
            float modifiedMaxSwingInputSpeed = maxSwingInputSpeed * grappleSwingSpeedModifier;
            if (modifiedMaxSwingInputSpeed > 0f && currentSpeedInWishDir < modifiedMaxSwingInputSpeed)
            {
                float multiplier = (modifiedMaxSwingInputSpeed - Mathf.Max(0, currentSpeedInWishDir)) / modifiedMaxSwingInputSpeed;
                rb.AddForce(wishDir * (swingStrafeForce * grappleSwingSpeedModifier * multiplier), ForceMode.Acceleration);
            }
        }
        else if (groundHit.collider != null)
        {
            HandleSlidingMovement();
        }
        else
        {
            HandleAirMovement();
        }
    }

    public void UpdateGrappleConstraint(Vector3 point)
    {
        currentGrapplePoint = point;
    }

    public void SetGrappleState(bool grappling)
    {
        if (grappling && !isGrappling)
        {
            RegisterTechnique("GRAPPLE SLINGSHOT", 120, new Color(0.2f, 0.9f, 1f), "MOMENTUM TETHER");
        }
        isGrappling = grappling;
        if (grappling) 
        {
            jumpBoostCharged = false;
            SetDoubleJumpAvailable(true); // Refreshes double jump
        }
    }

    public void SetGrappleSwingSpeedModifier(float modifier)
    {
        grappleSwingSpeedModifier = Mathf.Max(0f, modifier);
    }

    private Vector3 ApplyGrappleInputConstraint(Vector3 inputDir)
    {
        if (!isGrappling) return inputDir;

        Vector3 toHook = currentGrapplePoint - transform.position;
        float dot = Vector3.Dot(inputDir, toHook.normalized);

        if (dot < 0)
        {
            inputDir = Vector3.ProjectOnPlane(inputDir, toHook.normalized);
        }
        return inputDir;
    }

    private void HandleStandardMovement()
    {
        Vector3 wishDir = (transform.forward * moveInput.y + transform.right * moveInput.x).normalized;
        wishDir = Vector3.ProjectOnPlane(wishDir, groundNormal).normalized;
        wishDir = ApplyGrappleInputConstraint(wishDir);

        float speed = isSprinting ? sprintSpeed : maxSpeed;
        Accelerate(wishDir, speed, groundAcceleration);
    }

    private void HandleCrouchWalking()
    {
        Vector3 wishDir = (transform.forward * moveInput.y + transform.right * moveInput.x).normalized;
        wishDir = Vector3.ProjectOnPlane(wishDir, groundNormal).normalized;
        wishDir = ApplyGrappleInputConstraint(wishDir);

        Accelerate(wishDir, crouchSpeed, groundAcceleration);
    }

    private void Accelerate(Vector3 wishDir, float wishSpeed, float accel)
    {
        float currentSpeed = Vector3.Dot(rb.linearVelocity, wishDir);
        float addSpeed = wishSpeed - currentSpeed;
        if (addSpeed <= 0) return;
        float accelSpeed = accel * Time.fixedDeltaTime * wishSpeed;
        if (accelSpeed > addSpeed) accelSpeed = addSpeed;
        rb.AddForce(wishDir * accelSpeed, ForceMode.VelocityChange);
    }

    private float GetCurvedGroundFriction()
    {
        Vector3 vel = Vector3.ProjectOnPlane(rb.linearVelocity, groundNormal);
        float t = Mathf.Clamp01(vel.magnitude / Mathf.Max(0.01f, maxSpeed));
        return groundFriction * groundFrictionCurve.Evaluate(t);
    }

    private void ApplyFriction(float frictionValue)
    {
        Vector3 normal = isGrounded || groundHit.collider != null ? groundNormal : Vector3.up;
        Vector3 vec = Vector3.ProjectOnPlane(rb.linearVelocity, normal);
        float speed = vec.magnitude;
        float drop = 0f;
        if (speed > 0.01f)
        {
            float control = (speed < stopSpeed) ? stopSpeed : speed;
            drop += control * frictionValue * Time.fixedDeltaTime;
        }
        float newSpeed = speed - drop;
        if (newSpeed < 0f) newSpeed = 0f;
        if (speed > 0f) newSpeed /= speed;
        rb.linearVelocity += vec * (newSpeed - 1f);
    }

    private void HandleAirMovement()
    {
        Vector3 wishDir = (transform.forward * moveInput.y + transform.right * moveInput.x).normalized;
        wishDir = ApplyGrappleInputConstraint(wishDir);
        Accelerate(wishDir, maxSpeed, airAcceleration);

        if (moveInput.y <= 0.1f || Mathf.Abs(moveInput.x) <= 0.1f
            || moveInput.x * airYawDelta <= 0f)
            return;

        Vector3 horizontalVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up);
        float speed = horizontalVelocity.magnitude;
        float speedInWishDir = Vector3.Dot(horizontalVelocity, wishDir);
        if (speed <= 0.1f || speed >= airStrafeMaxSpeed
            || Vector3.Dot(horizontalVelocity, transform.forward) <= 0f)
            return;

        // Source-style acceleration is limited along the input direction, not by total speed.
        float accelerationStep = Mathf.Min(airAcceleration * maxSpeed * Time.fixedDeltaTime,
            Mathf.Max(0f, speed - speedInWishDir));
        float turnFactor = Mathf.Clamp01(Mathf.Abs(airYawDelta) / (90f * Time.fixedDeltaTime));
        float speedLimit = Mathf.Min(airStrafeMaxSpeed,
            speed + airStrafeSpeedGain * turnFactor * Mathf.Abs(moveInput.x) * Time.fixedDeltaTime);
        Vector3 nextVelocity = Vector3.ClampMagnitude(horizontalVelocity + wishDir * accelerationStep, speedLimit);
        rb.linearVelocity += nextVelocity - horizontalVelocity;
    }

    private void HandleLook()
    {
        if (cameraPivot == null) return;
        float invert = invertY ? -1f : 1f;
        yaw += lookInput.x * mouseSensitivity;
        pitch += (-lookInput.y * invert) * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        float targetCamY = (isCrouching || isSliding) ? crouchCameraHeight : standingCameraHeight;
        Vector3 camPos = cameraPivot.localPosition;
        camPos.y = Mathf.Lerp(camPos.y, targetCamY, 1f - Mathf.Exp(-cameraHeightSmoothSpeed * Time.deltaTime));
        cameraPivot.localPosition = camPos;
    }

    private void PreventHighSpeedTunneling()
    {
        float speed = rb.linearVelocity.magnitude;
        if (speed < 5f) return;
        float currentLimit = isSliding ? Mathf.Max(slopeLimitDegrees, slideSlopeLimitDegrees) : slopeLimitDegrees;
        if (Physics.SphereCast(col.bounds.center, predictionRadius, rb.linearVelocity.normalized, out RaycastHit hit, speed * predictionTime, groundLayer))
        {
            if (Vector3.Angle(hit.normal, Vector3.up) > currentLimit && Vector3.Dot(rb.linearVelocity, hit.normal) < 0)
            {
                rb.linearVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, hit.normal);
            }
        }
    }

    private void ManageStanceState()
    {
        float targetHeight = isSliding ? slideColliderHeight : (isCrouching ? crouchColliderHeight : normalColliderHeight);
        if (Mathf.Abs(col.height - targetHeight) > 0.01f)
        {
            col.height = Mathf.Lerp(col.height, targetHeight, Time.deltaTime * 10f);
        }

        if (wantsToCrouch)
        {
            if (!isSliding && !isCrouching)
            {
                bool slopeDown = IsMovingDownhill();
                bool facingDown = IsFacingDownhill();
                float speed = rb.linearVelocity.magnitude;

                if (isSprinting || speed > slideEntrySpeed || (isGrounded && (slopeDown || facingDown))) StartSlide();
                else StartCrouch();
            }

            if (isSliding && rb.linearVelocity.magnitude < 2.0f && !IsOnSignificantSlope())
            {
                StopSlide();
                StartCrouch();
            }
        }
        else
        {
            StopSlide();
            StopCrouch();
        }
    }

    private bool IsMovingDownhill()
    {
        Vector3 slopeDir = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
        float velDotSlope = Vector3.Dot(rb.linearVelocity.normalized, slopeDir);
        float slopeAngle = Vector3.Angle(groundNormal, Vector3.up);
        return (slopeAngle > 5f && velDotSlope > 0.1f);
    }

    private bool IsFacingDownhill()
    {
        if (!IsOnSignificantSlope()) return false;
        Vector3 slopeDir = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
        return Vector3.Dot(transform.forward, slopeDir) > 0.5f;
    }

    private bool IsOnSignificantSlope()
    {
        float slopeAngle = Vector3.Angle(groundNormal, Vector3.up);
        return slopeAngle > 5f;
    }

    private void StartSlide()
    {
        isSliding = true;
        isCrouching = false;
        isSprinting = false;
        slideTimer = 0f;

        if (IsMovingDownhill())
        {
            RegisterTechnique("DOWNHILL ACCEL", 120, new Color(1f, 0.5f, 0f), "GRAVITY ASSIST");
        }
        else
        {
            RegisterTechnique("POWER SLIDE", 50, new Color(0.3f, 1f, 0.6f), "FRICTION CANCEL");
        }

        if (isGrounded && rb.linearVelocity.magnitude > 0.5f)
        {
            rb.AddForce(transform.forward * slideSpeedBoost, ForceMode.VelocityChange);
        }
    }

    private void StopSlide() { isSliding = false; }
    private void StartCrouch() { isCrouching = true; isSliding = false; }
    private void StopCrouch() { isCrouching = false; }

    private void HandleSlidingMovement()
    {
        float speed = rb.linearVelocity.magnitude;
        Vector3 slopeDir = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
        float slopeAngle = Vector3.Angle(groundNormal, Vector3.up);
        bool isOnSlope = slopeAngle > 5f;

        float currentFriction = minSlideFriction;
        if (isOnSlope) currentFriction = minSlideFriction;
        else if (speed < slideBrakingThreshold)
        {
            float speedRatio = Mathf.Clamp01(speed / slideBrakingThreshold);
            float slowFactor = 1f - speedRatio;
            float curve = Mathf.Pow(slowFactor, frictionCurve);
            currentFriction = Mathf.Lerp(minSlideFriction, maxSlideFriction, curve);
        }

        ApplyFriction(currentFriction);

        if (isOnSlope)
        {
            Vector3 vel = rb.linearVelocity;
            speed = vel.magnitude;
            Vector3 slopeAcceleration = slopeDir * slideGravityBoost;
            if (isGrounded)
                slopeAcceleration += Vector3.ProjectOnPlane(Physics.gravity * gravityScale, groundNormal);
            if (speed > 0.1f && speed < slideMaxSpeed && Vector3.Dot(vel / speed, slopeDir) > 0.1f)
            {
                float steepness01 = Mathf.Clamp01(Mathf.Sin(slopeAngle * Mathf.Deg2Rad));
                slopeAcceleration += (vel / speed) * speed * slideMomentumBoost * steepness01;
            }

            if (Vector3.Dot(vel.normalized, slopeDir) < 0)
            {
                float steepness = Mathf.Sin(slopeAngle * Mathf.Deg2Rad);
                slopeAcceleration += slopeDir * steepness * slideUphillSlow;
            }

            Vector3 nextVelocity = vel + slopeAcceleration * slideSlopeResponse * Time.fixedDeltaTime;
            // Limit slope-generated speed without clipping momentum earned from other techniques.
            rb.linearVelocity = Vector3.ClampMagnitude(nextVelocity, Mathf.Max(slideMaxSpeed, speed));
        }

        speed = rb.linearVelocity.magnitude;
        if (slideTimer < slideControlDuration)
        {
            float t = slideTimer / slideControlDuration;
            float controlFactor = Mathf.Pow(1f - t, slideControlDecay) * 0.7f;
            Vector3 inputDir = (transform.forward * moveInput.y + transform.right * moveInput.x).normalized;
            inputDir = Vector3.ProjectOnPlane(inputDir, groundNormal).normalized;

            if (inputDir.magnitude > 0.1f && speed > 0.1f)
            {
                float turnRate = slideControlForce * controlFactor * Time.fixedDeltaTime;
                Vector3 currentVel = rb.linearVelocity;
                Vector3 newVel = Vector3.RotateTowards(currentVel, inputDir * speed, turnRate, 0f);
                rb.linearVelocity = newVel;
            }
        }
    }

    private void TryDetectMantle()
    {
        Vector3 headPos = transform.position + Vector3.up * (col.height * 0.8f);
        Vector3 centerPos = transform.position + Vector3.up * (col.height * 0.5f);
        if (CheckMantleRay(headPos) || CheckMantleRay(centerPos)) return;
    }

    private bool CheckMantleRay(Vector3 origin)
    {
        if (Physics.Raycast(origin, transform.forward, out RaycastHit wallHit, mantleCheckDist, mantleLayer))
        {
            Vector3 topRayOrigin = wallHit.point + (Vector3.up * mantleReach) + (transform.forward * 0.2f);
            if (Physics.Raycast(topRayOrigin, Vector3.down, out RaycastHit topHit, mantleReach + 1f, mantleLayer))
            {
                if (Vector3.Angle(topHit.normal, Vector3.up) < slopeLimitDegrees)
                {
                    if ((topHit.point.y - transform.position.y) > minMantleHeight)
                    {
                        Vector3 targetPos = topHit.point + (Vector3.up * (col.height * 0.5f + 0.1f));
                        if (!Physics.CheckCapsule(targetPos + Vector3.up * 0.5f, targetPos - Vector3.up * 0.5f, col.radius * 0.9f, mantleLayer))
                        {
                            StartCoroutine(MantleRoutine(targetPos));
                            return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    private IEnumerator MantleRoutine(Vector3 targetPos)
    {
        isMantling = true;
        canSuperglide = false;
        rb.isKinematic = true;
        rb.linearVelocity = Vector3.zero;

        RegisterTechnique("MANTLE", 60, new Color(0.4f, 0.8f, 1f), "LEDGE CLIMB");

        Vector3 startPos = transform.position;
        Vector3 ledgeY = new Vector3(transform.position.x, targetPos.y, transform.position.z);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * mantleSpeed;
            transform.position = Vector3.Lerp(startPos, ledgeY, t);
            yield return null;
        }

        t = 0f;
        Vector3 forwardStart = transform.position;
        bool superglideTriggered = false;

        while (t < 1f)
        {
            t += Time.deltaTime * mantleSpeed;
            transform.position = Vector3.Lerp(forwardStart, targetPos, t);
            bool inSuperglideWindow = t > superglideWindowStart && t <= superglideWindowEnd;
            canSuperglide = inSuperglideWindow;
            if (inSuperglideWindow && playerInput.actions["Jump"].WasPressedThisFrame()) superglideTriggered = true;
            yield return null;
        }

        rb.isKinematic = false;
        isMantling = false;
        canSuperglide = false;
        SetDoubleJumpAvailable(true); // Refreshes double jump after mantle

        if (superglideTriggered)
        {
            transform.position = targetPos + (Vector3.up * 0.1f);
            jumpCooldownTimer = jumpCooldownDuration;
            isGrounded = false;
            rb.linearVelocity = Vector3.zero;
            rb.AddForce(transform.forward * superglideForwardForce, ForceMode.VelocityChange);
            rb.AddForce(Vector3.up * superglideUpForce, ForceMode.Impulse);
            
            RegisterTechnique("SUPERGLIDE", 500, new Color(1f, 0.2f, 0.4f), "FRAME PERFECT");
        }
        else if (wantsToCrouch) 
        {
            transform.position = targetPos;
            rb.linearVelocity = transform.forward * 2f; 
            isGrounded = true; 
            StartSlide(); 
            rb.AddForce(transform.forward * mantleSlideBoost, ForceMode.VelocityChange);
            
            RegisterTechnique("MANTLE SLIDE", 180, new Color(0.2f, 1f, 0.8f), "KINETIC BOOST");
        }
        else
        {
            transform.position = targetPos;
            rb.linearVelocity = Vector3.zero;
        }
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (Time.timeScale == 0f) return;
        if (!isActiveAndEnabled) return;
        if (context.performed)
        {
            if (isMantling) return;
            jumpKeyHeld = true;

            if (!isGrounded && !isNearWall)
            {
                jumpPressedInAir = true;
            }

            bool insideWindow = (slideTimer >= bonusWindowStart && slideTimer <= bonusWindowEnd);
            bool canDoDoubleJump = canDoubleJump && doubleJumpCooldownTimer <= 0f && !isGrappling;

            if (isSliding && insideWindow && (isGrounded || (!isGrounded && !isNearWall && canDoDoubleJump)))
            {
                jumpBoostCharged = true;
                RegisterTechnique(isGrounded ? "BOOST PRIMED" : "AERIAL BOOST PRIMED", 40, Color.yellow, "HOLD RELEASE");
            }
            else
            {
                if (!isGrounded && isNearWall) 
                {
                    PerformWallJump();
                }
                else if (isGrounded) 
                {
                    jumpQueued = true;
                }
                else if (!isGrounded && !isNearWall && canDoDoubleJump)
                {
                    PerformDoubleJump(false); 
                }
            }
        }
    }

    public void OnJumpCanceled(InputAction.CallbackContext context)
    {
        if (Time.timeScale == 0f)
        {
            jumpKeyHeld = jumpQueued = jumpPressedInAir = false;
            return;
        }
        if (!isActiveAndEnabled) return;
        jumpKeyHeld = false;
        jumpQueued = false;
        jumpPressedInAir = false;
        
        if (jumpBoostCharged) 
        {
            if (isGrounded) 
            {
                PerformJump(true);
            }
            else if (canDoubleJump && doubleJumpCooldownTimer <= 0f && !isGrappling)
            {
                PerformDoubleJump(true);
            }
            
            jumpBoostCharged = false;
        }
    }

    private void PerformJump(bool applyBoost)
    {
        if (applyBoost)
        {
            float currentSpeed = rb.linearVelocity.magnitude;
            Vector3 lookDir = cameraPivot.forward;
            Vector3 transferredVelocity = lookDir * currentSpeed;

            if (transferredVelocity.y > 0)
            {
                transferredVelocity.y *= boostVerticalDampening;
            }

            rb.linearVelocity = transferredVelocity;
            rb.AddForce(lookDir * bonusJumpForwardForce, ForceMode.VelocityChange);
            rb.AddForce(Vector3.up * bonusJumpUpForce, ForceMode.Impulse);

            RegisterTechnique("BOOST JUMP", 250, new Color(0.2f, 1f, 0.2f), "MOMENTUM TRANSFER");
        }
        else
        {
            Vector3 velocity = rb.linearVelocity;
            velocity.y = 0f;
            rb.linearVelocity = velocity;

            if (airTime < 0.1f && rb.linearVelocity.magnitude > sprintSpeed * 0.8f)
            {
                RegisterTechnique("BUNNY HOP", 100, new Color(0.8f, 0.5f, 1f), "SPEED CONSERVED");
            }
            else
            {
                RegisterTechnique("JUMP", 20, Color.white);
            }
        }

        rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);

        wantsToCrouch = false;
        jumpCooldownTimer = jumpCooldownDuration;
        isGrounded = false;
        jumpQueued = false;
        isSliding = false;
        isCrouching = false;
        slideTimer = 0f;
        jumpBoostCharged = false;
    }

    private void PerformDoubleJump(bool applyBoost = false)
    {
        if (applyBoost)
        {
            float currentSpeed = rb.linearVelocity.magnitude;
            Vector3 lookDir = cameraPivot.forward;
            Vector3 transferredVelocity = lookDir * currentSpeed;

            if (transferredVelocity.y > 0)
            {
                transferredVelocity.y *= boostVerticalDampening;
            }

            rb.linearVelocity = transferredVelocity;
            rb.AddForce(lookDir * bonusJumpForwardForce, ForceMode.VelocityChange);
            rb.AddForce(Vector3.up * bonusJumpUpForce, ForceMode.Impulse);

            RegisterTechnique("AERIAL BOOST JUMP", 300, new Color(0.2f, 1f, 0.4f), "AIR MOMENTUM TRANSFER");
        }
        else
        {
            Vector3 velocity = rb.linearVelocity;
            velocity.y = 0f;
            rb.linearVelocity = velocity;

            RegisterTechnique("DOUBLE JUMP", 150, new Color(1f, 0.4f, 1f), "AERIAL RELAUNCH");
        }

        rb.AddForce(Vector3.up * doubleJumpForce, ForceMode.Impulse);

        SetDoubleJumpAvailable(false);
        OnDoubleJumpConsumed?.Invoke();
        doubleJumpCooldownTimer = doubleJumpCooldownDuration;
        jumpCooldownTimer = jumpCooldownDuration;

        wantsToCrouch = false;
        jumpQueued = false;
        isSliding = false;
        isCrouching = false;
        slideTimer = 0f;
        jumpBoostCharged = false;
    }

    private void ApplySuspensionPhysics()
    {
        Vector3 origin = col.bounds.center;
        float snapExtra = isGrounded ? groundSnapExtra : 0f;
        float maxDist = (col.height / 2f) + rideHeight - groundCheckRadius + 0.5f + snapExtra;
        if (Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out groundHit, maxDist, groundLayer))
        {
            groundNormal = groundHit.normal;
            smoothedNormal = Vector3.Slerp(smoothedNormal, groundNormal, Time.fixedDeltaTime * normalSmoothSpeed);
            float currentDist = groundHit.distance + groundCheckRadius - (col.height / 2f);
            float targetDist = rideHeight;
            float offset = targetDist - currentDist;
            rb.AddForce(CalculateSuspensionAcceleration(offset), ForceMode.Acceleration);
            float slopeAngle = Vector3.Angle(groundNormal, Vector3.up);
            isGrounded = (slopeAngle <= (isSliding ? Mathf.Max(slopeLimitDegrees, slideSlopeLimitDegrees) : slopeLimitDegrees));
        }
        else
        {
            isGrounded = false;
            groundNormal = Vector3.up;
        }
    }

    private Vector3 CalculateSuspensionAcceleration(float heightOffset)
    {
        // Vertical support becomes uphill acceleration when projected onto a ramp.
        float offsetAlongNormal = heightOffset * groundNormal.y;
        float normalSpeed = Vector3.Dot(rb.linearVelocity, groundNormal);
        float force = offsetAlongNormal * rideSpringStrength - normalSpeed * rideDamping;
        return groundNormal * Mathf.Clamp(force, -maxSuspensionForce, maxSuspensionForce);
    }

    private static bool SupportsClosestPoint(Collider c)
    {
        if (c is BoxCollider || c is SphereCollider || c is CapsuleCollider) return true;
        return c is MeshCollider mc && mc.convex;
    }

    private void DetectWalls()
    {
        isNearWall = false;
        closestWall = null;
        wallNormal = Vector3.zero;
        Collider[] hits = Physics.OverlapSphere(transform.position, wallDetectionRadius, wallLayer);
        if (hits.Length > 0)
        {
            float closestDist = float.MaxValue;
            Vector3 myPos = transform.position;
            foreach (var hitCol in hits)
            {
                // ClosestPoint only supports Box/Sphere/Capsule/convex Mesh colliders (not terrain or concave meshes)
                if (!SupportsClosestPoint(hitCol)) continue;
                Vector3 closestPoint = hitCol.ClosestPoint(myPos);
                float dist = Vector3.Distance(myPos, closestPoint);
                if (dist < closestDist)
                {
                    Vector3 dirToPlayer = (myPos - closestPoint).normalized;
                    if (Mathf.Abs(dirToPlayer.y) < 0.2f)
                    {
                        closestDist = dist;
                        closestWall = hitCol;
                        wallNormal = dirToPlayer;
                        isNearWall = true;
                    }
                }
            }
        }
    }

    private void HandleWallSlidePhysics()
    {
        float velIntoWall = Vector3.Dot(rb.linearVelocity, -wallNormal);
        if (velIntoWall > 0) rb.linearVelocity = Vector3.ProjectOnPlane(rb.linearVelocity, wallNormal);
    }

    private void PerformWallJump()
    {
        float currentSpeed = rb.linearVelocity.magnitude;
        Vector3 lookDir = cameraPivot.forward;

        // If the player is looking into the wall, flatten their look direction against it
        // so they don't transfer momentum directly into the obstacle.
        if (Vector3.Dot(lookDir, wallNormal) < 0)
        {
            lookDir = Vector3.ProjectOnPlane(lookDir, wallNormal).normalized;
            
            // If they were looking exactly dead-center into the wall, default to straight out
            if (lookDir == Vector3.zero) lookDir = wallNormal;
        }

        // Blend between purely outward (wallNormal) and the player's look direction
        Vector3 momentumDir = Vector3.Lerp(wallNormal, lookDir, wallJumpLookInfluence).normalized;
        Vector3 transferredVelocity = momentumDir * currentSpeed;

        if (transferredVelocity.y > 0)
        {
            transferredVelocity.y *= boostVerticalDampening;
        }

        rb.linearVelocity = transferredVelocity;

        // Apply baseline jump forces (guarantees player is always safely pushed off the wall)
        rb.AddForce(wallNormal * wallJumpOutForce, ForceMode.Impulse);
        rb.AddForce(Vector3.up * wallJumpUpForce, ForceMode.Impulse);
        
        SetDoubleJumpAvailable(true); // Wall jump restores aerial double jump
        RegisterTechnique("WALL KICK", 180, new Color(0.3f, 0.9f, 1f), "WALL REBOUND");
    }
}