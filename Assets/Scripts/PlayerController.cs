using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : MonoBehaviour
{
    private InputAction moveAction;

    private Rigidbody rb;

    [SerializeField] private float moveSpeed = 5f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        moveAction = InputSystem.actions.FindAction("Move");
        rb = GetComponent<Rigidbody>();
    }

    // Update is called once per frame
    void Update()
    {
        Vector2 moveInput = moveAction.ReadValue<Vector2>();

        if (moveInput.x != 0 || moveInput.y != 0)
        {
            rb.AddForce(moveSpeed * moveInput.normalized * Time.deltaTime, ForceMode.Impulse);
        }
    }
}
