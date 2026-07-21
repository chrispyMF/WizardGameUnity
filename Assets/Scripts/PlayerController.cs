using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    private InputAction moveAction;

    private Rigidbody rb;

    [SerializeField] float moveSpeed = 5f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        moveAction = InputSystem.actions.FindAction("Move");
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
    }

    // Update is called once per frame
    void Update()
    {
        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        
        Vector3 moveDirection = new Vector3(moveInput.x, 0, moveInput.y);

        if (moveInput.x != 0 || moveDirection.z != 0)
        {
            rb.AddForce(moveSpeed * moveDirection.normalized * Time.deltaTime, ForceMode.Impulse);
        }
    }
}
