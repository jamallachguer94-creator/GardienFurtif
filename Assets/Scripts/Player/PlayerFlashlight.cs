using UnityEngine;

/// <summary>
/// A runtime player flashlight. In third-person it follows the humanoid right hand;
/// in first-person it moves beside the camera so the torch remains visible.
/// Toggle with F. The beam follows the active camera direction.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerFlashlight : MonoBehaviour
{
    [Header("Player References")]
    public PlayerCameraController cameraController;
    public Transform playerRoot;
    public KeyCode toggleKey = KeyCode.F;

    [Header("Flashlight Settings")]
    public bool startOn = false;
    [Min(2f)] public float range = 20f;
    [Range(15f, 90f)] public float spotAngle = 48f;
    [Min(0.1f)] public float lightIntensity = 5f;
    public Color lightColor = new Color(1f, 0.88f, 0.68f, 1f);

    [Header("Position")]
    public Vector3 rightHandOffset = new Vector3(0.055f, 0.015f, 0.09f);
    public Vector3 firstPersonCameraOffset = new Vector3(0.32f, -0.27f, 0.58f);

    private GameObject flashlightRoot;
    private Light beam;
    private Transform rightHand;
    private Renderer[] flashlightRenderers;
    private Material bodyMaterial;
    private Material lensMaterial;
    private bool isOn;
    private bool currentlyFirstPerson;
    private bool warnedNoRightHand;

    public bool IsOn => isOn;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        ResolveReferences();
        BuildFlashlightModel();
        isOn = startOn;
        ApplyLightState();
        SyncViewParent(true);
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
            Toggle();
    }

    private void LateUpdate()
    {
        if (cameraController == null || flashlightRoot == null)
            ResolveReferences();

        if (flashlightRoot == null)
            return;

        SyncViewParent(false);
        AimFlashlight();
    }

    public void Initialize(PlayerCameraController controller)
    {
        cameraController = controller;
        playerRoot = controller != null ? controller.Target : null;
    }

    public void Toggle()
    {
        SetOn(!isOn);
    }

    public void SetOn(bool value)
    {
        isOn = value;
        ApplyLightState();
    }

    private void ResolveReferences()
    {
        if (cameraController == null)
            cameraController = GetComponent<PlayerCameraController>();

        if (cameraController == null)
            cameraController = FindFirstObjectByType<PlayerCameraController>();

        if (cameraController != null && playerRoot == null)
            playerRoot = cameraController.Target;

        if (playerRoot == null && cameraController != null)
            playerRoot = cameraController.Target;

        if (rightHand == null && playerRoot != null)
        {
            Animator[] animators = playerRoot.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
            {
                Animator animator = animators[i];
                if (animator == null || !animator.isHuman) continue;

                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (rightHand != null)
                    break;
            }

            if (rightHand == null && !warnedNoRightHand)
            {
                Debug.LogWarning("[PlayerFlashlight] No humanoid RightHand bone was found. " +
                                 "The flashlight will use a safe position beside the player instead.", this);
                warnedNoRightHand = true;
            }
        }
    }

    private void BuildFlashlightModel()
    {
        if (flashlightRoot != null)
            return;

        flashlightRoot = new GameObject("Player_Flashlight");
        flashlightRoot.transform.SetParent(transform, false);

        bodyMaterial = CreateMaterial("Flashlight_Body", new Color(0.055f, 0.065f, 0.075f), 0.55f, 0.42f);
        lensMaterial = CreateMaterial("Flashlight_Lens", new Color(1f, 0.78f, 0.42f), 0.05f, 0.72f);
        EnableEmission(lensMaterial, new Color(1f, 0.52f, 0.16f) * 1.8f);

        CreatePart("Flashlight_Handle", PrimitiveType.Cylinder,
            new Vector3(0f, 0f, -0.015f),
            new Vector3(0.045f, 0.13f, 0.045f),
            Quaternion.Euler(90f, 0f, 0f),
            bodyMaterial);

        CreatePart("Flashlight_Head", PrimitiveType.Cylinder,
            new Vector3(0f, 0f, 0.115f),
            new Vector3(0.07f, 0.045f, 0.07f),
            Quaternion.Euler(90f, 0f, 0f),
            bodyMaterial);

        CreatePart("Flashlight_Lens", PrimitiveType.Cylinder,
            new Vector3(0f, 0f, 0.164f),
            new Vector3(0.054f, 0.008f, 0.054f),
            Quaternion.Euler(90f, 0f, 0f),
            lensMaterial);

        CreatePart("Flashlight_EndCap", PrimitiveType.Cylinder,
            new Vector3(0f, 0f, -0.15f),
            new Vector3(0.046f, 0.012f, 0.046f),
            Quaternion.Euler(90f, 0f, 0f),
            bodyMaterial);

        GameObject beamObject = new GameObject("Flashlight_SpotBeam");
        beamObject.transform.SetParent(flashlightRoot.transform, false);
        beamObject.transform.localPosition = new Vector3(0f, 0f, 0.18f);
        beamObject.transform.localRotation = Quaternion.identity;

        beam = beamObject.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.range = range;
        beam.spotAngle = spotAngle;
        beam.innerSpotAngle = spotAngle * 0.55f;
        beam.intensity = lightIntensity;
        beam.color = lightColor;
        beam.shadows = LightShadows.None;
        beam.renderMode = LightRenderMode.Auto;

        flashlightRenderers = flashlightRoot.GetComponentsInChildren<Renderer>(true);
        ApplyLightState();
    }

    private void CreatePart(
        string partName,
        PrimitiveType primitive,
        Vector3 localPosition,
        Vector3 localScale,
        Quaternion localRotation,
        Material material)
    {
        GameObject part = GameObject.CreatePrimitive(primitive);
        part.name = partName;
        part.transform.SetParent(flashlightRoot.transform, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.transform.localRotation = localRotation;

        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);

        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = material;
    }

    private void SyncViewParent(bool force)
    {
        if (cameraController == null || flashlightRoot == null)
            return;

        bool firstPerson = cameraController.IsFirstPerson;
        if (!force && firstPerson == currentlyFirstPerson)
            return;

        currentlyFirstPerson = firstPerson;

        if (firstPerson)
        {
            flashlightRoot.transform.SetParent(cameraController.transform, false);
            flashlightRoot.transform.localPosition = firstPersonCameraOffset;
            flashlightRoot.transform.localRotation = Quaternion.identity;
        }
        else
        {
            if (rightHand == null)
                ResolveReferences();

            if (rightHand != null)
            {
                flashlightRoot.transform.SetParent(rightHand, false);
                flashlightRoot.transform.localPosition = rightHandOffset;
                flashlightRoot.transform.localRotation = Quaternion.identity;
            }
            else if (playerRoot != null)
            {
                flashlightRoot.transform.SetParent(playerRoot, false);
                flashlightRoot.transform.localPosition = new Vector3(0.34f, 1.28f, 0.18f);
                flashlightRoot.transform.localRotation = Quaternion.identity;
            }
        }

        if (flashlightRenderers != null)
        {
            for (int i = 0; i < flashlightRenderers.Length; i++)
            {
                if (flashlightRenderers[i] != null)
                    flashlightRenderers[i].enabled = isOn || firstPerson;
            }
        }
    }

    private void AimFlashlight()
    {
        if (cameraController == null)
            return;

        // The hand position is animated, while the light direction follows the view.
        flashlightRoot.transform.rotation = cameraController.transform.rotation;
        if (beam != null)
        {
            beam.range = range;
            beam.spotAngle = spotAngle;
            beam.innerSpotAngle = spotAngle * 0.55f;
            beam.intensity = lightIntensity;
            beam.color = lightColor;
        }
    }

    private void ApplyLightState()
    {
        if (beam != null)
            beam.enabled = isOn;

        if (flashlightRenderers != null)
        {
            for (int i = 0; i < flashlightRenderers.Length; i++)
            {
                if (flashlightRenderers[i] != null)
                    flashlightRenderers[i].enabled = isOn || currentlyFirstPerson;
            }
        }
    }

    private static Material CreateMaterial(string materialName, Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("HDRP/Lit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        Material material = new Material(shader);
        material.name = materialName;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    private static void EnableEmission(Material material, Color emission)
    {
        if (material == null) return;
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }
    }

    private void OnDestroy()
    {
        if (bodyMaterial != null)
        {
            if (Application.isPlaying) Destroy(bodyMaterial);
            else DestroyImmediate(bodyMaterial);
        }

        if (lensMaterial != null)
        {
            if (Application.isPlaying) Destroy(lensMaterial);
            else DestroyImmediate(lensMaterial);
        }
    }
}
