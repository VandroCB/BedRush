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

    public static void LoadLevel(string sceneName)
    {
        Prepare();
        SceneManager.LoadScene(sceneName);
    }

    public static void RestartCurrentLevel()
    {
        LoadLevel(SceneManager.GetActiveScene().name);
    }

    public static void ExitToMainMenu()
    {
        _openLevelSelect = false;
        LoadLevel(MainMenuScene);
    }

    // Goes to the main menu and opens the level selection panel straight away.
    public static void ExitToLevelSelect()
    {
        _openLevelSelect = true;
        LoadLevel(MainMenuScene);
    }

    // Used by the main menu on start: true once after ExitToLevelSelect.
    public static bool ConsumeOpenLevelSelect()
    {
        bool value = _openLevelSelect;
        _openLevelSelect = false;
        return value;
    }

    private static void Prepare()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }
}
