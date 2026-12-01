using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A fixed interaction zone for one original imported building door.
/// The door is push-to-open: it swings away from the side from which the player approaches.
/// Only the nearest door in range responds to E.
/// </summary>
[DisallowMultipleComponent]
public sealed class HouseDoorInteraction : MonoBehaviour, IGuardOperableDoor
{
    [Header("Door Target")]
    [SerializeField] private Transform doorTransform;
    [SerializeField] private Rigidbody doorBody;
    [SerializeField] private float signedOpeningAngle = 90f;
    [SerializeField] private Vector3 localDoorNormal = Vector3.forward;
    [SerializeField, Min(10f)] private float rotationSpeed = 180f;

    private static readonly HashSet<HouseDoorInteraction> ActiveZones =
        new HashSet<HouseDoorInteraction>();

    private readonly HashSet<Collider> playersInRange = new HashSet<Collider>();
    private MissionManager mission;
    private Quaternion closedRotation;
    private Quaternion openRotation;
    private Vector3 worldDoorNormal;
    private bool isOpen;
    private GUIStyle fallbackPromptStyle;

    public bool IsOpen => isOpen;

    /// <summary>
    /// Called by the editor setup after the original pivot and door plane are verified.
    /// localNormal is the local axis perpendicular to the closed door leaf.
    /// </summary>
    public void Configure(
        Transform target,
        Rigidbody body,
        float openingAngle,
        float speed,
        Vector3 localNormal)
    {
        doorTransform = target;
        doorBody = body;
        signedOpeningAngle = Mathf.Clamp(openingAngle, -140f, 140f);
        rotationSpeed = Mathf.Max(10f, speed);
        localDoorNormal = localNormal.sqrMagnitude > 0.001f
            ? localNormal.normalized
            : Vector3.forward;
    }

    private void OnEnable()
    {
        ActiveZones.Add(this);
    }

    private void Awake()
    {
        if (doorTransform == null)
        {
            Debug.LogError("[HouseDoorInteraction] No door target assigned.", this);
            enabled = false;
            return;
        }

        if (doorBody == null)
            doorBody = doorTransform.GetComponent<Rigidbody>();

        closedRotation = doorTransform.rotation;
        worldDoorNormal = doorTransform.TransformDirection(localDoorNormal).normalized;
        isOpen = false;
    }

    private void Update()
    {
        // Poll the player's position as a fallback in case physics trigger callbacks
        // are missed by an imported model collider with invalid/negative scaling.
        RefreshPlayerProximity();

        // Read input in Update so short key presses are not missed by physics.
        // Resolve a single nearest door so overlapping zones cannot open together.
        if (playersInRange.Count == 0 || !Input.GetKeyDown(KeyCode.E))
            return;

        HouseDoorInteraction nearest = FindNearestAvailableDoor();
        if (nearest != this)
            return;

        ResolveMission();
        if (mission != null)
        {
            if (mission.MissionCompleted || mission.MissionFailed)
                return;

            if (!mission.IsPrimaryActiveInteractable(this))
                return;
        }

        if (isOpen)
        {
            isOpen = false;
            RefreshPromptRegistration();
            return;
        }

        // Determine which face of the closed door the player approached.
        Vector3 playerPosition = GetClosestPlayerPosition();
        float side = Vector3.Dot(playerPosition - transform.position, worldDoorNormal);
        float sideSign = side >= 0f ? 1f : -1f;

        // The setup tool authors signedOpeningAngle so a player on the positive-normal
        // side pushes the leaf toward the negative-normal side. Mirroring the sign
        // for the opposite face makes the door swing away from the player on both sides.
        float angleForThisApproach = signedOpeningAngle * sideSign;
        openRotation = Quaternion.AngleAxis(
            angleForThisApproach,
            Vector3.up) * closedRotation;

        isOpen = true;
        RefreshPromptRegistration();
    }

    private HouseDoorInteraction FindNearestAvailableDoor()
    {
        HouseDoorInteraction nearest = null;
        float bestDistance = float.PositiveInfinity;

        foreach (HouseDoorInteraction zone in ActiveZones)
        {
            if (zone == null || zone.doorTransform == null || zone.playersInRange.Count == 0)
                continue;

            foreach (Collider playerCollider in zone.playersInRange)
            {
                if (playerCollider == null)
                    continue;

                float distance = (zone.transform.position -
                                  GetPlayerPosition(playerCollider)).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    nearest = zone;
                }
            }
        }

