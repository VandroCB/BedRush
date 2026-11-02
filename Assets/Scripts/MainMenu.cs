using UnityEngine;

/*
Main menu scene: shows one panel at a time (main, level selection, settings)
and plays the menu music. Hook the buttons' On Click lists to the public methods.
*/
public class MainMenu : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject levelSelectPanel;
    [SerializeField] private GameObject settingsPanel;

    private void Start()
    {
        // Coming back from a level with "Exit": open the level selection directly.
        if (SceneFlow.ConsumeOpenLevelSelect())
            ShowLevelSelect();
        else
            ShowMain();

        AudioManager.PlayMenuMusic();
    }

    private void OnDestroy()
    {
        AudioManager.StopMusic();
    }

    public void ShowMain() => Show(mainPanel);
    public void ShowLevelSelect() => Show(levelSelectPanel);
    public void ShowSettings() => Show(settingsPanel);

    // Optional "Quit" button. Does nothing inside the editor.
    public void QuitGame()
    {
        Application.Quit();
    }

    private void Show(GameObject panelToShow)
    {
        mainPanel.SetActive(panelToShow == mainPanel);
        levelSelectPanel.SetActive(panelToShow == levelSelectPanel);
        settingsPanel.SetActive(panelToShow == settingsPanel);
    }
}
