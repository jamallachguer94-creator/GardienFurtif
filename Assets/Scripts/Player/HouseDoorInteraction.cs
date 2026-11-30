using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime interaction zone for an original imported house door.
/// The zone stays fixed while the referenced imported door rotates around its authored pivot.
/// </summary>
[DisallowMultipleComponent]
public sealed class HouseDoorInteraction : MonoBehaviour
{
    [Header("Door Target")]
    [SerializeField] private Transform doorTransform;
    [SerializeField] private Rigidbody doorBody;
    [SerializeField] private float signedOpeningAngle = 90f;
    [SerializeField, Min(10f)] private float rotationSpeed = 180f;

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
        // Read input in Update rather than OnTriggerStay so a short key press
        // cannot be missed between physics ticks.
        if (playersInRange.Count > 0 && Input.GetKeyDown(KeyCode.E))
            isOpen = !isOpen;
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
        playersInRange.Clear();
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
