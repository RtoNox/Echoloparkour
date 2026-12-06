using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class MenuClickHandler : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The Canvas GameObject to keep enabled at startup")]
    public GameObject canvas;

    [Tooltip("The root GameObject containing all your menu UI")]
    public GameObject menuUI;

    [Tooltip("The 'Click Anywhere' text element")]
    public GameObject clickAnywhereText;

    [Header("Timing")]
    [Tooltip("Delay before prompt appears at game start (no interaction)")]
    public float firstDelay = 3f;

    [Tooltip("Delay before prompt reappears after a click (no interaction)")]
    public float repeatDelay = 13f;

    private bool hasRevealedUI = false;
    private bool isPromptVisible = false;
    private float idleTimer = 0f;
    private bool isFirstPrompt = true;

    void Awake()
    {
        // Make sure the Canvas is enabled before anything else runs.
        // If no canvas is assigned, try to find one in the scene.
        if (canvas == null)
        {
            Canvas found = FindObjectOfType<Canvas>();
            if (found != null)
            {
                canvas = found.gameObject;
            }
        }

        if (canvas != null)
        {
            canvas.SetActive(true);

            Canvas canvasComp = canvas.GetComponent<Canvas>();
            if (canvasComp != null)
            {
                canvasComp.enabled = true;
            }
        }
        else
        {
            Debug.LogWarning("MenuClickHandler: No Canvas found or assigned. Canvas was not force-enabled.");
        }
    }

    void Start()
    {
        // Start dark: hide the menu UI and the prompt (but NOT the canvas)
        if (menuUI != null) menuUI.SetActive(false);
        if (clickAnywhereText != null) clickAnywhereText.SetActive(false);

        idleTimer = 0f;
    }

    void Update()
    {
        // Detect click (left mouse / touch)
        bool clickedThisFrame = Input.GetMouseButtonDown(0);

        // Ignore clicks on UI so buttons don't count as "click anywhere"
        if (clickedThisFrame && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            clickedThisFrame = false;
        }

        if (clickedThisFrame)
        {
            HandleClick();
        }

        // Count idle time only while prompt is hidden
        if (!isPromptVisible)
        {
            idleTimer += Time.deltaTime;

            float threshold = isFirstPrompt ? firstDelay : repeatDelay;
            if (idleTimer >= threshold)
            {
                ShowPrompt();
            }
        }
    }

    void HandleClick()
    {
        idleTimer = 0f;

        // Reveal the menu UI on the first click
        if (!hasRevealedUI)
        {
            hasRevealedUI = true;
            if (menuUI != null) menuUI.SetActive(true);
        }

        // Hide prompt if visible
        if (isPromptVisible)
        {
            HidePrompt();
        }

        // After the first interaction, subsequent prompts use the repeat delay
        isFirstPrompt = false;
    }

    void ShowPrompt()
    {
        isPromptVisible = true;
        if (clickAnywhereText != null) clickAnywhereText.SetActive(true);
    }

    void HidePrompt()
    {
        isPromptVisible = false;
        if (clickAnywhereText != null) clickAnywhereText.SetActive(false);
    }
}