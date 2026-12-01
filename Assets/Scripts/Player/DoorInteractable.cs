using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// A physical hinged door that can be opened and closed with the mission interaction key.
/// The root collider is a proximity trigger; the child leaf collider blocks the doorway.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(Rigidbody))]
public sealed class DoorInteractable : MonoBehaviour, IGuardOperableDoor
{
    [Header("Door")]
    [SerializeField] private Transform doorPivot;
    [SerializeField, Range(45f, 140f)] private float openingAngle = 90f;
    [SerializeField, Min(30f)] private float openSpeed = 180f;
    [SerializeField] private bool startsOpen;
    [SerializeField] private string displayName = "Door";

    [Header("Interaction")]
    [SerializeField] private float interactionDistancePadding = 1f;

    private BoxCollider interactionTrigger;
    private Rigidbody triggerBody;
    private MissionManager mission;
    private Quaternion closedLocalRotation;
    private bool playerInRange;
    private bool isOpen;

    public bool IsOpen => isOpen;

    private string InteractionPrompt =>
        $"Press {GetInteractionKeyName()} to {(isOpen ? "close" : "open")} {displayName}";

    /// <summary>Called by the office builders to create the hinge and interaction zone.</summary>
    public void Configure(
        Transform pivot,
        float doorWidth,
        float doorHeight,
        float signedOpeningAngle,
        string doorDisplayName,
        bool horizontalOpening)
    {
        doorPivot = pivot;
        openingAngle = Mathf.Clamp(signedOpeningAngle, -140f, 140f);
        displayName = string.IsNullOrWhiteSpace(doorDisplayName) ? "Door" : doorDisplayName;

        interactionTrigger = GetComponent<BoxCollider>();
        interactionTrigger.isTrigger = true;
        interactionTrigger.center = new Vector3(0f, doorHeight * 0.5f, 0f);
        interactionTrigger.size = horizontalOpening
            ? new Vector3(doorWidth + interactionDistancePadding, doorHeight, 2f)
            : new Vector3(2f, doorHeight, doorWidth + interactionDistancePadding);

        triggerBody = GetComponent<Rigidbody>();
        triggerBody.isKinematic = true;
        triggerBody.useGravity = false;
        triggerBody.interpolation = RigidbodyInterpolation.Interpolate;
        triggerBody.collisionDetectionMode = CollisionDetectionMode.Discrete;

        if (doorPivot != null)
        {
            closedLocalRotation = doorPivot.localRotation;
            isOpen = startsOpen;
            ApplyTargetRotationImmediately();
        }
    }

    private void Awake()
    {
        interactionTrigger = GetComponent<BoxCollider>();
        interactionTrigger.isTrigger = true;

        triggerBody = GetComponent<Rigidbody>();
        triggerBody.isKinematic = true;
        triggerBody.useGravity = false;

        if (doorPivot == null)
        {
            Transform foundPivot = transform.Find("Hinge");
            if (foundPivot != null) doorPivot = foundPivot;
        }

        if (doorPivot != null)
        {
            closedLocalRotation = doorPivot.localRotation;
            isOpen = startsOpen;
            ApplyTargetRotationImmediately();
        }

        ResolveMission();
    }

    private void Update()
    {
        if (doorPivot != null)
        {
            Quaternion targetRotation = isOpen
                ? closedLocalRotation * Quaternion.Euler(0f, openingAngle, 0f)
                : closedLocalRotation;

            doorPivot.localRotation = Quaternion.RotateTowards(
                doorPivot.localRotation,
                targetRotation,
                openSpeed * Time.deltaTime);
        }

        if (!playerInRange || !WasInteractPressed())
            return;

        ResolveMission();

        if (mission != null)
        {
            if (mission.MissionCompleted || mission.MissionFailed)
                return;

            // Keeps the existing E-key interaction system deterministic when loot is nearby.
            if (!mission.IsPrimaryActiveInteractable(this))
                return;
        }

        SetOpen(!isOpen);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayerCollider(other))
            return;

        playerInRange = true;
        ResolveMission();
        RefreshInteractionRegistration();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayerCollider(other))
            return;

        playerInRange = false;
        ResolveMission();
        if (mission != null)
            mission.UnregisterInteractable(this);
    }

    private void OnDisable()
    {
        playerInRange = false;
        if (mission != null)
            mission.UnregisterInteractable(this);
    }

    private void OnDestroy()
    {
        if (mission != null)
            mission.UnregisterInteractable(this);
    }

    public void SetOpen(bool open)
    {
        if (isOpen == open)
            return;

        isOpen = open;
        RefreshInteractionRegistration();
    }

    public void Toggle()
    {
        SetOpen(!isOpen);
    }

    private void ApplyTargetRotationImmediately()
    {
        if (doorPivot == null)
            return;

        doorPivot.localRotation = isOpen
            ? closedLocalRotation * Quaternion.Euler(0f, openingAngle, 0f)
            : closedLocalRotation;
    }

    private void RefreshInteractionRegistration()
    {
        if (!playerInRange)
            return;

        ResolveMission();
        if (mission == null)
            return;

        mission.RegisterInteractable(
            this,
            transform,
            InteractionPrompt,
            MissionIconFactory.GetIcon(MissionIconFactory.IconKind.ExitDoor),
            displayName);
    }

    private void ResolveMission()
    {
        if (mission == null)
            mission = MissionManager.Instance != null
                ? MissionManager.Instance
                : FindFirstObjectByType<MissionManager>();
    }

    private bool IsPlayerCollider(Collider other)
    {
        if (other == null)
            return false;

        ResolveMission();
        if (mission != null && mission.IsPlayer(other))
            return true;

        Transform candidate = other.transform;
        CharacterController controller = other.GetComponentInParent<CharacterController>();
        if (controller != null)
            candidate = controller.transform;

        try
        {
            return candidate.CompareTag("Player");
        }
        catch (UnityException)
        {
            return false;
        }
    }

    private bool WasInteractPressed()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(mission != null ? mission.interactKey : KeyCode.E);
#elif ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.eKey.wasPressedThisFrame;
#else
        return false;
#endif
    }

    private string GetInteractionKeyName()
    {
        return mission != null ? mission.interactKey.ToString() : KeyCode.E.ToString();
    }

    /// <summary>World-space hinge position used by the guard door adapter.</summary>
    public Vector3 GuardDoorWorldPosition => doorPivot != null ? doorPivot.position : transform.position;

    /// <summary>Allows a guard to open or close this door without simulating player input.</summary>
    public void SetOpenFromGuard(bool open, Vector3 approachPosition)
    {
        SetOpen(open);
    }
}
