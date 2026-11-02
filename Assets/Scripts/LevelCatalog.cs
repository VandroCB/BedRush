using System;
using System.Collections.Generic;
using UnityEngine;

/*
The list of levels shown in the level selection menu.
To add a level: add an entry to the list (title, scene name, thumbnail) and add the scene
to the Build Profiles scene list. Create the asset with Assets > Create > BedRush > Level Catalog.
*/
[CreateAssetMenu(fileName = "LevelCatalog", menuName = "BedRush/Level Catalog")]
public class LevelCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string title = "New level";
        [Tooltip("Exact name of the scene file (no .unity). The scene must be in the Build Profiles scene list")]
        public string sceneName;
        [Tooltip("Picture shown on the whole level button")]
        public Sprite thumbnail;
    }

    [Tooltip("Levels in order. Level N+1 unlocks when level N is completed")]
    public List<Entry> levels = new();

    // Position of a scene in the list, or -1 if it isn't there.
    public int IndexOf(string sceneName)
    {
        for (int i = 0; i < levels.Count; i++)
        {
            if (levels[i].sceneName == sceneName)
                return i;
        }

        return -1;
    }

    // The level after the given scene, or null if it is the last one (or isn't listed).
    public Entry GetNext(string sceneName)
    {
        int index = IndexOf(sceneName);
        return index >= 0 && index + 1 < levels.Count ? levels[index + 1] : null;
    }
}
