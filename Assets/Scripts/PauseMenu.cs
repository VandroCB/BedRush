using UnityEngine;
using UnityEngine.InputSystem;

/*
Pause menu of a level: Esc opens it. Continue / Sound / Exit (to the level selection).
Put this script on an object that is ALWAYS active (for example an empty child of the Canvas).
The panels below are children that this script shows and hides.
*/
public class PauseMenu : MonoBehaviour
{
    [Header("Panels")]
    [Tooltip("The whole pause menu (dark background + both panels). Starts hidden")]
    [SerializeField] private GameObject pauseRoot;
    [Tooltip("Panel with the Continue / Sound / Exit buttons")]
    [SerializeField] private GameObject mainPanel;
    [Tooltip("Panel with the volume sliders (a SettingsPanel without difficulty)")]
    [SerializeField] private GameObject soundPanel;

    public static bool IsPaused { get; private set; }

    private void Awake()
    {
        IsPaused = false;
        pauseRoot.SetActive(false);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            return;

        // No pause on the win / lose screens.
        if (LevelManager.Instance != null && LevelManager.Instance.LevelEnded)
            return;

        if (!IsPaused)
            Pause();
        else if (soundPanel.activeSelf)
            ShowMain();     // Esc inside the sound panel goes back one step
        else
            Resume();
    }

    private void OnDestroy()
    {
        IsPaused = false;
    }

    // ----- Called by the Buttons (On Click) -----

    public void Pause()
    {
        IsPaused = true;
        pauseRoot.SetActive(true);
        ShowMain();

        Time.timeScale = 0f;
        AudioListener.pause = true;     // pauses rain and beam; music and UI sounds ignore it
        SetPlayerControl(false);
    }

    public void Resume()
    {
        IsPaused = false;
        pauseRoot.SetActive(false);

        Time.timeScale = 1f;
        AudioListener.pause = false;
        SetPlayerControl(true);
    }

    public void ShowMain()
    {
        mainPanel.SetActive(true);
        soundPanel.SetActive(false);
    }

    public void ShowSound()
    {
        mainPanel.SetActive(false);
        soundPanel.SetActive(true);
    }

    public void ExitToLevelSelect()
    {
        IsPaused = false;
        SceneFlow.ExitToLevelSelect();     // also restores the time scale and audio
    }

    private static void SetPlayerControl(bool enabled)
    {
        if (LevelManager.Instance != null)
            LevelManager.Instance.SetPlayerControl(enabled);
    }
}
