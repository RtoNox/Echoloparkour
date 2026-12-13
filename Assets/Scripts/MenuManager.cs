
using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine.SceneManagement;

public class MenuManager : MonoBehaviour
{
    [Header("Pause Menu")]
    [SerializeField] private GameObject pausePanel;

    [Header("Control Guide")]
    [SerializeField] private GameObject controlGuidePanel;

    [Header("Scene Settings")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    public static bool IsPaused { get; private set; }

    private bool isLeaving = false;

    private void Start()
    {
        IsPaused = false;

        pausePanel.SetActive(false);
        controlGuidePanel.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && !isLeaving)
        {
            if (controlGuidePanel.activeSelf)
            {
                CloseControlGuide();
            }
            else if (IsPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }
    }

    public void Pause()
    {
        if (isLeaving) return;

        IsPaused = true;
        pausePanel.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        IsPaused = false;

        pausePanel.SetActive(false);
        controlGuidePanel.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void OpenControlGuide()
    {
        if (isLeaving) return;

        pausePanel.SetActive(false);
        controlGuidePanel.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void CloseControlGuide()
    {
        controlGuidePanel.SetActive(false);
        pausePanel.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public async void Exit()
    {
        if (isLeaving) return;

        isLeaving = true;
        IsPaused = false;

        await LeaveRoom();
    }

    private async Task LeaveRoom()
    {
        ISession currentSession = SharedSession.CurrentSession;

        try
        {
            if (currentSession != null)
            {
                if (currentSession.IsHost)
                    await currentSession.AsHost().DeleteAsync();
                else
                    await currentSession.LeaveAsync();
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to leave room.");
            Debug.LogException(e);
        }
        finally
        {
            if (SharedSession.CurrentSession == currentSession)
                SharedSession.CurrentSession = null;

            NetworkManager nm = NetworkManager.Singleton;

            if (nm != null && nm.IsListening)
                nm.Shutdown();

            Time.timeScale = 1f;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SceneManager.LoadScene(mainMenuSceneName);
        }
    }

    private void OnDestroy()
    {
        IsPaused = false;
    }
}
