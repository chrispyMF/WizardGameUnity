using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Assertions;

public class PlayerController : MonoBehaviour
{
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

    [Header("Movement Settings")]
    // Speed the player moves at, in units/sec
    [SerializeField] private float moveSpeed = 8f;

    // The percentage increase in speed the player gets when sprinting
    [SerializeField] private float sprintModifier = 1.75f;

    // The percentage decrease in speed the player gets when crouching
    [SerializeField] private float crouchModifier = 0.75f;

    // How fast the player crouches
    [SerializeField] private float crouchShrinkSpeed = 0.2f;

    // How fast the player accelerates, in units/sec^2
    [SerializeField] private float accelerationSpeed = 60f;

    // The force the player applies when jumping, in units/sec^2
    [SerializeField] private float jumpForce = 10f;
    
    [SerializeField] private float gravityModifier = 2f;

    [Header("Slide Settings")]
    // Speed the slide starts at (a faster run carries its own speed in instead)
    [SerializeField] private float slideBoost = 15f;

    // How hard the slide decays, in units/sec^2
    [SerializeField] private float slideFriction = 9f;

    // Hard cap on slide length, in seconds
    [SerializeField] private float maxSlideTime = 1.2f;

    // Below this speed the slide isn't worth keeping, so stand back up
    [SerializeField] private float slideExitSpeed = 5f;

    // How sharply the slide can be steered, in degrees/sec
    [SerializeField] private float slideSteerDegrees = 90f;

    // Crouching into a slide should snap down much faster than a normal crouch
    [SerializeField] private float slideShrinkSpeed = 6f;

    // Stops the player from chaining slides back to back forever
    [SerializeField] private float slideCooldown = 0.5f;

    // The percentage of the players max speed they must be going in order to slide
    [SerializeField] private float slideThreshold = 0.5f;
    
    [Header("Wallrunning Settings")]
    
    // Speed the player wallruns at
    [SerializeField] private float wallRunSpeed = 12f;
    
    // The rate at which wallrunning speed decays
    [SerializeField] private float wallRunFriction = 9f;
    
    // The most amount of seconds the player can wallrun for
    [SerializeField] private float maxWallRunTime = 4f;
    
    // The speed at which will cancel the wallrun if the player is slower than it
    [SerializeField] private float wallRunExitSpeed = 5f;
    
    // Percentage of the players max speed that needs to be reached to wallrun
    [SerializeField] private float wallRunThreshold = 0.5f;
    
    // The distance the wall needs to be from the player in order to start wallrunning
    [SerializeField] private float wallCastDist = 1.2f;
    
    // Amt of seconds it takes to full tilt cam while wall running
    [SerializeField] private float tiltSpeed = 0.75f;
    
    // Push force away from wall after jump
    [SerializeField] private float wallJumpSideForce = 12f;
    
    // Push up the wall after jump
    [SerializeField] private float wallJumpUpForce = 8f;
    
    // Amt of seconds in between wall runs
    [SerializeField] private float wallRunCooldown = 0.25f;
    
    // Minimum height required to wall run
    [SerializeField] private float minWallRunHeight = 1.5f;
    
    // Angle of the tilt
    [SerializeField] private float tiltAngle = 15;
    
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

    // Defines if a player has queued a jump or crouch this frame
    private bool jumpQueued = false;
    private bool crouchQueued = false;

    // Set when a crouch press cancels a slide, so that still holding the button
    // afterward doesn't drop the player straight back into a crouch
    private bool crouchHoldBlocked = false;

    private float slideTimer;
    private float slideCooldownTimer;
    private Vector3 slideDirection;

    private float wallRunTimer;
    private Vector3 wallNormal;
    private float targetRotation;
    private float wallRunSpeedCurrent;
    private float wallRunCdTimer;
    public bool IsWallRunning => state == MovementState.WallRunning;

    // ---------- Unity Flow ----------

    void Awake()
    {
        controls = new InputSystem_Actions();
        
        input = controls.Player;
    }
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    { 
        // Component gathering
        rb = GetComponent<Rigidbody>();
        playerCollider = GetComponent<CapsuleCollider>();

        // Physics changes
        rb.freezeRotation = true;

        // Useful variables
        height = playerCollider.height;
        crouchHeight = height / 2f;
        Assert.IsNotNull(Camera.main);
        cameraHeight = Camera.main.transform.localPosition.y;
        cameraCrouchHeight = cameraHeight / 2f;

        state = MovementState.Grounded;
    }

