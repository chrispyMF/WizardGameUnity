using System;
using UnityEngine;
using UnityEngine.Assertions;

public class PlayerController : MonoBehaviour
{
    // The player is always in exactly one of these movement states
    private enum MovementState
    {
        Grounded,
        Airborne,
        Sliding,
        WallRunning
    };

    // ---------- Inspector settings ----------

    [SerializeField] private LayerMask groundLayer;

    [SerializeField] private LayerMask wallLayer;

    [SerializeField] private Transform cameraTilt;
    
    [SerializeField] private Transform cameraTransform;

    // Yaw node driven by MouseLook. This is the player's facing direction;
    // the physics body itself never rotates.
    [SerializeField] private Transform orientation;

    [Header("Movement Settings")]
    // Base walk speed, in units/sec
    [SerializeField] private float moveSpeed = 8f;

    // Speed multiplier while sprinting
    [SerializeField] private float sprintModifier = 1.75f;

    // Speed multiplier while crouching
    [SerializeField] private float crouchModifier = 0.75f;

    // How fast the collider/camera shrink into a crouch, in units/sec
    [SerializeField] private float crouchShrinkSpeed = 0.2f;

    // How fast the player accelerates toward target speed, in units/sec^2
    [SerializeField] private float accelerationSpeed = 60f;

    // Upward velocity set on jump, in units/sec
    [SerializeField] private float jumpForce = 10f;
    
    // Window the player has to bhop
    [SerializeField] private float jumpBufferTime = 0.1f;

    // Extra gravity as a multiple of Physics.gravity (1 = normal, 2 = double)
    [SerializeField] private float gravityModifier = 2f;
    
    // Amount the camera tilts when moving left/right
    [SerializeField] private float movementTiltZ = 4f;
    
    // Amount the camera tilts when moving forward/backward
    [SerializeField] private float movementTiltX = 4f;

    // Fastest the player can move in air
    [SerializeField] private float airMaxSpeed = 10f;
    
    // The acceleration of the player in the air
    [SerializeField] private float airAccelerationSpeed = 20f;

    [Header("Slide Settings")]
    // Minimum slide start speed; a faster run carries its own speed in instead
    [SerializeField] private float slideBoost = 15f;

    // How fast the slide bleeds off speed, in units/sec^2
    [SerializeField] private float slideFriction = 9f;

    // Hard cap on slide length, in seconds
    [SerializeField] private float maxSlideTime = 1.2f;

    // Drop below this speed and the slide ends
    [SerializeField] private float slideExitSpeed = 5f;

    // How sharply the slide can be steered, in degrees/sec
    [SerializeField] private float slideSteerDegrees = 90f;

    // Crouch shrink speed while sliding (snaps down faster than a normal crouch)
    [SerializeField] private float slideShrinkSpeed = 6f;

    // Minimum gap between slides, in seconds
    [SerializeField] private float slideCooldown = 0.5f;

    // Fraction of move speed required before a slide is allowed
    [SerializeField] private float slideThreshold = 0.5f;
    
    [Header("Wallrunning Settings")]

    // Starting wallrun speed, in units/sec
    [SerializeField] private float wallRunSpeed = 12f;

    // How fast wallrun speed bleeds off, in units/sec^2
    [SerializeField] private float wallRunFriction = 9f;

    // Hard cap on wallrun length, in seconds
    [SerializeField] private float maxWallRunTime = 4f;

    // Drop below this speed and the wallrun ends
    [SerializeField] private float wallRunExitSpeed = 5f;

    // Fraction of move speed required before a wallrun is allowed
    [SerializeField] private float wallRunThreshold = 0.5f;

    // How close a wall must be to start/continue a wallrun
    [SerializeField] private float wallCastDist = 1.2f;

    // Seconds to reach full camera tilt while wallrunning
    [SerializeField] private float tiltSpeed = 0.75f;

    // Sideways launch velocity when jumping off a wall
    [SerializeField] private float wallJumpSideForce = 12f;

    // Upward launch velocity when jumping off a wall
    [SerializeField] private float wallJumpUpForce = 8f;

    // Minimum gap between wallruns, in seconds
    [SerializeField] private float wallRunCooldown = 0.25f;

    // Minimum clearance below the player to allow a wallrun
    [SerializeField] private float minWallRunHeight = 1.5f;

    // Camera roll angle while wallrunning, in degrees
    [SerializeField] private float tiltAngle = 15;

