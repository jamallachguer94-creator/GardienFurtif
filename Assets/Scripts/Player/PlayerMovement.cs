using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Professional third-person & first-person compatible character movement controller
/// for Gardien Furtif (Unity 6.3 LTS).
/// Handles camera-relative locomotion, sprinting, stealth crouching with overhead
/// obstruction checks, slope/stair stabilization, smooth rotation, and captured/gesture state locks.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    #region Enums & State Types

    public enum LocomotionState
    {
        Idle = 0,
        Walking = 1,
        Sprinting = 2,
        CrouchIdle = 3,
        CrouchWalking = 4,
        Captured = 5
    }

    #endregion

    #region Inspector Settings

    [Header("References")]
    [Tooltip("Transform of the camera used for camera-relative movement. Auto-resolved if left empty.")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("Optional reference to the PlayerCameraController for first/third-person mode awareness.")]
    [SerializeField] private PlayerCameraController cameraController;

    [Tooltip("Animation bridge responsible for driving the Ch32 Animator Controller.")]
    [SerializeField] private Ch32PlayerAnimationBridge animationBridge;

    [Header("Movement Speeds")]
    [Tooltip("Standard walking speed in meters per second.")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 2.8f;

    [Tooltip("Sprinting speed in meters per second (Left Shift).")]
    [SerializeField, Min(0.1f)] private float sprintSpeed = 5.4f;

    [Tooltip("Stealth crouched walking speed in meters per second (Left Ctrl).")]
    [SerializeField, Min(0.1f)] private float crouchSpeed = 1.65f;

    [Header("Acceleration & Responsiveness")]
    [Tooltip("Rate at which the character accelerates toward target speed (m/s^2).")]
    [SerializeField, Min(1f)] private float acceleration = 18.0f;

    [Tooltip("Rate at which the character decelerates to a stop when input is released (m/s^2).")]
    [SerializeField, Min(1f)] private float deceleration = 24.0f;

    [Tooltip("Multiplier applied to acceleration when reversing or sharply changing movement direction.")]
    [SerializeField, Range(1f, 3f)] private float turnBackAccelerationBoost = 1.65f;

    [Tooltip("Airborne horizontal control multiplier (0 = no air control, 1 = full control).")]
    [SerializeField, Range(0f, 1f)] private float airControlMultiplier = 0.45f;

    [Header("Character Rotation")]
    [Tooltip("Smooth time (seconds) for rotating the character toward the movement direction. Lower = snappier.")]
    [SerializeField, Range(0.02f, 0.4f)] private float rotationSmoothTime = 0.085f;

    [Tooltip("Maximum angular velocity in degrees per second when turning.")]
    [SerializeField, Min(90f)] private float maxRotationSpeed = 720f;

    [Tooltip("If enabled, character rotation follows camera yaw directly when First-Person camera mode is active.")]
    [SerializeField] private bool alignRotationWithCameraInFirstPerson = true;

    [Header("Gravity & Grounding")]
    [Tooltip("Downward gravitational acceleration (m/s^2).")]
    [SerializeField] private float gravity = -22.0f;

    [Tooltip("Constant downward velocity applied while grounded to keep the player glued to stairs and slopes.")]
    [SerializeField] private float groundedStickVelocity = -3.0f;

    [Tooltip("Maximum downward fall speed (m/s).")]
    [SerializeField] private float terminalVelocity = -40.0f;

    [Tooltip("Additional probe distance below the capsule to maintain grounding across stairs and slopes.")]
    [SerializeField, Range(0.02f, 0.5f)] private float groundCheckDistance = 0.18f;

    [Tooltip("Radius scale relative to CharacterController radius for the ground check sphere.")]
    [SerializeField, Range(0.5f, 1.0f)] private float groundCheckRadiusScale = 0.9f;

    [Tooltip("Physics layers considered solid ground and ceiling obstacles. Exclude Player layer.")]
    [SerializeField] private LayerMask environmentLayerMask = ~0;

    [Header("Crouching & Capsule Dimensions")]
    [Tooltip("If true, player must hold Left Ctrl to stay crouched. If false, Left Ctrl toggles crouch.")]
    [SerializeField] private bool holdToCrouch = true;

    [Tooltip("CharacterController capsule height while standing.")]
    [SerializeField, Min(1.0f)] private float standingHeight = 1.80f;

    [Tooltip("CharacterController capsule center while standing.")]
    [SerializeField] private Vector3 standingCenter = new Vector3(0f, 0.90f, 0f);

    [Tooltip("CharacterController capsule height while crouching.")]
    [SerializeField, Min(0.5f)] private float crouchingHeight = 1.10f;

    [Tooltip("CharacterController capsule center while crouching.")]
    [SerializeField] private Vector3 crouchingCenter = new Vector3(0f, 0.55f, 0f);

    [Tooltip("Camera eye height while standing (used by PlayerCameraController).")]
    [SerializeField, Min(0.5f)] private float standingEyeHeight = 1.62f;

    [Tooltip("Camera eye height while crouching (used by PlayerCameraController).")]
    [SerializeField, Min(0.3f)] private float crouchingEyeHeight = 0.98f;

    [Tooltip("CharacterController capsule radius.")]
    [SerializeField, Min(0.15f)] private float capsuleRadius = 0.30f;

    [Tooltip("Interpolation speed for adjusting capsule height and center during crouch transitions.")]
    [SerializeField, Min(1f)] private float crouchTransitionSpeed = 12.0f;

    [Tooltip("Extra vertical safety clearance required above standing height before allowing stand-up.")]
    [SerializeField, Range(0.01f, 0.25f)] private float headroomClearanceBuffer = 0.06f;

    [Header("Controls")]
    [Tooltip("Key used for sprinting.")]
    [SerializeField] private KeyCode sprintKey = KeyCode.LeftShift;

    [Tooltip("Key used for crouching.")]
    [SerializeField] private KeyCode crouchKey = KeyCode.LeftControl;

    [Header("Special Actions")]
    [Tooltip("If false, movement input is temporarily suppressed while playing Hands Forward Gesture.")]
    [SerializeField] private bool allowMovementDuringGesture = false;

    [Tooltip("Duration in seconds that movement is locked if allowMovementDuringGesture is false.")]
    [SerializeField, Min(0.1f)] private float gestureMovementLockDuration = 1.75f;

    #endregion

    #region Public Properties (Compatible API)

    /// <summary>Current high-level locomotion state.</summary>
    public LocomotionState CurrentState { get; private set; } = LocomotionState.Idle;

    /// <summary>True when the player is in the crouched state (by input or forced by low ceiling).</summary>
    public bool IsCrouching { get; private set; }

    /// <summary>True when the player is actively sprinting.</summary>
    public bool IsSprinting { get; private set; }

    /// <summary>True when the player has non-zero movement intent and is allowed to move.</summary>
    public bool IsMoving { get; private set; }

    /// <summary>True when the player is reliably grounded on navigable geometry.</summary>
    public bool IsGrounded { get; private set; } = true;

    /// <summary>True when the player has been captured by a guard (Kneeling state).</summary>
    public bool IsCaptured { get; private set; }

    /// <summary>Alias for IsCaptured.</summary>
    public bool IsKneeling => IsCaptured;

    /// <summary>True when there is sufficient overhead clearance to stand up from a crouch.</summary>
    public bool HasHeadroomToStand { get; private set; } = true;

    /// <summary>Current smoothed horizontal speed (m/s). Does not drop to 0 when walking into a wall.</summary>
    public float CurrentSpeed { get; private set; }

    /// <summary>Horizontal planar speed (m/s) used by NoiseEmitter and ProceduralCharacterAnimator.</summary>
    public float PlanarSpeed => CurrentSpeed;

    /// <summary>Actual physical planar speed from CharacterController velocity (m/s).</summary>
    public float ActualPlanarSpeed { get; private set; }

    /// <summary>Current interpolated eye height above the player's feet (used by PlayerCameraController).</summary>
    public float EyeHeight => _currentEyeHeight > 0.01f
        ? _currentEyeHeight
        : Mathf.Lerp(standingEyeHeight, crouchingEyeHeight, CrouchBlend);

    /// <summary>Configured walking speed (m/s).</summary>
    public float WalkSpeed => walkSpeed;

    /// <summary>Configured sprinting speed (m/s).</summary>
    public float SprintSpeed => sprintSpeed;

    /// <summary>Configured crouching speed (m/s).</summary>
    public float CrouchSpeed => crouchSpeed;

    /// <summary>
    /// Normalized locomotion speed for Animator Blend Trees:
    /// Standing: 0.0 = Idle, 0.5 = Walk, 1.0 = Sprint.
    /// Crouching: 0.0 = Crouch Idle, 0.5..1.0 = Crouched Walk.
    /// </summary>
    public float NormalizedAnimationSpeed { get; private set; }

    /// <summary>Alias for NormalizedAnimationSpeed.</summary>
    public float NormalizedSpeed => NormalizedAnimationSpeed;

    /// <summary>Current normalized 2D movement input vector.</summary>
    public Vector2 MoveInput => _moveInput;

    /// <summary>Current normalized world-space movement direction on the horizontal plane.</summary>
    public Vector3 MoveDirection { get; private set; }

    /// <summary>Current planar velocity vector (m/s).</summary>
    public Vector3 PlanarVelocity => _currentPlanarVelocity;

    /// <summary>Current 3D velocity vector (m/s).</summary>
    public Vector3 Velocity => new Vector3(_currentPlanarVelocity.x, _verticalVelocity, _currentPlanarVelocity.z);

    /// <summary>Current vertical velocity (m/s).</summary>
    public float VerticalVelocity => _verticalVelocity;

    /// <summary>Normalized crouch height blend (0 = full standing height, 1 = full crouched height).</summary>
    public float CrouchBlend { get; private set; }

    /// <summary>Active camera Transform used for camera-relative movement.</summary>
    public Transform CameraTransform
    {
        get => cameraTransform;
        set => SetCameraTransform(value);
    }

    /// <summary>Exposes the underlying CharacterController.</summary>
    public CharacterController Controller => _characterController;

    #endregion

    #region Events

    public event Action<bool> OnCrouchStateChanged;
    public event Action<bool> OnCaptureStateChanged;
    public event Action OnHandsForwardGestureTriggered;

    #endregion

    #region Private Fields

    private CharacterController _characterController;
    private Collider[] _selfColliders;
    private readonly Collider[] _headroomHitsBuffer = new Collider[12];
    private readonly RaycastHit[] _headroomRayHitsBuffer = new RaycastHit[12];
    private readonly RaycastHit[] _groundHitsBuffer = new RaycastHit[8];

    private Vector2 _moveInput;
    private bool _sprintHeld;
    private bool _crouchRequested;

    private Vector3 _currentPlanarVelocity;
    private float _verticalVelocity;
    private float _rotationVelocity;
    private float _gestureLockTimer;
    private float _currentEyeHeight = 1.62f;
    private Vector3 _groundNormal = Vector3.up;
    private float _nextCameraResolveTime;

    private const float InputDeadzone = 0.01f;
    private const float VelocityStopThreshold = 0.008f;
    private const float CameraResolveInterval = 1.0f;

    #endregion

    #region Unity Lifecycle

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _selfColliders = GetComponentsInChildren<Collider>(true);

        // Ensure no Rigidbody is actively fighting the CharacterController
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        ResolveDependencies(forceImmediate: true);
        ApplyInitialCapsuleDimensions();
    }

    private void OnEnable()
    {
        ResolveDependencies(forceImmediate: true);
        _groundNormal = Vector3.up;

        if (_verticalVelocity > 0f)
        {
            _verticalVelocity = groundedStickVelocity;
        }
    }

    private void OnDisable()
    {
        // Reset active motion state cleanly so disabling the controller never leaves residual drift or running animations
        _moveInput = Vector2.zero;
        _sprintHeld = false;
        _currentPlanarVelocity = Vector3.zero;
        _verticalVelocity = 0f;
        CurrentSpeed = 0f;
        ActualPlanarSpeed = 0f;
        NormalizedAnimationSpeed = 0f;
        IsMoving = false;
        IsSprinting = false;
        MoveDirection = Vector3.zero;

        if (animationBridge != null)
        {
            animationBridge.SyncMovementState(
                normalizedSpeed: 0f,
                rawSpeed: 0f,
                isMoving: false,
                isSprinting: false,
                isCrouching: IsCrouching,
                isGrounded: IsGrounded,
                isCaptured: IsCaptured
            );
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
        {
            return;
        }

        ResolveDependencies(forceImmediate: false);

        if (_gestureLockTimer > 0f)
        {
            _gestureLockTimer = Mathf.Max(0f, _gestureLockTimer - deltaTime);
        }

        // 1. Read player input (suppressed if captured)
        ReadPlayerInput();

        // 2. Check grounding & surface normal
        UpdateGroundingState();

        // 3. Evaluate crouch state & overhead clearance
        UpdateCrouchState(deltaTime);

        // 4. Calculate camera-relative movement & planar velocity
        UpdatePlanarMovement(deltaTime);

        // 5. Update character rotation
        UpdateCharacterRotation(deltaTime);

        // 6. Apply gravity and move CharacterController
        UpdateVerticalAndApplyMovement(deltaTime);

        // 7. Update high-level state & notify animation bridge
        UpdateLocomotionStateAndAnimations();
    }

    private void OnValidate()
    {
        walkSpeed = Mathf.Max(0.1f, walkSpeed);
        sprintSpeed = Mathf.Max(walkSpeed, sprintSpeed);
        crouchSpeed = Mathf.Clamp(crouchSpeed, 0.1f, walkSpeed);
        standingHeight = Mathf.Max(1.0f, standingHeight);
        crouchingHeight = Mathf.Clamp(crouchingHeight, 0.5f, standingHeight - 0.2f);
        standingEyeHeight = Mathf.Clamp(standingEyeHeight, 0.5f, standingHeight);
        crouchingEyeHeight = Mathf.Clamp(crouchingEyeHeight, 0.3f, crouchingHeight);
        capsuleRadius = Mathf.Clamp(capsuleRadius, 0.15f, crouchingHeight * 0.45f);
        standingCenter.y = standingHeight * 0.5f;
        crouchingCenter.y = crouchingHeight * 0.5f;
        _currentEyeHeight = IsCrouching ? crouchingEyeHeight : standingEyeHeight;
    }

    #endregion

    #region Initialization & Dependency Resolution

    private void ResolveDependencies(bool forceImmediate)
    {
        if (animationBridge == null)
        {
            animationBridge = GetComponent<Ch32PlayerAnimationBridge>();
            if (animationBridge == null)
            {
                animationBridge = GetComponentInChildren<Ch32PlayerAnimationBridge>();
            }
        }

        if (cameraTransform != null && cameraController != null)
        {
            return;
        }

        if (!forceImmediate && Time.unscaledTime < _nextCameraResolveTime)
        {
            return;
        }

        _nextCameraResolveTime = Time.unscaledTime + CameraResolveInterval;

        if (cameraController == null)
        {
            cameraController = GetComponentInChildren<PlayerCameraController>(true);
            if (cameraController == null && Camera.main != null)
            {
                cameraController = Camera.main.GetComponentInParent<PlayerCameraController>();
            }
        }

        if (cameraTransform == null)
        {
            if (Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
            else if (cameraController != null)
            {
                Camera cam = cameraController.GetComponentInChildren<Camera>();
                cameraTransform = cam != null ? cam.transform : cameraController.transform;
            }
        }
    }

    private void ApplyInitialCapsuleDimensions()
    {
        CrouchBlend = IsCrouching ? 1f : 0f;
        _currentEyeHeight = Mathf.Lerp(standingEyeHeight, crouchingEyeHeight, CrouchBlend);

        if (_characterController == null)
        {
            return;
        }

        _characterController.radius = capsuleRadius;
        _characterController.height = IsCrouching ? crouchingHeight : standingHeight;
        _characterController.center = IsCrouching ? crouchingCenter : standingCenter;
    }

    #endregion

    #region Input Handling (Legacy & New Input System Compatible)

    private void ReadPlayerInput()
    {
        if (IsCaptured)
        {
            _moveInput = Vector2.zero;
            _sprintHeld = false;
            _crouchRequested = false;
            return;
        }

        Vector2 rawInput = Vector2.zero;
        bool sprintInput = false;
        bool crouchHeldInput = false;
        bool crouchPressedThisFrame = false;

#if ENABLE_LEGACY_INPUT_MANAGER
        // Explicit WASD + Arrow keys without Input Manager gravity lag for crisp responsiveness
        float x = 0f;
        float y = 0f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;

        if (Mathf.Approximately(x, 0f) && Mathf.Approximately(y, 0f))
        {
            x = Input.GetAxisRaw("Horizontal");
            y = Input.GetAxisRaw("Vertical");
        }

        rawInput = new Vector2(x, y);
        sprintInput = Input.GetKey(sprintKey);
        crouchHeldInput = Input.GetKey(crouchKey);
        crouchPressedThisFrame = Input.GetKeyDown(crouchKey);
#elif ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            float x = 0f;
            float y = 0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;

            rawInput = new Vector2(x, y);
            sprintInput = kb.leftShiftKey.isPressed;
            crouchHeldInput = kb.leftCtrlKey.isPressed;
            crouchPressedThisFrame = kb.leftCtrlKey.wasPressedThisFrame;
        }
#endif

        // Suppress movement if locked by a one-shot gesture
        if (!allowMovementDuringGesture && _gestureLockTimer > 0f)
        {
            rawInput = Vector2.zero;
            sprintInput = false;
        }

        // Normalize diagonal input so diagonal speed never exceeds 1.0
        _moveInput = Vector2.ClampMagnitude(rawInput, 1f);
        _sprintHeld = sprintInput;

        if (holdToCrouch)
        {
            _crouchRequested = crouchHeldInput;
        }
        else if (crouchPressedThisFrame)
        {
            _crouchRequested = !_crouchRequested;
        }

    }

    #endregion

    #region Grounding & Slope Detection

    private void UpdateGroundingState()
    {
        _groundNormal = Vector3.up;

        bool controllerGrounded = _characterController.isGrounded;
        float checkRadius = Mathf.Max(0.05f, _characterController.radius * groundCheckRadiusScale);

        // Origin starts slightly above the bottom hemisphere center of the capsule
        Vector3 capsuleBottomSphereCenter = transform.position + _characterController.center
            - Vector3.up * (Mathf.Max(0f, _characterController.height * 0.5f - _characterController.radius));
        Vector3 castOrigin = capsuleBottomSphereCenter + Vector3.up * 0.08f;
        float castDistance = groundCheckDistance + 0.08f;

        int hitCount = Physics.SphereCastNonAlloc(
            castOrigin,
            checkRadius,
            Vector3.down,
            _groundHitsBuffer,
            castDistance,
            environmentLayerMask,
            QueryTriggerInteraction.Ignore
        );

        bool sphereHitGround = false;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = _groundHitsBuffer[i];
            if (hit.collider == null || IsSelfCollider(hit.collider))
            {
                continue;
            }

            // Ensure surface slope is within CharacterController slope limit
            float slopeAngle = Vector3.Angle(hit.normal, Vector3.up);
            if (slopeAngle <= _characterController.slopeLimit + 1f && hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                _groundNormal = hit.normal;
                sphereHitGround = true;
            }
        }

        IsGrounded = controllerGrounded || (sphereHitGround && _verticalVelocity <= 0.1f);
    }

    #endregion

    #region Crouch & Overhead Clearance

    private void UpdateCrouchState(float deltaTime)
    {
        HasHeadroomToStand = CheckHeadroomForStanding();

        bool shouldCrouch;
        if (IsCaptured)
        {
            // In captured state, stand capsule up if headroom allows so kneeling collider remains consistent
            shouldCrouch = !HasHeadroomToStand && IsCrouching;
        }
        else
        {
            // Remain crouched if player holds Left Ctrl OR if a low ceiling blocks standing up
            shouldCrouch = _crouchRequested || (IsCrouching && !HasHeadroomToStand);
        }

        if (shouldCrouch != IsCrouching)
        {
            IsCrouching = shouldCrouch;
            OnCrouchStateChanged?.Invoke(IsCrouching);
        }

        // Smoothly interpolate CharacterController capsule height and center
        float targetHeight = IsCrouching ? crouchingHeight : standingHeight;
        Vector3 targetCenter = IsCrouching ? crouchingCenter : standingCenter;

        _characterController.radius = capsuleRadius;
        _characterController.height = Mathf.MoveTowards(
            _characterController.height,
            targetHeight,
            crouchTransitionSpeed * deltaTime
        );
        _characterController.center = Vector3.MoveTowards(
            _characterController.center,
            targetCenter,
            crouchTransitionSpeed * 0.5f * deltaTime
        );

        float heightRange = Mathf.Max(0.01f, standingHeight - crouchingHeight);
        CrouchBlend = Mathf.Clamp01((standingHeight - _characterController.height) / heightRange);
        _currentEyeHeight = Mathf.Lerp(standingEyeHeight, crouchingEyeHeight, CrouchBlend);
    }

    /// <summary>
    /// Checks only for surfaces above the player. Horizontal walls, closed doors and
    /// furniture in front of the character must block movement, not force a crouch.
    /// Downward-facing ceiling surfaces are detected with short upward rays.
    /// </summary>
    private bool CheckHeadroomForStanding()
    {
        float startHeight = crouchingHeight + 0.04f;
        float rayDistance = Mathf.Max(
            0.1f,
            standingHeight + headroomClearanceBuffer - startHeight);
        float offset = capsuleRadius * 0.68f;
        Vector3 baseOrigin = transform.position + Vector3.up * startHeight;

        // Five samples cover the center and the four sides of the standing head area.
        if (HasCeilingAbove(baseOrigin, rayDistance))
            return false;

        if (HasCeilingAbove(baseOrigin + transform.right * offset, rayDistance))
            return false;

        if (HasCeilingAbove(baseOrigin - transform.right * offset, rayDistance))
            return false;

        if (HasCeilingAbove(baseOrigin + transform.forward * offset, rayDistance))
            return false;

        if (HasCeilingAbove(baseOrigin - transform.forward * offset, rayDistance))
            return false;

        return true;
    }

    private bool HasCeilingAbove(Vector3 rayOrigin, float rayDistance)
    {
        int hitCount = Physics.RaycastNonAlloc(
            rayOrigin,
            Vector3.up,
            _headroomRayHitsBuffer,
            rayDistance,
            environmentLayerMask,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = _headroomRayHitsBuffer[i].collider;
            if (hitCollider == null || IsSelfCollider(hitCollider))
                continue;

            // A ceiling underside faces downward. Vertical walls and door faces
            // have near-horizontal normals and are deliberately ignored here.
            if (_headroomRayHitsBuffer[i].normal.y <= -0.55f)
                return true;
        }

        return false;
    }

    private bool IsSelfCollider(Collider col)
    {
        if (col == _characterController || col.transform.IsChildOf(transform))
        {
            return true;
        }

        if (_selfColliders != null)
        {
            for (int i = 0; i < _selfColliders.Length; i++)
            {
                if (_selfColliders[i] == col)
                {
                    return true;
                }
            }
        }

        return false;
    }

    #endregion

    #region Camera-Relative Planar Movement

    private void UpdatePlanarMovement(float deltaTime)
    {
        float inputMagnitude = _moveInput.magnitude;
        bool hasInput = !IsCaptured && inputMagnitude > InputDeadzone;

        // Calculate camera-relative horizontal basis vectors
        Vector3 camForward = transform.forward;
        Vector3 camRight = transform.right;

        if (cameraTransform != null)
        {
            camForward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            camRight = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up);

            if (camForward.sqrMagnitude < 0.0001f)
            {
                camForward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
            }

            camForward.Normalize();
            camRight.Normalize();
        }
        else
        {
            camForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            camRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        }

        Vector3 desiredDirection = camRight * _moveInput.x + camForward * _moveInput.y;
        if (desiredDirection.sqrMagnitude > 1f)
        {
            desiredDirection.Normalize();
        }

        MoveDirection = hasInput ? desiredDirection.normalized : Vector3.zero;
        IsMoving = hasInput;

        // Prevent sprinting while crouching, captured, or stationary
        IsSprinting = hasInput && _sprintHeld && !IsCrouching && !IsCaptured;

        float targetSpeed = 0f;
        if (hasInput)
        {
            float baseMaxSpeed = IsCrouching ? crouchSpeed : (IsSprinting ? sprintSpeed : walkSpeed);
            targetSpeed = baseMaxSpeed * inputMagnitude;
        }

        Vector3 targetPlanarVelocity = MoveDirection * targetSpeed;

        // Determine responsive acceleration / deceleration rate
        float rate = hasInput ? acceleration : deceleration;
        if (hasInput && _currentPlanarVelocity.sqrMagnitude > 0.05f)
        {
            float directionAlignment = Vector3.Dot(_currentPlanarVelocity.normalized, MoveDirection);
            if (directionAlignment < 0.25f)
            {
                // Apply turn-back boost for crisp direction changes without ice-skating
                rate *= turnBackAccelerationBoost;
            }
        }

        if (!IsGrounded)
        {
            rate *= airControlMultiplier;
        }

        _currentPlanarVelocity = Vector3.MoveTowards(
            _currentPlanarVelocity,
            targetPlanarVelocity,
            rate * deltaTime
        );

        // Eliminate micro-sliding when stopping
        if (!hasInput && _currentPlanarVelocity.sqrMagnitude < VelocityStopThreshold * VelocityStopThreshold)
        {
            _currentPlanarVelocity = Vector3.zero;
        }

        // Intended planar speed drives animations reliably even when blocked against walls/furniture
        CurrentSpeed = _currentPlanarVelocity.magnitude;
    }

    #endregion

    #region Character Rotation

    private void UpdateCharacterRotation(float deltaTime)
    {
        if (IsCaptured)
        {
            return;
        }

        bool isFirstPersonMode = IsCameraInFirstPersonMode();

        if (isFirstPersonMode && alignRotationWithCameraInFirstPerson && cameraTransform != null)
        {
            Vector3 fpForward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            if (fpForward.sqrMagnitude > 0.001f)
            {
                float targetYaw = Mathf.Atan2(fpForward.x, fpForward.z) * Mathf.Rad2Deg;
                float smoothedYaw = Mathf.SmoothDampAngle(
                    transform.eulerAngles.y,
                    targetYaw,
                    ref _rotationVelocity,
                    rotationSmoothTime * 0.5f,
                    maxRotationSpeed,
                    deltaTime
                );
                transform.rotation = Quaternion.Euler(0f, smoothedYaw, 0f);
            }
            return;
        }

        // Third-person camera-relative rotation: face the intended movement direction smoothly
        if (IsMoving && MoveDirection.sqrMagnitude > 0.001f)
        {
            float targetYaw = Mathf.Atan2(MoveDirection.x, MoveDirection.z) * Mathf.Rad2Deg;
            float smoothedYaw = Mathf.SmoothDampAngle(
                transform.eulerAngles.y,
                targetYaw,
                ref _rotationVelocity,
                rotationSmoothTime,
                maxRotationSpeed,
                deltaTime
            );
            transform.rotation = Quaternion.Euler(0f, smoothedYaw, 0f);
        }
    }

    private bool IsCameraInFirstPersonMode()
    {
        if (cameraController == null)
        {
            return false;
        }

        if (cameraTransform != null)
        {
            Vector3 planarOffset = Vector3.ProjectOnPlane(cameraTransform.position - transform.position, Vector3.up);
            return planarOffset.sqrMagnitude < 0.12f;
        }

        return false;
    }

    #endregion

    #region Gravity, Slope Projection & Controller Displacement

    private void UpdateVerticalAndApplyMovement(float deltaTime)
    {
        if (IsGrounded && _verticalVelocity <= 0f)
        {
            _verticalVelocity = groundedStickVelocity;
        }
        else
        {
            _verticalVelocity = Mathf.Max(terminalVelocity, _verticalVelocity + gravity * deltaTime);
        }

        // Project horizontal velocity onto the navigable slope plane so moving up/down ramps is smooth
        Vector3 slopeAdjustedPlanarVelocity = _currentPlanarVelocity;
        if (IsGrounded && _groundNormal != Vector3.up && _currentPlanarVelocity.sqrMagnitude > 0.0001f)
        {
            float speed = _currentPlanarVelocity.magnitude;
            slopeAdjustedPlanarVelocity = Vector3.ProjectOnPlane(_currentPlanarVelocity, _groundNormal).normalized * speed;
        }

        Vector3 finalDisplacement = (slopeAdjustedPlanarVelocity + Vector3.up * _verticalVelocity) * deltaTime;

        if (_characterController.enabled)
        {
            CollisionFlags flags = _characterController.Move(finalDisplacement);

            // If hitting a ceiling while moving upward, zero out upward velocity
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }
        }

        Vector3 actualHorizontalVel = _characterController.velocity;
        actualHorizontalVel.y = 0f;
        ActualPlanarSpeed = actualHorizontalVel.magnitude;
    }

    #endregion

    #region State Calculation & Animation Bridge Synchronization

    private void UpdateLocomotionStateAndAnimations()
    {
        if (IsCaptured)
        {
            CurrentState = LocomotionState.Captured;
            NormalizedAnimationSpeed = 0f;
        }
        else if (IsCrouching)
        {
            bool crouchMoving = CurrentSpeed > 0.08f;
            CurrentState = crouchMoving ? LocomotionState.CrouchWalking : LocomotionState.CrouchIdle;

            // Normalized crouch speed: 0 = Crouching Idle, 0.5..1.0 = Crouched Walking
            float crouchRatio = crouchSpeed > 0.01f ? Mathf.Clamp01(CurrentSpeed / crouchSpeed) : 0f;
            NormalizedAnimationSpeed = crouchRatio * 0.5f;
        }
        else
        {
            if (CurrentSpeed <= 0.08f)
            {
                CurrentState = LocomotionState.Idle;
                NormalizedAnimationSpeed = 0f;
            }
            else if (CurrentSpeed <= walkSpeed + 0.05f)
            {
                CurrentState = LocomotionState.Walking;
                float walkRatio = walkSpeed > 0.01f ? Mathf.Clamp01(CurrentSpeed / walkSpeed) : 0f;
                NormalizedAnimationSpeed = walkRatio * 0.5f;
            }
            else
            {
                CurrentState = LocomotionState.Sprinting;
                float sprintSpan = Mathf.Max(0.1f, sprintSpeed - walkSpeed);
                float sprintRatio = Mathf.Clamp01((CurrentSpeed - walkSpeed) / sprintSpan);
                NormalizedAnimationSpeed = 0.5f + sprintRatio * 0.5f;
            }
        }

        if (animationBridge != null)
        {
            animationBridge.SyncMovementState(
                normalizedSpeed: NormalizedAnimationSpeed,
                rawSpeed: CurrentSpeed,
                isMoving: IsMoving,
                isSprinting: IsSprinting,
                isCrouching: IsCrouching,
                isGrounded: IsGrounded,
                isCaptured: IsCaptured
            );
        }
    }

    #endregion

    #region Public Gameplay & AI Integration Methods

    /// <summary>
    /// Assigns the camera Transform used for camera-relative movement calculations.
    /// Called by PlayerCameraController during initialization.
    /// </summary>
    public void SetCameraTransform(Transform newCameraTransform)
    {
        cameraTransform = newCameraTransform;
        if (cameraTransform != null && cameraController == null)
        {
            cameraController = cameraTransform.GetComponentInParent<PlayerCameraController>();
        }
    }

    /// <summary>
    /// Captures the player (triggers Kneeling Down -> Kneeling Idle) and locks all regular movement inputs.
    /// Ready for Guard AI integration.
    /// </summary>
    public void CapturePlayer()
    {
        SetCaptured(true);
    }

    /// <summary>
    /// Releases the player from the captured state and restores normal movement control.
    /// Ready for Guard AI integration.
    /// </summary>
    public void ReleasePlayer()
    {
        SetCaptured(false);
    }

    /// <summary>
    /// Sets the captured state directly.
    /// </summary>
    public void SetCaptured(bool captured)
    {
        if (IsCaptured == captured)
        {
            return;
        }

        IsCaptured = captured;

        if (IsCaptured)
        {
            _moveInput = Vector2.zero;
            _sprintHeld = false;
            _crouchRequested = false;
            IsMoving = false;
            IsSprinting = false;
            MoveDirection = Vector3.zero;
            _currentPlanarVelocity = Vector3.zero;
            CurrentSpeed = 0f;
            NormalizedAnimationSpeed = 0f;

            if (HasHeadroomToStand && IsCrouching)
            {
                IsCrouching = false;
                OnCrouchStateChanged?.Invoke(false);
            }

            if (animationBridge != null)
            {
                animationBridge.TriggerCaptureState();
            }
        }
        else
        {
            if (animationBridge != null)
            {
                animationBridge.ReleaseCaptureState();
            }
        }

        OnCaptureStateChanged?.Invoke(IsCaptured);
    }

    /// <summary>
    /// Triggers the one-shot Hands Forward Gesture animation and returns to the active locomotion state.
    /// Ignored if the player is currently captured.
    /// </summary>
    public void TriggerHandsForwardGesture()
    {
        if (IsCaptured)
        {
            return;
        }

        if (!allowMovementDuringGesture)
        {
            _gestureLockTimer = gestureMovementLockDuration;
        }

        if (animationBridge != null)
        {
            animationBridge.TriggerHandsForwardGesture();
        }

        OnHandsForwardGestureTriggered?.Invoke();
    }

    /// <summary>
    /// Safely teleports the player to a target position and rotation without CharacterController collision interference.
    /// </summary>
    public void Teleport(Vector3 targetPosition, Quaternion targetRotation)
    {
        bool wasEnabled = _characterController != null && _characterController.enabled;
        if (wasEnabled)
        {
            _characterController.enabled = false;
        }

        transform.SetPositionAndRotation(targetPosition, targetRotation);
        _currentPlanarVelocity = Vector3.zero;
        _verticalVelocity = groundedStickVelocity;
        CurrentSpeed = 0f;

        if (wasEnabled)
        {
            _characterController.enabled = true;
        }
    }

    #endregion

    #region Editor Gizmos

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = IsGrounded ? new Color(0.1f, 0.9f, 0.2f, 0.5f) : new Color(0.95f, 0.2f, 0.2f, 0.5f);
        float radius = capsuleRadius * groundCheckRadiusScale;
        Vector3 spherePos = transform.position + Vector3.up * (radius - groundCheckDistance * 0.5f);
        Gizmos.DrawWireSphere(spherePos, radius);

        if (IsCrouching)
        {
            Gizmos.color = HasHeadroomToStand ? new Color(0.2f, 0.7f, 1f, 0.45f) : new Color(1f, 0.5f, 0f, 0.65f);
            Vector3 topCheck = transform.position + Vector3.up * (standingHeight + headroomClearanceBuffer - capsuleRadius);
            Gizmos.DrawWireSphere(topCheck, capsuleRadius * 0.92f);
        }
    }
#endif

    #endregion
}