using UnityEngine;

/// <summary>
/// Feeds the Ch32 Animator Controller with movement, crouch and captured parameters.
/// Put this component on the Player root beside PlayerMovement.
/// The Animator can live on the visual character child.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class Ch32PlayerAnimationBridge : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private Animator animator;

    [Header("Animation smoothing")]
    [SerializeField, Min(0f)] private float speedDampTime = 0.12f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int CrouchHash = Animator.StringToHash("IsCrouching");
    private static readonly int CapturedHash = Animator.StringToHash("IsCaptured");
    private static readonly int CaptureTriggerHash = Animator.StringToHash("Capture");

    private bool isCaptured;

    private void Reset()
    {
        movement = GetComponent<PlayerMovement>();
        animator = GetComponentInChildren<Animator>(true);
    }

    private void Awake()
    {
        if (movement == null)
            movement = GetComponent<PlayerMovement>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            Debug.LogError(
                "Ch32PlayerAnimationBridge could not find an Animator on this Player or its children.",
                this);
            enabled = false;
            return;
        }

        if (movement == null)
        {
            movement = GetComponentInParent<PlayerMovement>();
        }

        animator.applyRootMotion = false;

        if (movement == null)
        {
            Debug.LogWarning(
                "Ch32PlayerAnimationBridge could not find PlayerMovement. " +
                "Assign the Player root reference in the Inspector.",
                this);
        }

        ValidateParameter("Speed", AnimatorControllerParameterType.Float);
        ValidateParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        ValidateParameter("IsCaptured", AnimatorControllerParameterType.Bool);
        ValidateParameter("Capture", AnimatorControllerParameterType.Trigger);

        animator.SetBool(CapturedHash, isCaptured);
    }

    private void Update()
    {
        if (animator == null)
            return;

        if (movement != null)
        {
            animator.SetFloat(
                SpeedHash,
                movement.AnimationSpeed,
                speedDampTime,
                Time.deltaTime);

            animator.SetBool(CrouchHash, movement.IsCrouching);
        }

        animator.SetBool(CapturedHash, isCaptured);
    }

    /// <summary>
    /// Call SetCaptured(true) when the guard catches the player.
    /// Call SetCaptured(false) only when gameplay allows the player to recover.
    /// </summary>
    public void SetCaptured(bool captured)
    {
        if (isCaptured == captured)
            return;

        isCaptured = captured;

        // Freeze player input/movement while the caught animation is playing.
        // Re-enable movement only when gameplay explicitly releases the player.
        if (movement != null)
            movement.enabled = !isCaptured;

        if (animator == null)
            return;

        animator.SetFloat(SpeedHash, 0f);
        animator.SetBool(CapturedHash, isCaptured);

        if (isCaptured)
            animator.SetTrigger(CaptureTriggerHash);
        else
            animator.ResetTrigger(CaptureTriggerHash);
    }

    private void ValidateParameter(
        string parameterName,
        AnimatorControllerParameterType expectedType)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name != parameterName)
                continue;

            if (parameter.type != expectedType)
            {
                Debug.LogWarning(
                    "Animator parameter '" + parameterName +
                    "' has the wrong type. Expected " + expectedType + ".",
                    this);
            }

            return;
        }

        Debug.LogWarning(
            "Animator Controller is missing parameter '" + parameterName + "'.",
            this);
    }
}
