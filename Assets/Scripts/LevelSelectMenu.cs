using System.Collections.Generic;
using UnityEngine;

/*
Builds one button per level of the LevelCatalog. Put it on the level selection panel.
The buttons are rebuilt every time the panel is shown, so newly unlocked levels appear unlocked.
*/
public class LevelSelectMenu : MonoBehaviour
{
    [SerializeField] private LevelCatalog catalog;
    [Tooltip("Prefab with the LevelButton script")]
    [SerializeField] private LevelButton buttonPrefab;
    [Tooltip("Parent of the buttons. Give it a Grid Layout Group")]
    [SerializeField] private Transform container;

    private readonly List<GameObject> _spawned = new();

    private void OnEnable()
    {
        Build();
    }

    private void Build()
    {
        if (catalog == null || buttonPrefab == null || container == null)
        {
            Debug.LogError("LevelSelectMenu: assign the Catalog, Button Prefab and Container.", this);
            return;
        }

        // Remove the old buttons (detaching first so the layout updates right away).
        foreach (GameObject old in _spawned)
        {
            old.transform.SetParent(null);
            Destroy(old);
        }
        _spawned.Clear();

        for (int i = 0; i < catalog.levels.Count; i++)
        {
            LevelCatalog.Entry entry = catalog.levels[i];
            bool unlocked = GameProgress.IsUnlocked(catalog, i);
            string sceneName = entry.sceneName;

            LevelButton button = Instantiate(buttonPrefab, container);
            button.Setup(entry.title, entry.thumbnail, unlocked,
                () => SceneFlow.LoadLevel(sceneName));
            _spawned.Add(button.gameObject);
        }

        // The new buttons get the click sound like every other button.
        AudioManager.RegisterButtons(container);
    }
}
