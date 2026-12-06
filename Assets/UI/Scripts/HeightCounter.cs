using UnityEngine;
using Unity.Netcode;
using UnityEngine.UI;

public class HeightUIManager : MonoBehaviour
{
    [Header("UI")]
    [Tooltip("Your existing height TMP_Text. Lives on a Screen Space canvas.")]
    public Text heightText;

    [Header("Settings")]
    [Tooltip("Y position treated as 0m. Set to your starting floor Y.")]
    public float groundLevelY = 0f;
    [Tooltip("Update interval in seconds.")]
    public float updateInterval = 0.1f;
    [Tooltip("Format string. {0} = current height.")]
    public string format = "{0:F1} m";

    private NetworkObject localPlayer;
    private float updateTimer;

    void Update()
    {
        // 1. Find the local player if we don't have one yet
        if (localPlayer == null)
        {
            TryAcquireLocalPlayer();
            return; // wait for player to spawn
        }

        // 2. Only proceed if the player is still valid
        if (!localPlayer.IsSpawned)
        {
            localPlayer = null;
            return;
        }

        // 3. Throttled UI update
        updateTimer -= Time.deltaTime;
        if (updateTimer > 0f) return;
        updateTimer = updateInterval;

        float height = Mathf.Max(0f, localPlayer.transform.position.y - groundLevelY);
        heightText.text = string.Format(format, height);
    }

    void TryAcquireLocalPlayer()
    {
        if (NetworkManager.Singleton == null) return;
        if (NetworkManager.Singleton.LocalClient == null) return;

        var playerObject = NetworkManager.Singleton.LocalClient.PlayerObject;
        if (playerObject == null) return;

        localPlayer = playerObject;
        updateTimer = 0f; // update immediately once acquired
    }
}