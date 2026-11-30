using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dedicated animation bridge between PlayerMovement and the Ch32 Humanoid Animator Controller.
/// Validates Animator parameter hashes once on initialization, avoids per-frame allocations,
/// enforces CharacterController-compatible root motion settings, and exposes public actions
/// for Captured (Kneeling) and Hands Forward Gesture states.
/// </summary>
[DisallowMultipleComponent]
public class Ch32PlayerAnimationBridge : MonoBehaviour
{
    #region Parameter Name Constants

    public const string ParamSpeed = "Speed";
    public const string ParamRawSpeed = "RawSpeed";
    public const string ParamMotionSpeed = "MotionSpeed";
    public const string ParamIsMoving = "IsMoving";
    public const string ParamIsSprinting = "IsSprinting";
    public const string ParamIsCrouching = "IsCrouching";
    public const string ParamIsGrounded = "IsGrounded";
    public const string ParamIsCaptured = "IsCaptured";
    public const string ParamTriggerCapture = "TriggerCapture";
    public const string ParamTriggerRelease = "TriggerRelease";
    public const string ParamTriggerGesture = "TriggerGesture";

    #endregion

    #region Inspector Fields

    [Header("References")]
    [Tooltip("Target Animator for the Ch32 character model. Auto-resolved in children if unassigned.")]
    [SerializeField] private Animator targetAnimator;

    [Tooltip("Reference to PlayerMovement. Auto-resolved on this GameObject or parent if unassigned.")]
    [SerializeField] private PlayerMovement playerMovement;

    [Header("Animation Smoothing & Root Motion")]
    [Tooltip("Damp time (seconds) applied to the Animator Speed float parameter for smooth Blend Tree transitions.")]
    [SerializeField, Range(0f, 0.25f)] private float speedParameterDampTime = 0.07f;

    [Tooltip("Forces Animator.applyRootMotion = false so CharacterController drives all movement accurately.")]
    [SerializeField] private bool disableRootMotion = true;

    #endregion

    #region Cached Parameter Hashes

    private static readonly int HashSpeed = Animator.StringToHash(ParamSpeed);
    private static readonly int HashRawSpeed = Animator.StringToHash(ParamRawSpeed);
    private static readonly int HashMotionSpeed = Animator.StringToHash(ParamMotionSpeed);
    private static readonly int HashIsMoving = Animator.StringToHash(ParamIsMoving);
    private static readonly int HashIsSprinting = Animator.StringToHash(ParamIsSprinting);
    private static readonly int HashIsCrouching = Animator.StringToHash(ParamIsCrouching);
    private static readonly int HashIsGrounded = Animator.StringToHash(ParamIsGrounded);
    private static readonly int HashIsCaptured = Animator.StringToHash(ParamIsCaptured);
    private static readonly int HashTriggerCapture = Animator.StringToHash(ParamTriggerCapture);
    private static readonly int HashTriggerRelease = Animator.StringToHash(ParamTriggerRelease);
    private static readonly int HashTriggerGesture = Animator.StringToHash(ParamTriggerGesture);

    #endregion

    #region Private State

    private readonly HashSet<int> _availableParameterHashes = new HashSet<int>();
    private RuntimeAnimatorController _cachedController;
    private int _cachedParameterCount = -1;
    private bool _parametersValidated;
    private bool _syncedThisFrame;

    public Animator TargetAnimator => targetAnimator;
    public bool IsReady => targetAnimator != null && targetAnimator.runtimeAnimatorController != null && _parametersValidated;

    #endregion

    #region Unity Lifecycle

    private void Awake()
    {
        ResolveReferences();
        ValidateAnimatorParameters();
    }

    private void OnEnable()
    {
        ResolveReferences();
        ValidateAnimatorParameters();
    }

    private void LateUpdate()
    {
        // Fallback synchronization if PlayerMovement did not push state this frame
        if (!_syncedThisFrame && playerMovement != null)
        {
            SyncMovementState(
                normalizedSpeed: playerMovement.NormalizedAnimationSpeed,
                rawSpeed: playerMovement.CurrentSpeed,
                isMoving: playerMovement.IsMoving,
                isSprinting: playerMovement.IsSprinting,
                isCrouching: playerMovement.IsCrouching,
                isGrounded: playerMovement.IsGrounded,
                isCaptured: playerMovement.IsCaptured
            );
        }

        _syncedThisFrame = false;
    }

    /// <summary>
    /// Intercepts root motion callbacks to guarantee Mixamo root motion never overrides CharacterController physics.
    /// </summary>
    private void OnAnimatorMove()
    {
        if (disableRootMotion && targetAnimator != null)
        {
            targetAnimator.applyRootMotion = false;
        }
    }

    #endregion

    #region Initialization & Validation

