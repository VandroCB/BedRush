using UnityEngine;
using UnityEngine.SceneManagement;

/*
All scene changes go through here, so time and audio are always restored
(the pause menu and the end panels freeze them).
*/
public static class SceneFlow
{
    // Exact name of your main menu scene.
    public const string MainMenuScene = "MainMenu";

    private static bool _openLevelSelect;

    public static bool IsTransitioning { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        IsTransitioning = false;
        _openLevelSelect = false;
    }

    public static void LoadLevel(string sceneName) => LoadScene(sceneName, false);

    private static void LoadScene(string sceneName, bool openLevelSelect)
    {
        if (IsTransitioning)
            return;

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Scene '{sceneName}' is missing from the build.");
            return;
        }

        IsTransitioning = true;
        _openLevelSelect = openLevelSelect;
        Prepare();
        SceneManager.LoadSceneAsync(sceneName).completed += _ => IsTransitioning = false;
    }

    public static void RestartCurrentLevel()
    {
        LoadLevel(SceneManager.GetActiveScene().name);
    }

    public static void ExitToMainMenu()
    {
        LoadScene(MainMenuScene, false);
    }

    // Goes to the main menu and opens the level selection panel straight away.
    public static void ExitToLevelSelect()
    {
        LoadScene(MainMenuScene, true);
    }

    // Used by the main menu on start: true once after ExitToLevelSelect.
    public static bool ConsumeOpenLevelSelect()
    {
        bool value = _openLevelSelect;
        _openLevelSelect = false;
        return value;
    }

    public static void QuitGame()
    {
#if !UNITY_EDITOR
        IsTransitioning = true;
#endif
        Application.Quit();
    }

    private static void Prepare()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }
}
