using System;
using UnityEngine;

public enum Difficulty
{
    Easy,
    Medium,
    Hard
}

/*
Settings the player can change: volumes, music on/off and difficulty.
They are saved with PlayerPrefs, so they are kept between sessions.
The very first time the game runs, the defaults come from GameConfig.txt.
*/
public static class GameSettings
{
    private const string MusicVolumeKey = "Settings_MusicVolume";
    private const string SfxVolumeKey = "Settings_SfxVolume";
    private const string MusicEnabledKey = "Settings_MusicEnabled";
    private const string SilhouetteModeKey = "Settings_SilhouetteMode";
    private const string DifficultyKey = "Settings_Difficulty";

    //Raised whenever any setting changes.
    public static event Action Changed;

    private static bool _loaded;
    private static float _musicVolume;
    private static float _sfxVolume;
    private static bool _musicEnabled;
    private static Difficulty _difficulty;
    private static bool _silhouetteMode;

    // Makes sure everything is re-read on every Play (needed if "Enter Play Mode Options" skips domain reload).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        _loaded = false;
        Changed = null;
    }

    //Music volume, 0 to 1.
    public static float MusicVolume
    {
        get { EnsureLoaded(); return _musicVolume; }
        set
        {
            EnsureLoaded();
            _musicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
            Changed?.Invoke();
        }
    }

    //Effects volume (sound effects and environment sound), 0 to 1.
    public static float SfxVolume
    {
        get { EnsureLoaded(); return _sfxVolume; }
        set
        {
            EnsureLoaded();
            _sfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
            Changed?.Invoke();
        }
    }

    public static bool MusicEnabled
    {
        get { EnsureLoaded(); return _musicEnabled; }
        set
        {
            EnsureLoaded();
            _musicEnabled = value;
            PlayerPrefs.SetInt(MusicEnabledKey, value ? 1 : 0);
            Changed?.Invoke();
        }
    }

    public static Difficulty CurrentDifficulty
    {
        get { EnsureLoaded(); return _difficulty; }
        set
        {
            EnsureLoaded();
            _difficulty = value;
            PlayerPrefs.SetInt(DifficultyKey, (int)value);
            Changed?.Invoke();
        }
    }

    public static bool SilhouetteMode
    {
        get { EnsureLoaded(); return _silhouetteMode; }
        set
        {
            EnsureLoaded();
            if (_silhouetteMode == value)
                return;

            _silhouetteMode = value;
            PlayerPrefs.SetInt(SilhouetteModeKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded)
            return;

        _loaded = true;

        _musicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, Mathf.Clamp01(GameConfig.DefaultMusicVolume));
        _sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, Mathf.Clamp01(GameConfig.DefaultSfxVolume));
        _musicEnabled = PlayerPrefs.GetInt(MusicEnabledKey, 1) == 1;

        _silhouetteMode = PlayerPrefs.GetInt(SilhouetteModeKey, 0) != 0;

        int lastDifficulty = Enum.GetValues(typeof(Difficulty)).Length - 1;
        int saved = PlayerPrefs.GetInt(DifficultyKey, GameConfig.DefaultDifficulty);
        _difficulty = (Difficulty)Mathf.Clamp(saved, 0, lastDifficulty);
    }
}
