using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Story dialogue panel for Gardien Furtif.
/// Displays the guide portrait at the lower-left, a wide speech box, and a Next arrow.
/// The opening briefing is English-only, text-only, and advances one line at a time.
/// </summary>
public class MissionGuideUI : MonoBehaviour
{
    [Header("Guide Character Visuals")]
    [SerializeField] private Sprite guidePortrait;
    [SerializeField] private string guideName = "MISSION CONTROL";

    [Header("Typewriter & Animation")]
    [SerializeField] private bool enableTypewriter = true;
    [SerializeField, Range(15f, 120f)] private float charactersPerSecond = 46f;
    [SerializeField] private float pulseDuration = 0.20f;
    [SerializeField, Min(1f)] private float eventMessageDuration = 4.5f;
    [SerializeField] private bool pauseGameDuringOpeningBriefing = true;

    [Header("UI References (Auto-built if unassigned)")]
    [SerializeField] private RectTransform panelRoot;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private Image portraitImage;
    [SerializeField] private TMP_Text speakerNameText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Image contextIconImage;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text nextButtonLabel;

    private Coroutine typewriterCoroutine;
    private Coroutine pulseCoroutine;
    private Coroutine autoHideCoroutine;
    private string lastMessageKey = string.Empty;

    private string[] activeDialogueLines;
    private string currentFullMessage = string.Empty;
    private int activeDialogueIndex;
    private bool dialogueSequenceActive;
    private bool isTyping;
    private Sprite runtimePortraitSprite;

    private float previousTimeScale = 1f;
    private CursorLockMode previousCursorLockState;
    private bool previousCursorVisible;

    public Sprite GuidePortrait
    {
        get
        {
            if (guidePortrait != null) return guidePortrait;

            Sprite resourcePortrait = Resources.Load<Sprite>("GuidePortrait");
            if (resourcePortrait != null)
                return resourcePortrait;

            // A regular Texture2D import is enough; no special Sprite importer setting is required.
            Texture2D portraitTexture = Resources.Load<Texture2D>("GuidePortrait");
            if (portraitTexture != null)
            {
                if (runtimePortraitSprite == null)
                {
                    runtimePortraitSprite = Sprite.Create(
                        portraitTexture,
                        new Rect(0f, 0f, portraitTexture.width, portraitTexture.height),
                        new Vector2(0.5f, 0.05f),
                        100f);
                    runtimePortraitSprite.name = "GuidePortrait_RuntimeSprite";
                }
                return runtimePortraitSprite;
            }

            return MissionIconFactory.GetIcon(MissionIconFactory.IconKind.GuidePortrait);
        }
        set
        {
            guidePortrait = value;
            if (portraitImage != null)
            {
                portraitImage.sprite = GuidePortrait;
                portraitImage.preserveAspect = true;
            }
        }
    }

    public bool IsDialogueSequenceActive => dialogueSequenceActive;

    private void Awake()
    {
        EnsureUIReferences();

        if (portraitImage != null)
        {
            portraitImage.sprite = GuidePortrait;
            portraitImage.preserveAspect = true;
        }

        // Older saved scenes store "▶", which the TMP font lacks (it shows as a box).
        if (nextButtonLabel != null && nextButtonLabel.text != ">")
            nextButtonLabel.text = ">";

        // Keep this component active so its typewriter and button callbacks continue running.
        SetPanelVisible(false, false);
    }