    // Update handles some of the physics and such
    void Update()
    {
        // If the player jumps this frame, jump action gets queued
        if (input.Jump.WasPressedThisFrame())
        {
            jumpQueued = true;
        }

        // If the player crouches, crouch action gets queued
        if (input.Crouch.WasPressedThisFrame())
        {
            crouchQueued = true;
        }
    }

    // FixedUpdate handles all of the player physics
    void FixedUpdate()
    {
        // Ticks down whether the player is sliding or not, so it also covers
        // the gap between one slide ending and the next being allowed
        slideCooldownTimer -= Time.fixedDeltaTime;
        wallRunCdTimer -= Time.fixedDeltaTime;
        
        rb.AddForce(Physics.gravity * (gravityModifier - 1f), ForceMode.Acceleration);
        
        switch (state)
        {
            case MovementState.Grounded:      GroundedMovement();    break;
            case MovementState.Airborne:      AirborneMovement();    break;
            case MovementState.Sliding:       SlidingMovement();     break;
            case MovementState.WallRunning:   WallRunningMovement(); break;
        }
    }

    void LateUpdate()
    {
        Quaternion target = Quaternion.Euler(0f, 0f, targetRotation);

        // Constant angular speed derived from "seconds to full tilt" -> always reaches target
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

    // This is that state that handles movement on the ground... shocking.
    void GroundedMovement()
    {
        // If the player has a jump queued from update()
        // Perform the jump and set the current state to airborne
        if (jumpQueued)
        {
            Vector3 tempV = rb.linearVelocity;
            rb.linearVelocity = new Vector3(tempV.x, jumpForce, tempV.z);
            jumpQueued = false;
            input.Jump.Disable();
            state = MovementState.Airborne;
        }

        // This is genuinely shit code but it works so idc
        bool isSprinting = input.Sprint.IsPressed();

        // A crouch that was left over from cancelling a slide only counts again
        // once the button has actually been let go of
        if (crouchHoldBlocked && !input.Crouch.IsPressed())
        {
            crouchHoldBlocked = false;
        }
        bool isCrouching = input.Crouch.IsPressed() && !crouchHoldBlocked;

        // By default, the player is walking so the movespeed is default
        float currentSpeed = moveSpeed;

        // Apply the change in height (if any) the player receives this frame from crouching
        ApplyCrouchHeight(isCrouching, crouchShrinkSpeed);

        // A fresh crouch press while sprinting starts a slide. Only ever a press,
        // never a hold, so that pressing crouch again can cancel it
        bool slidePressed = crouchQueued;
        crouchQueued = false;

        // Player has to be moving fast enough to slide
        Vector3 flatVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
        bool fastEnoughToSlide = flatVelocity.magnitude > moveSpeed * slideThreshold;

        // The jump above may have already thrown the player into the air this step,
        // in which case they shouldn't start sliding through the air
        if (state == MovementState.Grounded && slidePressed && isSprinting
            && fastEnoughToSlide && slideCooldownTimer <= 0f)
        {
            StartSlide();
            return;
        }

        // Crouching? Decrease movespeed. Checked first because holding both buttons
        // without a fresh press means crouch walking, not sprinting
        if (isCrouching)
        {
            currentSpeed = moveSpeed * crouchModifier;
        }
        // Just sprinting? Increase movespeed
        else if (isSprinting)
        {
            currentSpeed = moveSpeed * sprintModifier;
        }

        // Progress player's movement based on speed
        DoHorizontalMovement(currentSpeed);
    }

    void AirborneMovement()
    {
        // A crouch press made mid-air shouldn't be sitting in the queue waiting to
        // turn into a slide on landing
        crouchQueued = false;
        
        Vector3 flatVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
        bool fastEnoughToWallRun = flatVelocity.magnitude > moveSpeed * wallRunThreshold;
        
        if (fastEnoughToWallRun && wallRunCdTimer <= 0 && HighEnoughToWallRun() && TryDetectWall(out RaycastHit wallHit))
        {
            StartWallRun(wallHit);
            return;
        }

        // If the sphere hits the ground below the player and they aren't still
        // travelling upwards, they've landed and jumpQueued can be set back to false
        if (IsGrounded() && rb.linearVelocity.y <= 0)
        {
            // If the player is spamming space, jump is going to be queued for n+1 frame so
            // The player needs to jump again in order to prevent the input from being nullified
            if (jumpQueued)
            {
                // Directly set velocity vector in the y direction in order
                // to prevent a small weak jump being processed due to player falling
                Vector3 tempV = rb.linearVelocity;
                rb.linearVelocity = new Vector3(tempV.x, jumpForce, tempV.z);
                jumpQueued = false;
            }
            else
            {
                input.Jump.Enable();
                state = MovementState.Grounded;
            }
        }
    }

    void SlidingMovement()
    {
        slideTimer -= Time.fixedDeltaTime;

        // Slides squash down much faster than a normal crouch, otherwise the slide
        // would be over before the player ever looked like they were sliding
        ApplyCrouchHeight(true, slideShrinkSpeed);

        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 flatVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);
        float speed = flatVelocity.magnitude;

        // Pressing crouch a second time bails out of the slide. Jumping bails out too,
        // and jumpQueued is deliberately left alone so that GroundedMovement performs
        // the jump on the next step
        bool cancelled = crouchQueued || jumpQueued;
        if (crouchQueued)
        {
            crouchQueued = false;
            // The button is still physically down right now, so don't let the player
            // land back in a crouch the instant the slide ends
            crouchHoldBlocked = true;
        }

        // Out of time, out of speed, or the player asked to stop
        if (cancelled || slideTimer <= 0f || speed < slideExitSpeed)
        {
            EndSlide();
            return;
        }

        // Slid off of a ledge partway through
        if (!IsGrounded())
        {
            EndSlide();
            state = MovementState.Airborne;
            return;
        }

        // The slide direction is locked in at the start, but the player is allowed to
        // curve it a little instead of being stuck on rails
        Vector2 moveInput = input.Move.ReadValue<Vector2>();
        Vector3 steerDirection = transform.forward * moveInput.y + transform.right * moveInput.x;
        steerDirection.y = 0;
        if (steerDirection.sqrMagnitude > 0.01f)
        {
            slideDirection = Vector3.RotateTowards(slideDirection, steerDirection.normalized,
                slideSteerDegrees * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f).normalized;
        }

        // Bleed off speed over the slide so it always runs out on its own
        float newSpeed = Mathf.MoveTowards(speed, 0f, slideFriction * Time.fixedDeltaTime);

        // Vertical velocity is left untouched, same as the grounded movement does
        rb.linearVelocity = new Vector3(slideDirection.x * newSpeed, currentVelocity.y,
            slideDirection.z * newSpeed);
    }

