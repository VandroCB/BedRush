using UnityEngine;

/*
Which levels the player has completed (saved with PlayerPrefs).
A level is unlocked when the one before it in the LevelCatalog is completed.
The first level is always unlocked.
*/
public static class GameProgress
{
    private const string Prefix = "LevelCompleted_";

    public static bool IsCompleted(string sceneName)
    {
        return PlayerPrefs.GetInt(Prefix + sceneName, 0) == 1;
    }

    public static void MarkCompleted(string sceneName)
    {
        PlayerPrefs.SetInt(Prefix + sceneName, 1);
        PlayerPrefs.Save();
    }

    //True if the level at 'index' of the catalog can be played.
    public static bool IsUnlocked(LevelCatalog catalog, int index)
    {
        if (GameConfig.UnlockAllLevels || index <= 0)
            return true;

        return IsCompleted(catalog.levels[index - 1].sceneName);
    }

    //Forgets all progress. Handy for testing (hook it to a button if you want).
    public static void ResetAll(LevelCatalog catalog)
    {
        foreach (LevelCatalog.Entry entry in catalog.levels)
            PlayerPrefs.DeleteKey(Prefix + entry.sceneName);

        PlayerPrefs.Save();
    }
}