    // Steepest slope the player can stand on, in degrees
    [SerializeField] private float maxSlopeAngle = 50f;
    
    // ---------- Cached components ----------

    private CapsuleCollider playerCollider;
    private Rigidbody rb;

    // ---------- Cached heights, measured once in Start ----------

    private float height;
    private float crouchHeight;
    private float cameraHeight;
    private float cameraCrouchHeight;

    // ---------- Input actions ----------

    private InputSystem_Actions controls;
    private InputSystem_Actions.PlayerActions input;

    // ---------- Runtime state ----------

    private MovementState state;

    // Inputs are read in Update and consumed in FixedUpdate
    private bool crouchQueued;

    // Set when a crouch press cancels a slide, so still holding the button
    // afterward doesn't drop the player straight back into a crouch
    private bool crouchHoldBlocked;

    // Slide runtime
    private float slideTimer;
    private float jumpBufferTimer;
    private float slideCooldownTimer;
    private Vector3 slideDirection;

    // Wallrun runtime
    private float wallRunTimer;
    private Vector3 wallNormal;
    private float targetRotationZ;
    private float targetRotationX;
    private float wallRunSpeedCurrent;
    private float wallRunCdTimer;
    public bool IsWallRunning => state == MovementState.WallRunning;

    // ---------- Unity Flow ----------

    void Awake()
    {
        controls = new InputSystem_Actions();
        
        input = controls.Player;
    }
    
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        playerCollider = GetComponent<CapsuleCollider>();

        // Physics drives position; rotation is handled manually
        rb.freezeRotation = true;
        Application.targetFrameRate = 120;
        QualitySettings.vSyncCount = 0;

        // Cache stand/crouch heights once so crouch can lerp between them
        height = playerCollider.height;
        crouchHeight = height / 2f;
        Assert.IsNotNull(cameraTransform);
        cameraHeight = cameraTransform.localPosition.y;
        cameraCrouchHeight = cameraHeight / 2f;

