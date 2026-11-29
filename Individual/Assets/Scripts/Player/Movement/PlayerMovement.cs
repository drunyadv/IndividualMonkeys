using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed;

    [Tooltip("Optional walk/run control; disabled for existing scenes.")]
    public bool enableWalkRun;
    public float walkSpeed = 3.5f;
    public KeyCode sprintKey = KeyCode.LeftShift;
    private float CurrentMoveSpeed => enableWalkRun && !Input.GetKey(sprintKey) ? Mathf.Min(walkSpeed, moveSpeed) : moveSpeed;

    public float groundDrag;

    public float jumpForce;
    public float jumpCooldown;
    public float airMultiplier;
    bool readyJump;

    [Header("Keybinds")]
    public KeyCode jumpKey = KeyCode.Space;

    [Header("Ground Check")]
    public float playerHeight;
    public LayerMask whatIsGround;
    bool grounded;

    public Transform orientation;

    float horizontalInput;
    float verticalInput;

    Vector3 moveDirection;

    Rigidbody rb;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;

        readyJump = true;
    }

    private void Update()
    {
        // ground check
        grounded = Physics.Raycast(transform.position, Vector3.down, playerHeight * 0.5f + 0.2f, whatIsGround);

        MyInput();
        SpeedControl();

        // handle drag
        if(grounded)
            rb.linearDamping = groundDrag;
        else 
            rb.linearDamping = 0;
    }

    private void FixedUpdate() 
    {
        MovePlayer();
    }

    private void MyInput()
    {
        if (PauseMenu.isPaused)
        {
            horizontalInput = 0f;
            verticalInput = 0f;
            return;
        }
        horizontalInput = Input.GetAxisRaw("Horizontal");
        verticalInput = Input.GetAxisRaw("Vertical");

        // jump
        if(Input.GetKey(jumpKey) && readyJump && grounded)
        {
            readyJump = false;

            Jump();

            Invoke(nameof(JumpReset), jumpCooldown);
        }
    }

    private void MovePlayer()
    {
        if (PauseMenu.isPaused) return;
        moveDirection = orientation.forward * verticalInput + orientation.right * horizontalInput;

        if (moveDirection.magnitude > 0) // Проверка на нулевую скорость
        {
            if(grounded)
                rb.AddForce(moveDirection.normalized * CurrentMoveSpeed * 10f, ForceMode.Force);
            // in air
            else if(!grounded)
                rb.AddForce(moveDirection.normalized * CurrentMoveSpeed * 10f * airMultiplier, ForceMode.Force);
        }
    }

    private void SpeedControl()
    {
        Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        // limit velocity
        if(flatVel.magnitude > CurrentMoveSpeed)
        {
            Vector3 limitedVel = flatVel.normalized * CurrentMoveSpeed;
            rb.linearVelocity = new Vector3(limitedVel.x, rb.linearVelocity.y, limitedVel.z);
        }
    }

    private void Jump()
    {
        rb.linearVelocity =  new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        rb.AddForce(transform.up * jumpForce, ForceMode.Impulse);
    }

    private void JumpReset()
    {
        readyJump = true;
    }
}
