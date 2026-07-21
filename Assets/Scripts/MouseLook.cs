using UnityEngine;
using UnityEngine.InputSystem;

public class MouseLook : MonoBehaviour
{
    // How fast the player camera turns around
    public float mouseSensitivity = 0.3f;

    // Reference the Camera Holder gameObject, this controls the yaw of the camera without affecting player model
    private GameObject cameraHolder;
    private Transform cameraPitch;
    private float yRotation;
    private float xRotation;

    private GameObject player;

    private InputAction lookAction;
    // Run this when the object exists
    void Awake()
    {
        // Camera setup
        cameraHolder = GameObject.Find("Camera Holder");
        player = GameObject.Find("Player");
        cameraPitch = cameraHolder.transform;
        lookAction = InputSystem.actions.FindAction("Look");
    }

    void OnEnable()
    {
        lookAction.Enable();
    }

    // Update is called once per frame
    void Update()
    {
        Vector2 lookInput = lookAction.ReadValue<Vector2>();
        player.transform.Rotate(Vector3.up * mouseSensitivity * lookInput.x);
        xRotation -= lookInput.y * mouseSensitivity;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);
        cameraPitch.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }
}