        state = MovementState.Grounded;
    }

    // Poll inputs here; they're acted on in FixedUpdate
    void Update()
    {
        if (input.Jump.WasPressedThisFrame())
        {
            jumpBufferTimer = jumpBufferTime;
        }

        if (input.Crouch.WasPressedThisFrame())
        {
            crouchQueued = true;
        }
    }

    // All movement physics runs here
    void FixedUpdate()
    {
        // Tick cooldowns down, including the gap between consecutive slides/wallruns
        slideCooldownTimer -= Time.fixedDeltaTime;
        wallRunCdTimer -= Time.fixedDeltaTime;
        jumpBufferTimer -= Time.fixedDeltaTime;

        // Apply the extra gravity on top of Unity's built-in gravity
        rb.AddForce(Physics.gravity * (gravityModifier - 1f), ForceMode.Acceleration);
        
        switch (state)
        {
            case MovementState.Grounded:      GroundedMovement();    break;
            case MovementState.Airborne:      AirborneMovement();    break;
            case MovementState.Sliding:       SlidingMovement();     break;
            case MovementState.WallRunning:   WallRunningMovement(); break;
        }
    }

    // Eases the camera roll toward its current target every frame
    void LateUpdate()
    {
        // Strafe lean only when not wallrunning (wallrun owns the tilt in that state)
        if (state != MovementState.WallRunning)
        {
            Vector3 flat = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
            float lateral = Vector3.Dot(flat, orientation.right);
            float forward = Vector3.Dot(flat, orientation.forward);
            float tLat = Mathf.Clamp(lateral / moveSpeed, -1f, 1f);
            float tFwd = Mathf.Clamp(forward / moveSpeed, -1f, 1f);
            targetRotationZ = -tLat * movementTiltZ;
            targetRotationX =  tFwd * movementTiltX;
        }

        Quaternion target = Quaternion.Euler(targetRotationX, 0f, targetRotationZ);
        float degreesThisFrame = (tiltAngle * tiltSpeed) * Time.deltaTime;
        cameraTilt.localRotation = Quaternion.RotateTowards(cameraTilt.localRotation, target, degreesThisFrame);
    }

    void OnEnable()
    {
        controls.Enable();
    }

    void OnDisable()
    {
        controls.Disable();
    }

    // ---------- Movement states ----------

    // Walking, sprinting, crouching, jumping, and entering slides
    void GroundedMovement()
    {
        // Consume a queued jump: set vertical velocity and go airborne
        if (jumpBufferTimer > 0f)
        {
            Vector3 tempV = rb.linearVelocity;
            rb.linearVelocity = new Vector3(tempV.x, jumpForce, tempV.z);
            jumpBufferTimer = 0f;
            state = MovementState.Airborne;
        }

        bool isSprinting = input.Sprint.IsPressed();

        // A crouch held over from a cancelled slide only counts again
        // once the button is released and re-pressed
        if (crouchHoldBlocked && !input.Crouch.IsPressed())
        {
            crouchHoldBlocked = false;
        }
        bool isCrouching = input.Crouch.IsPressed() && !crouchHoldBlocked;

        // Default to walk speed
        float currentSpeed = moveSpeed;

        // Lerp collider/camera toward stand or crouch height this frame
        ApplyCrouchHeight(isCrouching, crouchShrinkSpeed);

        // A fresh crouch press (not a hold) is what can start a slide
        bool slidePressed = crouchQueued;
        crouchQueued = false;

        // Must be moving fast enough to slide
        Vector3 flatVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
        bool fastEnoughToSlide = flatVelocity.magnitude > moveSpeed * slideThreshold;

        // Skip if the jump above already sent us airborne this step
        if (state == MovementState.Grounded && slidePressed && isSprinting
            && fastEnoughToSlide && slideCooldownTimer <= 0f)
        {
            StartSlide();
            return;
        }

        // Crouch checked before sprint: holding both without a fresh press is crouch-walking
        if (isCrouching)
        {
            currentSpeed = moveSpeed * crouchModifier;
        }
        else if (isSprinting)
        {
            currentSpeed = moveSpeed * sprintModifier;
        }

        DoHorizontalMovement(currentSpeed);
    }

    // In the air: try to start a wallrun, otherwise watch for landing
    void AirborneMovement()
    {
        // Discard any crouch press so it can't turn into a slide on landing
        crouchQueued = false;

        AirControl();
        
        Vector3 flatVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
        bool fastEnoughToWallRun = flatVelocity.magnitude > moveSpeed * wallRunThreshold;
        
        if (fastEnoughToWallRun && wallRunCdTimer <= 0 && HighEnoughToWallRun() && TryDetectWall(out RaycastHit wallHit))
        {
            StartWallRun(wallHit);
            return;
        }

        // Landed once there's ground below and we're no longer rising
        if (IsGrounded() && rb.linearVelocity.y <= 0)
        {
            // A jump buffered just before landing fires immediately so the input
            // isn't swallowed; otherwise re-enable jump and hand back to grounded
            if (jumpBufferTimer > 0f)
            {
                // Set velocity directly so a fast fall doesn't weaken the jump
                Vector3 tempV = rb.linearVelocity;
                rb.linearVelocity = new Vector3(tempV.x, jumpForce, tempV.z);
                jumpBufferTimer = 0f;
            }
            else
            {
                state = MovementState.Grounded;
            }
        }
    }

    // Locked-direction, speed-bleeding slide with a little steering
    void SlidingMovement()
    {
        slideTimer -= Time.fixedDeltaTime;

        // Squash down fast so the slide is visible before it ends
        ApplyCrouchHeight(true, slideShrinkSpeed);

        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 flatVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);
        float speed = flatVelocity.magnitude;

        // Crouch or jump cancels the slide. jumpQueued is left set so
        // GroundedMovement performs the jump on the next step
        bool cancelled = crouchQueued || jumpBufferTimer > 0;
        if (crouchQueued)
        {
            crouchQueued = false;
            // Button is still held, so block dropping straight back into a crouch
            crouchHoldBlocked = true;
        }

        // End on cancel, timeout, or too slow
        if (cancelled || slideTimer <= 0f || speed < slideExitSpeed)
        {
            EndSlide();
            return;
        }

        // Slid off a ledge partway through
        if (!IsGrounded())
        {
            EndSlide();
            state = MovementState.Airborne;
            return;
        }

        // Direction is locked at slide start, but allow a little steering off the rails
        Vector2 moveInput = input.Move.ReadValue<Vector2>();
        Vector3 steerDirection = orientation.forward * moveInput.y + orientation.right * moveInput.x;
        steerDirection.y = 0;
        if (steerDirection.sqrMagnitude > 0.01f)
        {
            slideDirection = Vector3.RotateTowards(slideDirection, steerDirection.normalized,
                slideSteerDegrees * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f).normalized;
        }

        // Bleed off speed so the slide always runs out on its own
        float newSpeed = Mathf.MoveTowards(speed, 0f, slideFriction * Time.fixedDeltaTime);

        // Leave vertical velocity alone, same as grounded movement
        rb.linearVelocity = new Vector3(slideDirection.x * newSpeed, currentVelocity.y,
            slideDirection.z * newSpeed);
    }

    // Runs along a wall, tilts the camera, and launches off on jump
    void WallRunningMovement()
    {
        input.Jump.Enable();
        wallRunTimer -= Time.fixedDeltaTime;
        
        wallRunSpeedCurrent = Mathf.MoveTowards(wallRunSpeedCurrent, 0f, wallRunFriction * Time.fixedDeltaTime);
        
        // Jump off: launch away from the wall, upward, plus some along-wall momentum
        if (jumpBufferTimer > 0f)
        {
            rb.linearVelocity = wallNormal * wallJumpSideForce
                                + Vector3.up * wallJumpUpForce
                                + AlongWall(wallNormal) * (wallRunSpeedCurrent * 0.5f);

            jumpBufferTimer = 0f;
            wallRunCdTimer = wallRunCooldown;
            targetRotationZ = 0f;
            state = MovementState.Airborne;
            return;
        }

        // End the wallrun on timeout, lost wall, or too slow
        if (wallRunTimer <= 0f || !TryDetectWall(out RaycastHit wallHit) || wallRunSpeedCurrent < wallRunExitSpeed)
        {
            targetRotationZ = 0;
            state = MovementState.Airborne;
            return;
        }
        
        wallNormal = wallHit.normal;
        
        // Roll the camera toward whichever side the wall is on
        float side = Vector3.Dot(wallNormal, orientation.right);
        targetRotationZ = -Math.Sign(side) * tiltAngle;
        
        
        
        // Move along the wall at the current wallrun speed
        Vector3 wallRunningVelocity = AlongWall(wallNormal) * wallRunSpeedCurrent;
        
        // Nudge toward the wall so the player sticks to it
        wallRunningVelocity += -wallNormal * 1f;
        
        // No vertical drift while wallrunning
        wallRunningVelocity.y = 0f;
        rb.linearVelocity = wallRunningVelocity;
    }

    // -- Slide transitions --

    // Locks in slide direction and starting speed
    private void StartSlide()
    {
        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 flatVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);

        // Slide along current travel direction, falling back on facing if it's zero
        Vector3 facing = new Vector3(orientation.forward.x, 0, orientation.forward.z).normalized;
        slideDirection = flatVelocity.sqrMagnitude > 0.01f ? flatVelocity.normalized : facing;

        // Never slower than the run that led into it
        float entrySpeed = Mathf.Max(flatVelocity.magnitude, slideBoost);
        rb.linearVelocity = new Vector3(slideDirection.x * entrySpeed, currentVelocity.y,
            slideDirection.z * entrySpeed);

        slideTimer = maxSlideTime;
        state = MovementState.Sliding;
    }

    // Hands control back to grounded; it raises the collider/camera back up on its own
    private void EndSlide()
    {
        slideTimer = 0f;
        slideCooldownTimer = slideCooldown;
        state = MovementState.Grounded;
    }
    
    // -- Wall run transitions --

    // Locks in the wall and carries in the player's current speed
    private void StartWallRun(RaycastHit wallHit)
    {
        wallRunTimer = maxWallRunTime;
        wallNormal = wallHit.normal;
        Vector3 horizontalVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
        wallRunSpeedCurrent = Math.Max(horizontalVelocity.magnitude, wallRunSpeed);
        state = MovementState.WallRunning;
    }
    // -- Wall run helpers --

    // Direction to travel along the wall, oriented to match where the player faces
    private Vector3 AlongWall(Vector3 normal)
    {
        // Along-wall direction is perpendicular to both up and the wall normal
        Vector3 alongWall = Vector3.Cross(normal, Vector3.up).normalized;
        
        // Flip it if it points behind the player
        if (Vector3.Dot(alongWall, orientation.forward) < 0)
        {
            alongWall = -alongWall;
        }

        return alongWall;
    }
    
    // High enough to wallrun when there's no ground within minWallRunHeight below
    private bool HighEnoughToWallRun()
    {
        return !Physics.Raycast(transform.position, Vector3.down, minWallRunHeight, groundLayer);
    }

    // Casts right then left. Returns the first wall-like hit within range so the
    // caller can steer along its normal.
    private bool TryDetectWall(out RaycastHit wallHit)
    {
        // Right side first, then left; first wall found wins
        if (Physics.Raycast(transform.position, orientation.right, out wallHit, wallCastDist, wallLayer)
            && IsWallLike(wallHit.normal))
        {
            return true;
        }

        if (Physics.Raycast(transform.position, -orientation.right, out wallHit, wallCastDist, wallLayer)
            && IsWallLike(wallHit.normal))
        {
            return true;
        }

        return false;
    }

    // Wall-like = roughly horizontal normal; near-vertical means floor/ceiling
    private bool IsWallLike(Vector3 normal)
    {
        return Mathf.Abs(Vector3.Dot(normal, Vector3.up)) < 0.1f;
    }
    // ---------- Shared helpers ----------

    // Accelerates horizontal velocity toward the WASD input direction
    private void DoHorizontalMovement(float currentSpeed)
    {
        // Build move direction from input relative to facing
        Vector2 moveInput = input.Move.ReadValue<Vector2>();
        Vector3 moveDirection = orientation.forward * moveInput.y + orientation.right * moveInput.x;

        // Flatten and normalize to a pure direction
        moveDirection.y = 0;
        moveDirection.Normalize();

        // Target horizontal velocity for this speed
        Vector3 targetVelocity = moveDirection * currentSpeed;

        // Work on horizontal velocity only so we don't clobber vertical motion
        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 currentHorizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);

        // Accelerate toward the target this frame
        Vector3 newHorizontalVelocity = Vector3.MoveTowards(currentHorizontalVelocity, targetVelocity,
            accelerationSpeed * Time.fixedDeltaTime);

        // Apply new horizontal velocity, keep vertical untouched
        rb.linearVelocity = new Vector3(newHorizontalVelocity.x, currentVelocity.y, newHorizontalVelocity.z);
    }

    // Lerps collider and camera toward stand or crouch height
    private void ApplyCrouchHeight(bool crouched, float shrinkSpeed)
    {
        float heightTarget = crouched ? crouchHeight : height;
        float cameraTarget = crouched ? cameraCrouchHeight : cameraHeight;

        SetColliderHeight(Mathf.MoveTowards(playerCollider.height, heightTarget,
            shrinkSpeed * Time.fixedDeltaTime));

        Vector3 cameraPosition = cameraTransform.localPosition;
        cameraPosition.y = Mathf.MoveTowards(cameraPosition.y, cameraTarget,
            shrinkSpeed * Time.fixedDeltaTime);
        cameraTransform.localPosition = cameraPosition;
    }

    // Resizes the capsule while keeping its bottom (the feet) planted
    private void SetColliderHeight(float newHeight)
    {
        playerCollider.height = newHeight;
        playerCollider.center = new Vector3(0, (newHeight - height) / 2, 0);
    }

    // Sphere cast just below the feet. Crouching keeps the capsule bottom fixed,
    // so this works at any collider height
    private bool IsGrounded()
    {
        float castDist = 0.35f;
        Vector3 origin = transform.position - new Vector3(0, (height / 4f) - 0.05f, 0);

        if (Physics.SphereCast(origin, height / 4f, Vector3.down, out RaycastHit hit, castDist, groundLayer))
        {
            // Only ground if the surface is flat enough to stand on
            return Vector3.Angle(hit.normal, Vector3.up) <= maxSlopeAngle;
        }
        return false;
    }

    private void AirControl()
    {
        Vector2 moveInput = input.Move.ReadValue<Vector2>();
        if (moveInput.sqrMagnitude < 0.01f) return;   // no input = don't touch momentum

        Vector3 wishDir = orientation.forward * moveInput.y + orientation.right * moveInput.x;
        wishDir.y = 0;
        wishDir.Normalize();

        Vector3 horizVel = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);

        // How fast we're already going in the direction we want to push
        float projVel = Vector3.Dot(horizVel, wishDir);

        // Only accelerate up to the cap — never fight momentum we already have
        float addSpeed = airMaxSpeed - projVel;
        if (addSpeed <= 0f) return;

        float accel = Mathf.Min(airAccelerationSpeed * Time.fixedDeltaTime, addSpeed);
        horizVel += wishDir * accel;
        rb.linearVelocity = new Vector3(horizVel.x, rb.linearVelocity.y, horizVel.z);
    }
}
