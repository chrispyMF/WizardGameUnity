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
    private float yRotation;
    private float xRotation;
    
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
    void Update()
    {
        // Read in the look vector
        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        
        // Horizontal rotation each frame
        player.transform.Rotate(Vector3.up * (mouseSensitivity * lookInput.x));
        
        // Vertical pitch 
        xRotation -= lookInput.y * mouseSensitivity;
        xRotation = Mathf.Clamp(xRotation, -headClamp, headClamp);
        cameraHolder.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