    public void ResolveReferences()
    {
        if (playerMovement == null)
        {
            playerMovement = GetComponent<PlayerMovement>();
            if (playerMovement == null)
            {
                playerMovement = GetComponentInParent<PlayerMovement>();
            }
        }

        if (targetAnimator == null)
        {
            targetAnimator = GetComponent<Animator>();
            if (targetAnimator == null)
            {
                targetAnimator = GetComponentInChildren<Animator>(true);
            }
        }

        if (targetAnimator != null && disableRootMotion)
        {
            targetAnimator.applyRootMotion = false;
            targetAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    public void ValidateAnimatorParameters()
    {
        _availableParameterHashes.Clear();
        _parametersValidated = false;

        if (targetAnimator == null || targetAnimator.runtimeAnimatorController == null)
        {
            return;
        }

        _cachedController = targetAnimator.runtimeAnimatorController;
        AnimatorControllerParameter[] parameters = targetAnimator.parameters;
        _cachedParameterCount = parameters.Length;
        for (int i = 0; i < parameters.Length; i++)
        {
            _availableParameterHashes.Add(parameters[i].nameHash);
        }

        _parametersValidated = true;
    }

    private bool EnsureAnimatorValid()
    {
        if (targetAnimator == null)
        {
            ResolveReferences();
            if (targetAnimator == null)
            {
                return false;
            }
        }

        if (targetAnimator.runtimeAnimatorController == null)
        {
            return false;
        }

        // AnimatorController assets can be rebuilt in-place while retaining the same
        // Unity object reference. Revalidate when their parameter count changes too.
        int currentParameterCount = targetAnimator.parameters.Length;
        if (!_parametersValidated ||
            _cachedController != targetAnimator.runtimeAnimatorController ||
            _cachedParameterCount != currentParameterCount)
        {
            ValidateAnimatorParameters();
        }

        return _parametersValidated;
    }

    private bool HasParameter(int hash)
    {
        return _availableParameterHashes.Contains(hash);
    }

    #endregion

    #region Movement State Synchronization

    /// <summary>
    /// Updates all locomotion Animator parameters for the current frame.
    /// Called directly by PlayerMovement.Update().
    /// </summary>
    public void SyncMovementState(
        float normalizedSpeed,
        float rawSpeed,
        bool isMoving,
        bool isSprinting,
        bool isCrouching,
        bool isGrounded,
        bool isCaptured)
    {
        _syncedThisFrame = true;

        if (!EnsureAnimatorValid())
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        float clampedNormalizedSpeed = isCaptured ? 0f : Mathf.Clamp01(normalizedSpeed);

        if (HasParameter(HashSpeed))
        {
            if (speedParameterDampTime > 0.001f && deltaTime > 0f && !isCaptured)
            {
                targetAnimator.SetFloat(HashSpeed, clampedNormalizedSpeed, speedParameterDampTime, deltaTime);
            }
            else
            {
                targetAnimator.SetFloat(HashSpeed, clampedNormalizedSpeed);
            }
        }

        if (HasParameter(HashRawSpeed))
        {
            targetAnimator.SetFloat(HashRawSpeed, isCaptured ? 0f : rawSpeed);
        }

        if (HasParameter(HashMotionSpeed))
        {
            targetAnimator.SetFloat(HashMotionSpeed, 1f);
        }

        if (HasParameter(HashIsMoving))
        {
            targetAnimator.SetBool(HashIsMoving, !isCaptured && isMoving);
        }

        if (HasParameter(HashIsSprinting))
        {
            targetAnimator.SetBool(HashIsSprinting, !isCaptured && isSprinting);
        }

        if (HasParameter(HashIsCrouching))
        {
            targetAnimator.SetBool(HashIsCrouching, !isCaptured && isCrouching);
        }

        if (HasParameter(HashIsGrounded))
        {
            targetAnimator.SetBool(HashIsGrounded, isGrounded);
        }

        if (HasParameter(HashIsCaptured))
        {
            targetAnimator.SetBool(HashIsCaptured, isCaptured);
        }
    }

    #endregion

    #region Public Actions (Capture, Release, Hands Forward Gesture)

    /// <summary>
    /// Triggers the Kneeling Down -> Kneeling Idle captured sequence.
    /// </summary>
    public void TriggerCaptureState()
    {
        if (!EnsureAnimatorValid())
        {
            return;
        }

        if (HasParameter(HashTriggerGesture))
        {
            targetAnimator.ResetTrigger(HashTriggerGesture);
        }

        if (HasParameter(HashTriggerRelease))
        {
            targetAnimator.ResetTrigger(HashTriggerRelease);
        }

        if (HasParameter(HashIsCaptured))
        {
            targetAnimator.SetBool(HashIsCaptured, true);
        }

        if (HasParameter(HashIsMoving))
        {
            targetAnimator.SetBool(HashIsMoving, false);
        }

        if (HasParameter(HashIsSprinting))
        {
            targetAnimator.SetBool(HashIsSprinting, false);
        }

        if (HasParameter(HashSpeed))
        {
            targetAnimator.SetFloat(HashSpeed, 0f);
        }

        if (HasParameter(HashTriggerCapture))
        {
            targetAnimator.SetTrigger(HashTriggerCapture);
        }
    }

    /// <summary>
    /// Exits the Kneeling Idle captured state and returns to normal locomotion.
    /// </summary>
    public void ReleaseCaptureState()
    {
        if (!EnsureAnimatorValid())
        {
            return;
        }

        if (HasParameter(HashTriggerCapture))
        {
            targetAnimator.ResetTrigger(HashTriggerCapture);
        }

        if (HasParameter(HashIsCaptured))
        {
            targetAnimator.SetBool(HashIsCaptured, false);
        }

        if (HasParameter(HashTriggerRelease))
        {
            targetAnimator.SetTrigger(HashTriggerRelease);
        }
    }

    /// <summary>
    /// Triggers the one-shot Hands Forward Gesture animation.
    /// </summary>
    public void TriggerHandsForwardGesture()
    {
        if (!EnsureAnimatorValid())
        {
            return;
        }

        if (HasParameter(HashIsCaptured) && targetAnimator.GetBool(HashIsCaptured))
        {
            return;
        }

        if (HasParameter(HashTriggerGesture))
        {
            targetAnimator.ResetTrigger(HashTriggerGesture);
            targetAnimator.SetTrigger(HashTriggerGesture);
        }
    }

    #endregion
}