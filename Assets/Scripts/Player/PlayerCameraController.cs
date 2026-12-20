using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Mouse-look camera with Third Person as the default view and V to toggle First Person.
/// Attach this component to the scene's Main Camera.
/// </summary>
[RequireComponent(typeof(Camera))]
public sealed class PlayerCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform target;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private Transform visualRoot;

    [Header("View mode")]
    [SerializeField] private bool startInThirdPerson = true;
    [SerializeField] private KeyCode toggleViewKey = KeyCode.V;
    [SerializeField, Min(1f)] private float thirdPersonDistance = 4.2f;
    [SerializeField, Min(0.1f)] private float thirdPersonFocusHeight = 1.35f;
    [SerializeField, Min(0.1f)] private float firstPersonFallbackHeight = 1.6f;

    [Header("Mouse look")]
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 2.2f;
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField] private bool lockCursorOnClick = true;

    [Header("Camera collision")]
    [SerializeField] private bool avoidObstacles = true;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField, Min(0.05f)] private float cameraCollisionRadius = 0.25f;
    [SerializeField, Min(0.2f)] private float minCameraDistance = 0.8f;
    [SerializeField, Min(0.5f)] private float cameraReturnSpeed = 6f;

    [Tooltip("Scene objects with no colliders (trees) that should still push the camera in. " +
             "Their shapes are copied into a separate physics world that only this camera queries, " +
             "so they never block the player, guard vision or noise.")]
    [SerializeField] private string[] cameraOnlyOccluderNames = { "tree" };

    private PhysicsScene occluderPhysics;
    private bool hasOccluderPhysics;
    private float currentDistance = float.MaxValue;
    private float yaw;
    private float pitch = 12f;
    private bool isFirstPerson;
    private Renderer[] visualRenderers;
    private bool[] originalRendererStates;

    public bool IsFirstPerson => isFirstPerson;
    public Transform Target => target;

    private void Awake()
    {
        if (target != null && playerMovement == null)
            playerMovement = target.GetComponent<PlayerMovement>();

        if (visualRoot != null)
        {
            visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            originalRendererStates = new bool[visualRenderers.Length];
            for (int i = 0; i < visualRenderers.Length; i++)
                originalRendererStates[i] = visualRenderers[i] != null && visualRenderers[i].enabled;
        }

        if (target != null)
            yaw = target.eulerAngles.y;

        isFirstPerson = !startInThirdPerson;
        ApplyVisualVisibility();

        if (playerMovement != null)
            playerMovement.SetCameraTransform(transform);
    }

    private void Start()
    {
        if (avoidObstacles)
            BuildCameraOnlyOccluders();
    }

    // Copies the meshes of collider-less scenery (the tree rows) into a private physics
    // scene. Gameplay physics never sees them; only the camera's sphere cast does.
    private void BuildCameraOnlyOccluders()
    {
        if (cameraOnlyOccluderNames == null || cameraOnlyOccluderNames.Length == 0) return;

        UnityEngine.SceneManagement.Scene proxyScene = default;
        foreach (string rootName in cameraOnlyOccluderNames)
        {
            if (string.IsNullOrEmpty(rootName)) continue;
            GameObject root = GameObject.Find(rootName);
            if (root == null) continue;

            foreach (Renderer source in root.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh = null;
                if (source is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh, true);
                }
                else if (source is MeshRenderer)
                {
                    MeshFilter filter = source.GetComponent<MeshFilter>();
                    if (filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                        mesh = filter.sharedMesh;
                }
                if (mesh == null || mesh.vertexCount == 0) continue;

                if (!proxyScene.IsValid())
                {
                    proxyScene = UnityEngine.SceneManagement.SceneManager.CreateScene(
                        "CameraOccluders_" + GetInstanceID(),
                        new UnityEngine.SceneManagement.CreateSceneParameters(
                            UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
                }

                GameObject proxy = new GameObject(source.name + "_CameraOccluder");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(proxy, proxyScene);
                Transform t = source.transform;
                proxy.transform.SetPositionAndRotation(t.position, t.rotation);
                // A baked skinned mesh already includes scale; a plain mesh does not.
                proxy.transform.localScale = source is SkinnedMeshRenderer ? Vector3.one : t.lossyScale;
                proxy.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        if (proxyScene.IsValid())
        {
            occluderPhysics = proxyScene.GetPhysicsScene();
            hasOccluderPhysics = true;
        }
    }

    private void Update()
    {
        if (target == null) return;

        // Keep the cursor free when clicking a UI control such as the Day / Night button.
        bool pointerOverUI = EventSystem.current != null &&
                             EventSystem.current.IsPointerOverGameObject();
        if (lockCursorOnClick && Input.GetMouseButtonDown(0) && !pointerOverUI)
            SetCursorLocked(true);

        if (Input.GetKeyDown(KeyCode.Escape))
            SetCursorLocked(false);

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        if (Input.GetKeyDown(toggleViewKey))
        {
            isFirstPerson = !isFirstPerson;
            ApplyVisualVisibility();
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Quaternion lookRotation = Quaternion.Euler(pitch, yaw, 0f);

        if (isFirstPerson)
        {
            float eyeHeight = playerMovement != null ? playerMovement.EyeHeight : firstPersonFallbackHeight;
            transform.position = target.position + Vector3.up * eyeHeight;
            transform.rotation = lookRotation;
        }
        else
        {
            float focusHeight = playerMovement != null
                ? Mathf.Min(thirdPersonFocusHeight, playerMovement.EyeHeight * 0.85f)
                : thirdPersonFocusHeight;

            Vector3 focusPoint = target.position + Vector3.up * focusHeight;
            Vector3 back = lookRotation * Vector3.back;
            float distance = thirdPersonDistance;

            // Pull the camera in front of walls, trees and props so the player stays visible.
            if (avoidObstacles)
            {
                if (Physics.SphereCast(focusPoint, cameraCollisionRadius, back, out RaycastHit hit,
                        thirdPersonDistance, obstacleMask, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(target))
                {
                    distance = Mathf.Max(minCameraDistance, hit.distance - cameraCollisionRadius);
                }

                if (hasOccluderPhysics &&
                    occluderPhysics.SphereCast(focusPoint, cameraCollisionRadius, back, out RaycastHit leafHit,
                        distance, ~0, QueryTriggerInteraction.Ignore))
                {
                    distance = Mathf.Max(minCameraDistance, leafHit.distance - cameraCollisionRadius);
                }
            }

            // Ease back out smoothly, but snap in at once so the camera never clips through.
            currentDistance = distance < currentDistance
                ? distance
                : Mathf.MoveTowards(currentDistance, distance, cameraReturnSpeed * Time.deltaTime);

            transform.position = focusPoint + back * currentDistance;
            transform.rotation = lookRotation;
        }
    }

    private void ApplyVisualVisibility()
    {
        if (visualRenderers == null) return;

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            if (visualRenderers[i] == null) continue;
            visualRenderers[i].enabled = isFirstPerson ? false : originalRendererStates[i];
        }
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void OnDisable()
    {
        SetCursorLocked(false);
        if (visualRenderers != null && originalRendererStates != null)
        {
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null)
                    visualRenderers[i].enabled = originalRendererStates[i];
            }
        }
    }
}