    void WallRunningMovement()
    {
        input.Jump.Enable();
        wallRunTimer -= Time.fixedDeltaTime;
        
        wallRunSpeedCurrent = Mathf.MoveTowards(wallRunSpeedCurrent, 0f, wallRunFriction * Time.fixedDeltaTime);
        
        if (jumpQueued)
        {
            rb.linearVelocity = wallNormal * wallJumpSideForce
                                + Vector3.up * wallJumpUpForce
                                + AlongWall(wallNormal) * (wallRunSpeedCurrent * 0.5f);

            jumpQueued = false;
            wallRunCdTimer = wallRunCooldown;  // see below
            targetRotation = 0f;
            input.Jump.Disable();
            state = MovementState.Airborne;
            return;
        }

        if (wallRunTimer <= 0f || jumpQueued || !TryDetectWall(out RaycastHit wallHit) || wallRunSpeedCurrent < wallRunExitSpeed)
        {
            targetRotation = 0;
            input.Jump.Disable();
            state = MovementState.Airborne;
            return;
        }
        
        wallNormal = wallHit.normal;
        
        // Camera Tilt
        float side = Vector3.Dot(wallNormal, transform.right);
        targetRotation = -Math.Sign(side) * tiltAngle;
        
        
        
        // Apply wall running speed along the wall vector
        Vector3 wallRunningVelocity = AlongWall(wallNormal) * wallRunSpeedCurrent;
        
        // Apply a slight amount of force towards the wall to stick the player to it
        wallRunningVelocity += -wallNormal * 1f;
        
        // Zero out y velocity
        wallRunningVelocity.y = 0f;
        rb.linearVelocity = wallRunningVelocity;
    }

    // -- Slide transitions --

    // Locks in the direction and starting speed of a slide
    private void StartSlide()
    {
        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 flatVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);

        // Slide along whatever direction the player was already travelling in,
        // falling back on where they're facing if that somehow comes out as zero
        Vector3 facing = new Vector3(transform.forward.x, 0, transform.forward.z).normalized;
        slideDirection = flatVelocity.sqrMagnitude > 0.01f ? flatVelocity.normalized : facing;

