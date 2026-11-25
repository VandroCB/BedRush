using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/*
Level flow: win when the player reaches the bed, lose when lives run out.
After either, the game freezes, an end panel is shown and R restarts the level. A button will be added on the next Alpha.
 */

public class LevelManager : MonoBehaviour
{

    public static LevelManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private PlayerHealth player;

    [Header("End screens (UI panels)")]
    [Tooltip("Shown when the player reaches the bed")]
    [SerializeField] private GameObject winPanel;
    [Tooltip("Shown when the player loses all lives")]
    [SerializeField] private GameObject losePanel;
    [Header("Menus")]
    [Tooltip("The Level Catalog asset (used to find the next level)")]
    [SerializeField] private LevelCatalog catalog;
    [Tooltip("'Next level' button of the win panel. Hidden when there is no next level")]
    [SerializeField] private GameObject nextLevelButton;

    public bool LevelEnded { get; private set; }
    internal PlayerHealth Player => player;

    private void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;

        ShowEndScreen(null);
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void Start()
    {
        if (player != null)
            player.Died += OnPlayerDied;
    }

    private void OnDestroy()
    {
        if (player != null)
            player.Died -= OnPlayerDied;

        if (Instance == this)
            Instance = null;
    }

    // Update is called once per frame
    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || SceneFlow.IsTransitioning)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
            SceneFlow.QuitGame();
        else if (keyboard.backspaceKey.wasPressedThisFrame)
            SceneFlow.ExitToMainMenu();
        else if (LevelEnded && keyboard.rKey.wasPressedThisFrame)
            RestartLevel();
    }

    // Called by the bed
    public void CompleteLevel()
    {
        if (LevelEnded || SceneFlow.IsTransitioning)
            return;

        EndLevel();
        // Make monsters active on the scene disappear. Excludes inactive elements.
        foreach (Monster monster in FindObjectsByType<Monster>(FindObjectsInactive.Exclude))
            monster.Disappear();

        string sceneName = SceneManager.GetActiveScene().name;
        GameProgress.MarkCompleted(sceneName);   // unlocks the next level

        if (nextLevelButton != null)
            nextLevelButton.SetActive(catalog != null && catalog.GetNext(sceneName) != null);

        ShowEndScreen(winPanel);
    }

    // Self explanatory lol
    private void OnPlayerDied()
    {
        if (LevelEnded || SceneFlow.IsTransitioning)
            return;

        EndLevel();

        ShowEndScreen(losePanel);
    }

    private void ShowEndScreen(GameObject panel)
    {
        if (winPanel != null && winPanel != panel)
            winPanel.SetActive(false);
        if (losePanel != null && losePanel != panel)
            losePanel.SetActive(false);
        if (panel != null)
            panel.SetActive(true);
    }

    private void EndLevel()
    {
        LevelEnded = true;
        /*
        if (player.TryGetComponent(out PlayerMovement movement))
            movement.MovementEnabled = false;

        if (player.TryGetComponent(out Flashlight flashlight))
            flashlight.ControlEnabled = false;
        */
        SetPlayerControl(false);
        Time.timeScale = 0f; // freezes physics, monsters and timers
        
    }

    // Switches the player's inputs on or off (used by the end screens and the pause menu).
    public void SetPlayerControl(bool enabled)
    {
        if (player == null)
            return;

        if (player.TryGetComponent(out PlayerMovement movement))
            movement.MovementEnabled = enabled;

        if (player.TryGetComponent(out Flashlight flashlight))
            flashlight.ControlEnabled = enabled;

        if (player.TryGetComponent(out PlayerPowerUps powerUps))
            powerUps.ControlEnabled = enabled;
    }

    public void RestartLevel() => SceneFlow.RestartCurrentLevel();

    public void ExitToLevelSelect() => SceneFlow.ExitToLevelSelect();

    public void LoadNextLevel() => TryAdvanceLevel();

    internal bool TryAdvanceLevel()
    {
        if (SceneFlow.IsTransitioning || catalog == null)
            return false;

        string sceneName = SceneManager.GetActiveScene().name;
        LevelCatalog.Entry next = catalog.GetNext(sceneName);
        if (next != null)
            SceneFlow.LoadLevel(next.sceneName);
        else if (catalog.IndexOf(sceneName) == catalog.levels.Count - 1 && catalog.levels.Count > 0)
            SceneFlow.ExitToMainMenu();

        return SceneFlow.IsTransitioning;
    }
}
