using System;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    private enum MovementState
    {
        Grounded,
        Airborne,
        Sliding
    };

    private MovementState state;
    
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction sprintAction;

    private Rigidbody rb;
    private float height;

    [SerializeField] private LayerMask groundLayer;
    
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 8f;

    private float sprintModifier = 1.75f;

    [SerializeField] private float accelerationSpeed = 60f;
    
    [SerializeField] private float jumpForce = 10f;
    private bool jumpQueued = false;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        moveAction = InputSystem.actions.FindAction("Move");
        jumpAction = InputSystem.actions.FindAction("Jump");
        sprintAction = InputSystem.actions.FindAction("Sprint");
        
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
        height = GetComponent<MeshRenderer>().bounds.size.y;
        Physics.gravity *= 2;
        
        state = MovementState.Grounded;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        switch (state)
        {
            case MovementState.Grounded: GroundedMovement(); break;
            case MovementState.Airborne: AirborneMovement(); break;
            case MovementState.Sliding: SlidingMovement(); break;
        }
    }

    void Update()
    {
        // If the player jumps this frame, jump action gets queued
        if (jumpAction.WasPressedThisFrame())
        {
            jumpQueued = true;
        }
    }

    void GroundedMovement()
    {
        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        
        // If the player has a jump queued from update()
        // Perform the jump and set the current state to airborne
        if (jumpQueued)
        {
            Vector3 tempV = rb.linearVelocity;
            rb.linearVelocity = new Vector3(tempV.x, jumpForce, tempV.z);
            jumpQueued = false;
            state = MovementState.Airborne;
        }
        
        // Check if the shift key is held and adjust the
        // amount of movement going to be performed this frame
        bool isSprinting = sprintAction.IsPressed();
        float currentSpeed;
        if (isSprinting)
        {
            currentSpeed = moveSpeed * sprintModifier;
        }
        else
        {
            currentSpeed = moveSpeed;
        }
        
        // Each movement from the input is in global x and z direction
        // Multiplying each part by local transform vectors will generate a vector that points in the
        // Local direction of where the player wants to go
        // actually... its just black magic. arrows or something idk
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

    void AirborneMovement()
    {
        // If in the air, shoot a ray towards the ground
        float castDist = 0.35f;
        Vector3 origin = transform.position - new Vector3(0, (height / 4f) - 0.05f, 0);
        RaycastHit groundHit;
        
        // If the sphere hits something and the distance from the origin of the ray
        // to that object is less than 0.2m and jump is queued
        // player is grounded and jumpQueued can be set back to false
        if (Physics.SphereCast(origin, height / 4, Vector3.down, out groundHit, castDist, groundLayer) && rb.linearVelocity.y <= 0)
        {
            //Debug.Log(groundHit.distance);
            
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
                state = MovementState.Grounded;
            }
        }
    }

    void SlidingMovement()
    {
        
    }
}