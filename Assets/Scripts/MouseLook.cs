using UnityEngine;
using UnityEngine.InputSystem;

public class MouseLook : MonoBehaviour
{
    [Header("References")]
    [SerializeField] GameObject player;
    [SerializeField] GameObject cameraHolder;
    
    [Header("Look Settings")]
    [SerializeField] private float mouseSensitivity = 0.3f;
    [SerializeField] private float headClamp = 89f;
    
    // Amount of rotation being applied on the horizontal and vertical axis
    [SerializeField] private PlayerController playerController;
    private float yRotation;
    private float xRotation;
    private bool wasWallRunning;
    private float wallRunYawCenter;
    
    // Mouse input action
    private InputAction lookAction;
    
    // Run this when the object exists
    void Awake()
    {
        // Camera setup
        Transform cameraPitch = cameraHolder.transform;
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

    // Update is called once per frame
    void LateUpdate()
    {
        Vector2 lookInput = lookAction.ReadValue<Vector2>();

        yRotation += lookInput.x * mouseSensitivity;

        xRotation -= lookInput.y * mouseSensitivity;
        xRotation = Mathf.Clamp(xRotation, -headClamp, headClamp);

        bool wallRunning = playerController.IsWallRunning;

        // Snapshot the facing direction the instant the wall run begins
        if (wallRunning && !wasWallRunning)
        {
            wallRunYawCenter = yRotation;
        }

        // While on the wall, you can only look 90 degrees to either side of that
        if (wallRunning)
        {
            yRotation = Mathf.Clamp(yRotation, wallRunYawCenter - 90f, wallRunYawCenter + 90f);
        }

        wasWallRunning = wallRunning;

        player.transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);
        cameraHolder.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
