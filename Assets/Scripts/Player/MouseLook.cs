using UnityEngine;
using UnityEngine.InputSystem;

public class MouseLook : MonoBehaviour
{
    [Header("References")]
    // Yaw node: the player's facing direction. PlayerController reads movement
    // direction from this, so it must carry yaw ONLY (no pitch/roll).
    [SerializeField] private Transform orientation;

    // Pitch node: view-only, child of the orientation node.
    [SerializeField] private Transform cameraHolder;

    [Header("Look Settings")]
    [SerializeField] private float mouseSensitivity = 0.3f;
    [SerializeField] private float headClamp = 89f;
    [SerializeField] private PlayerController playerController;

    private float yRotation;
    private float xRotation;
    private bool wasWallRunning;
    private float wallRunYawCenter;

    // Mouse input action
    private InputAction lookAction;

    void Awake()
    {
        lookAction = InputSystem.actions.FindAction("Look");
    }

    void OnEnable()
    {
        lookAction.Enable();
    }

    void OnDisable()
    {
        lookAction.Disable();
    }

    // Accumulate look input every frame and apply the wallrun yaw clamp
    void Update()
    {
        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        yRotation += lookInput.x * mouseSensitivity;
        xRotation -= lookInput.y * mouseSensitivity;
        xRotation = Mathf.Clamp(xRotation, -headClamp, headClamp);

        bool wallRunning = playerController.IsWallRunning;

        // Snapshot facing the instant the wallrun starts
        if (wallRunning && !wasWallRunning) wallRunYawCenter = yRotation;

        // Only look 90 degrees either side of that while on the wall
        if (wallRunning) yRotation = Mathf.Clamp(yRotation, wallRunYawCenter - 90f, wallRunYawCenter + 90f);

        wasWallRunning = wallRunning;
    }

    // Both yaw and pitch are visual/aim only. Applied every rendered frame,
    // never through the physics body, so aiming stays smooth regardless of the
    // physics tick rate (or frame drops below it).
    void LateUpdate()
    {
        orientation.localRotation  = Quaternion.Euler(0f, yRotation, 0f);
        cameraHolder.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
