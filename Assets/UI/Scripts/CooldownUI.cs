using UnityEngine;
using UnityEngine.UI;

public class CooldownUI : MonoBehaviour
{
    [Header("Echolocation")]
    [Tooltip("The Image component of the echolocation icon.")]
    public Image echolocationIcon;
    [Tooltip("Optional: a radial fill image placed on top (set Image Type to Filled, Fill Method to Radial 360).")]
    public Image echolocationFill;

    [Header("Push")]
    [Tooltip("The Image component of the push icon.")]
    public Image pushIcon;
    [Tooltip("Optional: a radial fill image placed on top (set Image Type to Filled, Fill Method to Radial 360).")]
    public Image pushFill;

    [Header("Visual Settings")]
    [Tooltip("Alpha of the icon while on cooldown (0 = invisible, 1 = fully visible).")]
    [Range(0f, 1f)]
    public float cooldownAlpha = 0.35f;
    [Tooltip("Alpha of the icon when ready.")]
    [Range(0f, 1f)]
    public float readyAlpha = 1f;
    [Tooltip("If true, the fill image sweeps around the icon during cooldown. Requires the fill Image to be set to Filled / Radial 360.")]
    public bool useRadialFill = true;
    [Tooltip("How quickly the icon fades back to full visibility. Higher = faster fade.")]
    public float fadeSpeed = 6f;

    private PlayerController player;

    // Cached cooldown state
    private float echoCooldownDuration = 3f;
    private float echoCooldownEndTime = 0f;

    private float pushCooldownDuration = 3f;
    private float pushCooldownEndTime = 0f;

    private float echoCurrentAlpha = 1f;
    private float pushCurrentAlpha = 1f;

    public static CooldownUI instance;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        // Find the local player. If you already have a reference, assign it here instead.
        player = FindObjectOfType<PlayerController>();

        if (player != null)
        {
            // Pull cooldown values from the player script so they stay in sync.
            echoCooldownDuration = player.cooldown;
            pushCooldownDuration = player.pushCooldown;

            // Initialize ready state.
            SetReady(echolocationIcon, echolocationFill);
            SetReady(pushIcon, pushFill);
        }
        else
        {
            Debug.LogWarning("[CooldownUI] No PlayerController found in scene.");
        }
    }

    void Update()
    {
        if (player == null)
            return;

        // Refresh durations in case they are changed at runtime.
        echoCooldownDuration = player.cooldown;
        pushCooldownDuration = player.pushCooldown;

        // ---------------- Echolocation ----------------
        // The player uses `nextScan` internally, but it's private.
        // We approximate by watching when the player triggers a scan.
        // To be exact, we hook into input the same way the player does.
        HandleCooldown(
            ref echoCurrentAlpha,
            echolocationIcon,
            echolocationFill,
            echoCooldownEndTime,
            echoCooldownDuration,
            "Echolocation"
        );

        // ---------------- Push ----------------
        HandleCooldown(
            ref pushCurrentAlpha,
            pushIcon,
            pushFill,
            pushCooldownEndTime,
            pushCooldownDuration,
            "Push"
        );
    }

    void HandleCooldown(
        ref float currentAlpha,
        Image icon,
        Image fill,
        float cooldownEndTime,
        float cooldownDuration,
        string actionName)
    {
        if (icon == null) return;

        float remaining = cooldownEndTime - Time.time;
        bool onCooldown = remaining > 0f;

        if (onCooldown)
        {
            // Progress: 0 at start of cooldown, 1 when cooldown finishes.
            float progress = 1f - Mathf.Clamp01(remaining / cooldownDuration);

            // --- Cycle visual (radial fill sweep) ---
            if (useRadialFill && fill != null)
            {
                fill.enabled = true;
                fill.fillAmount = progress;
            }
            else if (fill != null)
            {
                fill.enabled = false;
            }

            // Icon is slightly invisible while cooling down.
            currentAlpha = Mathf.MoveTowards(
                currentAlpha,
                cooldownAlpha,
                fadeSpeed * Time.deltaTime
            );
        }
        else
        {
            // Cooldown finished — icon becomes fully visible again.
            if (useRadialFill && fill != null)
            {
                fill.enabled = false;
                fill.fillAmount = 1f;
            }

            currentAlpha = Mathf.MoveTowards(
                currentAlpha,
                readyAlpha,
                fadeSpeed * Time.deltaTime
            );
        }

        // Apply alpha to the icon.
        Color c = icon.color;
        c.a = currentAlpha;
        icon.color = c;

        // Also fade the fill with the icon so it doesn't look jarring.
        if (fill != null && fill.enabled)
        {
            Color fc = fill.color;
            fc.a = currentAlpha;
            fill.color = fc;
        }
    }

    void SetReady(Image icon, Image fill)
    {
        if (icon != null)
        {
            Color c = icon.color;
            c.a = readyAlpha;
            icon.color = c;
        }

        if (fill != null)
        {
            fill.enabled = false;
            fill.fillAmount = 1f;
        }
    }

    // -------------------- Public hooks --------------------
    // Call these from PlayerController when an action is used,
    // or use the auto-detection below.

    public void TriggerEcholocationCooldown()
    {
        echoCooldownEndTime = Time.time + echoCooldownDuration;
        echoCurrentAlpha = cooldownAlpha;
        if (echolocationIcon != null)
        {
            Color c = echolocationIcon.color;
            c.a = cooldownAlpha;
            echolocationIcon.color = c;
        }
        if (echolocationFill != null)
        {
            echolocationFill.fillAmount = 0f;
            echolocationFill.enabled = useRadialFill;
        }
    }

    public void TriggerPushCooldown()
    {
        pushCooldownEndTime = Time.time + pushCooldownDuration;
        pushCurrentAlpha = cooldownAlpha;
        if (pushIcon != null)
        {
            Color c = pushIcon.color;
            c.a = cooldownAlpha;
            pushIcon.color = c;
        }
        if (pushFill != null)
        {
            pushFill.fillAmount = 0f;
            pushFill.enabled = useRadialFill;
        }
    }
}