        return nearest;
    }

    private Vector3 GetClosestPlayerPosition()
    {
        Vector3 closest = transform.position;
        float bestDistance = float.PositiveInfinity;

        foreach (Collider playerCollider in playersInRange)
        {
            if (playerCollider == null)
                continue;

            Vector3 position = GetPlayerPosition(playerCollider);
            float distance = (position - transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                closest = position;
            }
        }

        return closest;
    }

    private static Vector3 GetPlayerPosition(Collider playerCollider)
    {
        CharacterController controller = playerCollider.GetComponentInParent<CharacterController>();
        return controller != null ? controller.transform.position : playerCollider.transform.root.position;
    }

    private void FixedUpdate()
    {
        if (doorTransform == null)
            return;

        Quaternion targetRotation = isOpen ? openRotation : closedRotation;

        if (doorBody != null)
        {
            Quaternion nextRotation = Quaternion.RotateTowards(
                doorBody.rotation,
                targetRotation,
                rotationSpeed * Time.fixedDeltaTime);
            doorBody.MoveRotation(nextRotation);
        }
        else
        {
            doorTransform.rotation = Quaternion.RotateTowards(
                doorTransform.rotation,
                targetRotation,
                rotationSpeed * Time.fixedDeltaTime);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other))
            return;

        playersInRange.Add(other);
        RefreshPromptRegistration();
    }

    private void OnTriggerStay(Collider other)
    {
        if (!IsPlayer(other))
            return;

        if (playersInRange.Add(other))
            RefreshPromptRegistration();
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == null)
            return;

        playersInRange.Remove(other);
        if (playersInRange.Count == 0)
        {
            ResolveMission();
            if (mission != null)
                mission.UnregisterInteractable(this);
        }
        else
        {
            RefreshPromptRegistration();
        }
    }

    private void RefreshPlayerProximity()
    {
        ResolveMission();

        GameObject playerObject = mission != null ? mission.player : null;
        if (playerObject == null)
            playerObject = GameObject.Find("Ch32_Player");

        if (playerObject == null)
            return;

        CharacterController controller = playerObject.GetComponent<CharacterController>();
        if (controller == null)
            controller = playerObject.GetComponentInChildren<CharacterController>();

        Collider zoneCollider = GetComponent<Collider>();
        if (controller == null || zoneCollider == null || !zoneCollider.enabled)
            return;

        Vector3 playerPoint = controller.bounds.center;
        Vector3 closestPoint = zoneCollider.ClosestPoint(playerPoint);
        bool isInside = (closestPoint - playerPoint).sqrMagnitude <= 0.0001f;

        if (isInside)
        {
            if (playersInRange.Add(controller))
                RefreshPromptRegistration();
        }
        else if (playersInRange.Remove(controller) && playersInRange.Count == 0)
        {
            if (mission != null)
                mission.UnregisterInteractable(this);
        }
    }

    private void RefreshPromptRegistration()
    {
        if (playersInRange.Count == 0)
            return;

        ResolveMission();
        if (mission == null)
            return;

        if (mission.MissionCompleted || mission.MissionFailed)
        {
            mission.UnregisterInteractable(this);
            return;
        }

        string prompt = isOpen ? "PRESS E TO CLOSE" : "PRESS E TO OPEN";
        mission.RegisterInteractable(this, transform, prompt, null, "Door");
    }

    private void ResolveMission()
    {
        if (mission == null)
        {
            mission = MissionManager.Instance != null
                ? MissionManager.Instance
                : FindFirstObjectByType<MissionManager>();
        }
    }

    /// <summary>
    /// Standalone fallback prompt for scenes where MissionManager / MissionUI
    /// is not present or has no bound interaction-prompt widgets.
    /// </summary>
    private void OnGUI()
    {
        if (playersInRange.Count == 0 || FindNearestAvailableDoor() != this)
            return;

        ResolveMission();
        if (mission != null)
        {
            if (mission.MissionCompleted || mission.MissionFailed)
                return;

            if (mission.objectiveTracker != null &&
                mission.objectiveTracker.HasInteractionPromptUI)
                return;
        }

        if (fallbackPromptStyle == null)
        {
            fallbackPromptStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 30f), 22, 34),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            fallbackPromptStyle.normal.textColor = Color.white;
        }

        float width = Mathf.Min(760f, Screen.width - 40f);
        const float height = 82f;
        Rect promptRect = new Rect(
            (Screen.width - width) * 0.5f,
            Screen.height - height - 34f,
            width,
            height);

        GUI.color = new Color(0.02f, 0.04f, 0.07f, 0.94f);
        GUI.Box(promptRect, GUIContent.none);
        GUI.color = Color.white;

        string prompt = isOpen ? "PRESS E TO CLOSE" : "PRESS E TO OPEN";
        GUI.Label(
            new Rect(promptRect.x + 18f, promptRect.y + 8f, promptRect.width - 36f, promptRect.height - 16f),
            prompt,
            fallbackPromptStyle);

        GUI.color = Color.white;
    }

    private void OnDisable()
    {
        ActiveZones.Remove(this);
        if (mission != null)
            mission.UnregisterInteractable(this);
        playersInRange.Clear();
    }

    private void OnDestroy()
    {
        ActiveZones.Remove(this);
        if (mission != null)
            mission.UnregisterInteractable(this);
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null)
            return false;

        ResolveMission();
        if (mission != null && mission.IsPlayer(other))
            return true;

        CharacterController characterController = other.GetComponentInParent<CharacterController>();
        if (characterController != null)
            return true;

        if (other.CompareTag("Player"))
            return true;

        Transform root = other.transform.root;
        return root != null && root.CompareTag("Player");
    }

    /// <summary>World-space hinge position used by the guard door adapter.</summary>
    public Vector3 GuardDoorWorldPosition => doorTransform != null ? doorTransform.position : transform.position;

    /// <summary>Allows a guard to open or close this door without simulating player input.</summary>
    public void SetOpenFromGuard(bool open, Vector3 approachPosition)
    {
        if (doorTransform == null || isOpen == open)
            return;

        if (open)
        {
            float side = Vector3.Dot(approachPosition - transform.position, worldDoorNormal);
            float sideSign = side >= 0f ? 1f : -1f;
            openRotation = Quaternion.AngleAxis(signedOpeningAngle * sideSign, Vector3.up) * closedRotation;
        }

        isOpen = open;
        RefreshPromptRegistration();
    }
}
