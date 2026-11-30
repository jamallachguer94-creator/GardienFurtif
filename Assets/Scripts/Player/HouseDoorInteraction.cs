using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A fixed interaction zone for one original imported building door.
/// The referenced door rotates around its authored pivot; this zone never moves.
/// Only the nearest door in range responds to E.
/// </summary>
[DisallowMultipleComponent]
public sealed class HouseDoorInteraction : MonoBehaviour
{
    [Header("Door Target")]
    [SerializeField] private Transform doorTransform;
    [SerializeField] private Rigidbody doorBody;
    [SerializeField] private float signedOpeningAngle = 90f;
    [SerializeField, Min(10f)] private float rotationSpeed = 180f;

    private static readonly HashSet<HouseDoorInteraction> ActiveZones =
        new HashSet<HouseDoorInteraction>();

    private readonly HashSet<Collider> playersInRange = new HashSet<Collider>();
    private Quaternion closedRotation;
    private Quaternion openRotation;
    private bool isOpen;

    public bool IsOpen => isOpen;

    /// <summary>Called by the editor setup after the original pivot is verified.</summary>
    public void Configure(Transform target, Rigidbody body, float openingAngle, float speed)
    {
        doorTransform = target;
        doorBody = body;
        signedOpeningAngle = openingAngle;
        rotationSpeed = Mathf.Max(10f, speed);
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
        openRotation = closedRotation * Quaternion.AngleAxis(signedOpeningAngle, Vector3.up);
        isOpen = false;
    }

    private void Update()
    {
        // Resolve a single nearest door so adjacent interaction zones cannot
        // open several doors from one key press.
        if (playersInRange.Count == 0 || !Input.GetKeyDown(KeyCode.E))
            return;

        HouseDoorInteraction nearest = FindNearestAvailableDoor();
        if (nearest == this)
            isOpen = !isOpen;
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

                Vector3 playerPosition = GetPlayerPosition(playerCollider);
                float distance = (zone.transform.position - playerPosition).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    nearest = zone;
                }
            }
        }

        return nearest;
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
        if (IsPlayer(other))
            playersInRange.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other != null)
            playersInRange.Remove(other);
    }

    private void OnDisable()
    {
        ActiveZones.Remove(this);
        playersInRange.Clear();
    }

    private void OnDestroy()
    {
        ActiveZones.Remove(this);
    }

    private static bool IsPlayer(Collider other)
    {
        if (other == null)
            return false;

        if (other.CompareTag("Player"))
            return true;

        CharacterController characterController = other.GetComponentInParent<CharacterController>();
        if (characterController != null && characterController.CompareTag("Player"))
            return true;

        Transform root = other.transform.root;
        return root != null && root.CompareTag("Player");
    }
}
