
using UnityEngine;

public class AnimationDebugger : MonoBehaviour
{
    [Header("Animator")]
    [SerializeField] private Animator animator;

    [Header("Transition Settings")]
    [SerializeField] private float transitionSpeed = 1f;

    private float currentSpeed = 0f;
    private float targetSpeed = 0f;

    private string currentAnimation = "";
    private float lastLoggedSpeed = -1f;

    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
    }

    void Update()
    {
        // Keyboard controls
        if (Input.GetKeyDown(KeyCode.Alpha1))
            SetTarget(0f, "Idle");

        if (Input.GetKeyDown(KeyCode.Alpha2))
            SetTarget(0.5f, "Walk");

        if (Input.GetKeyDown(KeyCode.Alpha3))
            SetTarget(1f, "Run");

        // Smooth transition
        currentSpeed = Mathf.MoveTowards(
            currentSpeed,
            targetSpeed,
            transitionSpeed * Time.deltaTime
        );

        animator.SetFloat("Speed", currentSpeed);

        // Debug output
        if (Mathf.Abs(currentSpeed - lastLoggedSpeed) >= 0.05f)
        {
            Debug.Log(
                $"[Animator] Speed: {currentSpeed:F2} | " +
                $"Animation: {GetAnimationName(currentSpeed)}"
            );

            lastLoggedSpeed = currentSpeed;
        }
    }

    void SetTarget(float speed, string animationName)
    {
        targetSpeed = speed;

        Debug.Log(
            $"[Animator] Switching to {animationName} " +
            $"(Target Speed: {speed:F2})"
        );
    }

    string GetAnimationName(float speed)
    {
        if (speed <= 0.01f)
            return "Idle";

        if (speed < 0.5f)
            return "Idle → Walk";

        if (Mathf.Approximately(speed, 0.5f))
            return "Walk";

        if (speed < 0.99f)
            return "Walk → Run";

        return "Run";
    }
}