        // A slide should never be slower than the sprint that led into it
        float entrySpeed = Mathf.Max(flatVelocity.magnitude, slideBoost);
        rb.linearVelocity = new Vector3(slideDirection.x * entrySpeed, currentVelocity.y,
            slideDirection.z * entrySpeed);

        slideTimer = maxSlideTime;
        state = MovementState.Sliding;
    }

    // Hands control back to the grounded state. The collider and camera are left where
    // they are, since GroundedMovement raises them back up on its own
    private void EndSlide()
    {
        slideTimer = 0f;
        slideCooldownTimer = slideCooldown;
        state = MovementState.Grounded;
    }
    
    // -- Wall Run Transitions
    private void StartWallRun(RaycastHit wallHit)
    {
        wallRunTimer = maxWallRunTime;
        wallNormal = wallHit.normal;
        Vector3 horizontalVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
        wallRunSpeedCurrent = Math.Max(horizontalVelocity.magnitude, wallRunSpeed);
        state = MovementState.WallRunning;
    }
    // -- Wall Run helpers --
    private Vector3 AlongWall(Vector3 normal)
    {
        // The vector that travels along the wall is perpendicular to up and the normal vector of the wall
        Vector3 alongWall = Vector3.Cross(normal, Vector3.up).normalized;
        
        // Find the actual direction we need to move in across the wall
        if (Vector3.Dot(alongWall, transform.forward) < 0)
        {
            alongWall = -alongWall;
        }

        return alongWall;
    }
    
    private bool HighEnoughToWallRun()
    {
        // No ground within minWallRunHeight below us = we're high enough
        return !Physics.Raycast(transform.position, Vector3.down, minWallRunHeight, groundLayer);
    }
    // Casts left and right relative to where the player faces. Returns true if a
    // wall-like surface is within range, handing back the hit so the caller can use
    // the normal to steer along the wall.
    private bool TryDetectWall(out RaycastHit wallHit)
    {
        // Right side first, then left. Only the first wall found matters.
        if (Physics.Raycast(transform.position, transform.right, out wallHit, wallCastDist, wallLayer)
            && IsWallLike(wallHit.normal))
        {
            return true;
        }

        if (Physics.Raycast(transform.position, -transform.right, out wallHit, wallCastDist, wallLayer)
            && IsWallLike(wallHit.normal))
        {
            return true;
        }

        return false;
    }

    // A wall's normal is roughly horizontal. A near-vertical normal is a floor or
    // ceiling, not something you can run along.
    private bool IsWallLike(Vector3 normal)
    {
        return Mathf.Abs(Vector3.Dot(normal, Vector3.up)) < 0.1f;
    }
    // ---------- Shared helpers ----------

    private void DoHorizontalMovement(float currentSpeed)
    {
        // Read input and get movement direction
        Vector2 moveInput = input.Move.ReadValue<Vector2>();
        Vector3 moveDirection = transform.forward * moveInput.y + transform.right * moveInput.x;

        // Ensure the player isn't going to move in the y direction
        moveDirection.y = 0;

        // Strip the magnitude from the vector and just use it for direction
        moveDirection.Normalize();

        // The end position that the player will be at after moving
        Vector3 targetVelocity = moveDirection * currentSpeed;

        // Moving with wasd doesn't touch vertical axis, so when using the current velocity
        // we have to make sure that its only the horizontal and not both horizontal + vertical
        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 currentHorizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);

        // Smoothly move towards the goal ending distance this frame
        Vector3 newHorizontalVelocity = Vector3.MoveTowards(currentHorizontalVelocity, targetVelocity,
            accelerationSpeed * Time.fixedDeltaTime);

        // Set the velocity of the rigidBody to the new velocity horizontally and maintain vertical
        rb.linearVelocity = new Vector3(newHorizontalVelocity.x, currentVelocity.y, newHorizontalVelocity.z);
    }

    // Moves the collider and camera towards either standing or crouching height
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

    private void SetColliderHeight(float newHeight)
    {
        playerCollider.height = newHeight;
        playerCollider.center = new Vector3(0, (newHeight - height) / 2, 0);
    }

    // Sphere cast just under the player's feet. Crouching keeps the bottom of the
    // capsule in the same place, so this works at any collider height
    private bool IsGrounded()
    {
        float castDist = 0.35f;
        Vector3 origin = transform.position - new Vector3(0, (height / 4f) - 0.05f, 0);

        return Physics.SphereCast(origin, height / 4f, Vector3.down, out _, castDist, groundLayer);
    }
}