    private void Update()
    {
        if (!dialogueSequenceActive) return;

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null &&
            (keyboard.spaceKey.wasPressedThisFrame ||
             keyboard.enterKey.wasPressedThisFrame ||
             keyboard.numpadEnterKey.wasPressedThisFrame))
        {
            AdvanceDialogue();
        }
#else
        if (Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            AdvanceDialogue();
        }
#endif
    }

    private void OnDisable()
    {
        if (dialogueSequenceActive)
            FinishDialogueSequence();
    }

    public void BindUIElements(
        RectTransform root,
        CanvasGroup group,
        Image portrait,
        TMP_Text speaker,
        TMP_Text message,
        Image contextIcon)
    {
        BindUIElements(root, group, portrait, speaker, message, contextIcon, null, null);
    }

    public void BindUIElements(
        RectTransform root,
        CanvasGroup group,
        Image portrait,
        TMP_Text speaker,
        TMP_Text message,
        Image contextIcon,
        Button continueButton,
        TMP_Text continueButtonLabel)
    {
        panelRoot = root;
        panelCanvasGroup = group;
        portraitImage = portrait;
        speakerNameText = speaker;
        messageText = message;
        contextIconImage = contextIcon;
        nextButton = continueButton;
        nextButtonLabel = continueButtonLabel;

        if (portraitImage != null)
        {
            portraitImage.sprite = GuidePortrait;
            portraitImage.preserveAspect = true;
        }

        if (speakerNameText != null)
            speakerNameText.text = guideName;

        if (nextButton != null)
        {
            nextButton.onClick.RemoveListener(AdvanceDialogue);
            nextButton.onClick.AddListener(AdvanceDialogue);
            nextButton.gameObject.SetActive(false);
        }
    }

    private void EnsureUIReferences()
    {
        if (panelRoot == null)
            panelRoot = GetComponent<RectTransform>();
        if (panelCanvasGroup == null)
            panelCanvasGroup = GetComponent<CanvasGroup>();

        if (portraitImage != null && portraitImage.sprite == null)
            portraitImage.sprite = GuidePortrait;

        if (speakerNameText != null)
            speakerNameText.text = guideName;
    }

    /// <summary>
    /// Shows a short gameplay message (for pickups, blocked exits, success and failure).
    /// The opening story uses BeginDialogueSequence instead.
    /// </summary>
    public void ShowGuideMessage(string message, Sprite objectiveIcon = null, string deduplicationKey = null)
    {
        if (string.IsNullOrWhiteSpace(message) || dialogueSequenceActive) return;

        string key = string.IsNullOrEmpty(deduplicationKey) ? message : deduplicationKey;
        if (key == lastMessageKey)
            return;

        lastMessageKey = key;
        EnsureUIReferences();

        if (autoHideCoroutine != null)
        {
            StopCoroutine(autoHideCoroutine);
            autoHideCoroutine = null;
        }

        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
        }

        SetPanelVisible(true, false);

        if (portraitImage != null)
            portraitImage.sprite = GuidePortrait;

        if (speakerNameText != null)
            speakerNameText.text = guideName;

        if (nextButton != null)
            nextButton.gameObject.SetActive(false);

        if (contextIconImage != null)
        {
            contextIconImage.gameObject.SetActive(objectiveIcon != null);
            if (objectiveIcon != null)
                contextIconImage.sprite = objectiveIcon;
        }

        currentFullMessage = message;
        isTyping = false;

        if (enableTypewriter && isActiveAndEnabled && messageText != null)
            typewriterCoroutine = StartCoroutine(TypeMessageRoutine(message));
        else if (messageText != null)
            messageText.text = message;

        if (pulseCoroutine != null)
            StopCoroutine(pulseCoroutine);

        if (isActiveAndEnabled && panelRoot != null)
            pulseCoroutine = StartCoroutine(AnimateBubblePulseRoutine());

        if (isActiveAndEnabled)
            autoHideCoroutine = StartCoroutine(AutoHideRoutine(eventMessageDuration));
    }

    public void ShowMissionStartDialogue()
    {
        string[] openingLines =
        {
            "Listen carefully. The company director framed your brother for stealing confidential information. He is the reason your brother is in prison.",
            "We have information that the director is hiding evidence inside this house. If we recover it, we may be able to prove your brother's innocence.",
            "The main dossier is kept behind a locked door, and the house is heavily guarded. Stay out of sight and avoid making noise.",
            "First, search the house for the key. You will need it to reach the director's office.",
            "Once upstairs, secure the Open Book and the PC Case. Both are required for this mission.",
            "You can also collect the Projector and the Water Dispenser. These two items are optional, so do not risk getting caught for them.",
            "Secure the Open Book and the PC Case, then make your way to the exit.",
            "If a guard catches you, the mission will end. Stay alert. I will guide you from here. Good luck."
        };

        BeginDialogueSequence(openingLines);
    }

    public void BeginDialogueSequence(string[] lines)
    {
        if (lines == null || lines.Length == 0) return;

        EnsureUIReferences();

        if (typewriterCoroutine != null) StopCoroutine(typewriterCoroutine);
        if (pulseCoroutine != null) StopCoroutine(pulseCoroutine);
        if (autoHideCoroutine != null) StopCoroutine(autoHideCoroutine);

        activeDialogueLines = lines;
        activeDialogueIndex = 0;
        dialogueSequenceActive = true;
        isTyping = false;
        lastMessageKey = "OPENING_BRIEFING";

        previousTimeScale = Time.timeScale;
        previousCursorLockState = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        if (pauseGameDuringOpeningBriefing)
            Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SetPanelVisible(true, true);
        if (portraitImage != null)
            portraitImage.sprite = GuidePortrait;
        if (speakerNameText != null)
            speakerNameText.text = guideName;
        if (contextIconImage != null)
            contextIconImage.gameObject.SetActive(false);
        if (nextButton != null)
            nextButton.gameObject.SetActive(true);

        ShowCurrentDialogueLine();
    }

    public void AdvanceDialogue()
    {
        if (!dialogueSequenceActive) return;

        if (isTyping)
        {
            if (typewriterCoroutine != null)
            {
                StopCoroutine(typewriterCoroutine);
                typewriterCoroutine = null;
            }

            if (messageText != null)
                messageText.text = currentFullMessage;

            isTyping = false;
            return;
        }

        activeDialogueIndex++;
        if (activeDialogueLines == null || activeDialogueIndex >= activeDialogueLines.Length)
        {
            FinishDialogueSequence();
            return;
        }

        ShowCurrentDialogueLine();
    }

    private void ShowCurrentDialogueLine()
    {
        if (activeDialogueLines == null ||
            activeDialogueIndex < 0 ||
            activeDialogueIndex >= activeDialogueLines.Length)
            return;

        currentFullMessage = activeDialogueLines[activeDialogueIndex];

        if (typewriterCoroutine != null)
            StopCoroutine(typewriterCoroutine);

        if (enableTypewriter && isActiveAndEnabled && messageText != null)
            typewriterCoroutine = StartCoroutine(TypeMessageRoutine(currentFullMessage));
        else if (messageText != null)
        {
            messageText.text = currentFullMessage;
            isTyping = false;
        }

        if (pulseCoroutine != null)
            StopCoroutine(pulseCoroutine);

        if (isActiveAndEnabled && panelRoot != null)
            pulseCoroutine = StartCoroutine(AnimateBubblePulseRoutine());
    }

    private void FinishDialogueSequence()
    {
        dialogueSequenceActive = false;
        isTyping = false;
        activeDialogueLines = null;

        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
        }

        if (nextButton != null)
            nextButton.gameObject.SetActive(false);

        SetPanelVisible(false, false);

        if (pauseGameDuringOpeningBriefing)
            Time.timeScale = previousTimeScale;

        Cursor.lockState = previousCursorLockState;
        Cursor.visible = previousCursorVisible;
    }

    private void SetPanelVisible(bool visible, bool allowButtonInput)
    {
        if (panelRoot != null && !panelRoot.gameObject.activeSelf)
            panelRoot.gameObject.SetActive(true);

        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = visible ? 1f : 0f;
            panelCanvasGroup.interactable = visible && allowButtonInput;
            panelCanvasGroup.blocksRaycasts = visible && allowButtonInput;
        }
    }

    private IEnumerator TypeMessageRoutine(string fullText)
    {
        isTyping = true;
        messageText.text = string.Empty;
        float delay = 1f / Mathf.Max(10f, charactersPerSecond);

        for (int i = 0; i < fullText.Length; i++)
        {
            messageText.text = fullText.Substring(0, i + 1);
            yield return new WaitForSecondsRealtime(delay);
        }

        messageText.text = fullText;
        isTyping = false;
        typewriterCoroutine = null;
    }

    private IEnumerator AutoHideRoutine(float duration)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(1f, duration));

        if (!dialogueSequenceActive)
            SetPanelVisible(false, false);

        autoHideCoroutine = null;
    }

    private IEnumerator AnimateBubblePulseRoutine()
    {
        if (panelCanvasGroup != null)
            panelCanvasGroup.alpha = 1f;

        float elapsed = 0f;
        while (elapsed < pulseDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / pulseDuration);
            float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.025f;
            if (panelRoot != null)
                panelRoot.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }

        if (panelRoot != null)
            panelRoot.localScale = Vector3.one;
    }

    public void ShowNearDossierDialogue()
    {
        ShowGuideMessage(
            "The main evidence file should be close. Search carefully.",
            MissionIconFactory.GetIcon(MissionIconFactory.IconKind.Dossier),
            "NEAR_DOSSIER");
    }

    public void ShowDossierCollectedDialogue(bool exitReadyNow)
    {
        string text = exitReadyNow
            ? "Excellent! You secured the main file. Now find the exit!"
            : "Excellent! You secured the main file. Collect the required items before leaving!";

        ShowGuideMessage(
            text,
            MissionIconFactory.GetIcon(MissionIconFactory.IconKind.ExitDoor),
            "DOSSIER_COLLECTED");
    }

    public void ShowLootCollectedDialogue(LootCollectible item, bool allLootCollected, bool hasDossier)
    {
        if (item == null) return;

        if (allLootCollected)
        {
            ShowAllLootCollectedDialogue(hasDossier);
            return;
        }

        ShowGuideMessage(
            item.GuideCollectedMessage,
            item.Icon,
            $"LOOT_{item.LootId}");
    }

    public void ShowAllLootCollectedDialogue(bool hasDossier)
    {
        string msg = hasDossier
            ? "Excellent! All loot has been collected. Now get to the exit!"
            : "Excellent! All loot has been collected. Now secure the main file!";

        ShowGuideMessage(
            msg,
            MissionIconFactory.GetIcon(MissionIconFactory.IconKind.Checkmark),
            "ALL_LOOT_COLLECTED");
    }

    public void ShowExitBlockedDialogue(string reason)
    {
        ShowGuideMessage(
            reason,
            MissionIconFactory.GetIcon(MissionIconFactory.IconKind.Lock),
            $"EXIT_BLOCKED_{reason}");
    }

    public void ShowMissionCompletedDialogue()
    {
        ShowGuideMessage(
            "Perfect job! Mission completed!",
            MissionIconFactory.GetIcon(MissionIconFactory.IconKind.Checkmark),
            "MISSION_COMPLETED");
    }

    public void ShowMissionFailedDialogue(string reason)
    {
        ShowGuideMessage(
            $"Mission failed! {reason}",
            MissionIconFactory.GetIcon(MissionIconFactory.IconKind.Lock),
            "MISSION_FAILED");
    }
}
