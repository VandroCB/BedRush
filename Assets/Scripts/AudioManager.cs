using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/*
Plays all the sounds of the game. One instance lives for the whole game (it survives scene
changes). It is created automatically at startup from the prefab Assets/Resources/AudioManager,
so it also exists when you press Play on a level scene directly.

From other scripts use the static methods, e.g. AudioManager.PlayMonsterHit().
They do nothing if there is no AudioManager, or if the clip slot is empty.

Volumes: music uses the Music volume; effects, environment sound and the beam use the Effects volume.
*/
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Music")]
    [SerializeField] private AudioClip menuMusic;

    [Header("Effects")]
    [Tooltip("Played by every UI button")]
    [SerializeField] private AudioClip buttonClick;
    [Tooltip("Played when a monster hits the player")]
    [SerializeField] private AudioClip monsterHit;
    [Tooltip("PLACEHOLDER: loops while the focused beam is held. Can stay empty for now")]
    [SerializeField] private AudioClip beamLoop;

    private AudioSource _music;
    private AudioSource _sfx;
    private AudioSource _ambience;
    private AudioSource _beam;

    // Creates the manager before the first scene loads.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
            return;

        AudioManager prefab = Resources.Load<AudioManager>("AudioManager");
        if (prefab == null)
        {
            Debug.LogWarning("AudioManager prefab not found in Assets/Resources - the game will have no sound.");
            return;
        }

        Instantiate(prefab);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Music and UI/effect one-shots keep playing while the game is paused (so the pause menu buttons are heard). Environment and beam sounds pause.
        _music = CreateSource(true, true);
        _sfx = CreateSource(false, true);
        _ambience = CreateSource(true, false);
        _beam = CreateSource(true, false);
        _beam.clip = beamLoop;

        GameSettings.Changed += ApplySettings;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplySettings();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        GameSettings.Changed -= ApplySettings;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    // Static API (safe to call from anywhere) 

    public static void PlayMenuMusic()
    {
        if (Instance == null || Instance.menuMusic == null)
            return;

        Instance._music.clip = Instance.menuMusic;
        if (!Instance._music.isPlaying)
            Instance._music.Play();
    }

    public static void StopMusic()
    {
        if (Instance != null)
            Instance._music.Stop();
    }

    //Starts a looping environment sound (rain...)
    public static void PlayAmbience(AudioClip clip)
    {
        if (Instance == null || clip == null)
            return;

        Instance._ambience.clip = clip;
        Instance._ambience.Play();
    }

    public static void StopAmbience()
    {
        if (Instance != null)
            Instance._ambience.Stop();
    }

    public static void PlayMonsterHit()
    {
        if (Instance != null)
            Instance.PlayOneShot(Instance.monsterHit, GameConfig.MonsterHitVolume);
    }

    //Starts or stops the looping beam sound (placeholder: needs a clip on the prefab).
    public static void SetBeamActive(bool active)
    {
        if (Instance == null || Instance.beamLoop == null)
            return;

        if (active && !Instance._beam.isPlaying)
            Instance._beam.Play();
        else if (!active && Instance._beam.isPlaying)
            Instance._beam.Stop();
    }

    //Gives the click sound to every Button under 'root'. Call it after creating buttons by code.
    public static void RegisterButtons(Transform root)
    {
        if (Instance == null || root == null)
            return;

        foreach (Button button in root.GetComponentsInChildren<Button>(true))
            Instance.Register(button);
    }

    // ----- Internals -----

    // Every button that exists when a scene loads gets the click sound automatically.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        //                           FindObjectsByType<Monster>(FindObjectsInactive.Exclude)
        foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include))
            Register(button);
    }

    private void Register(Button button)
    {
        // Remove first so a button never ends up with two listeners.
        button.onClick.RemoveListener(OnButtonClicked);
        button.onClick.AddListener(OnButtonClicked);
    }

    private void OnButtonClicked()
    {
        PlayOneShot(buttonClick, GameConfig.ButtonClickVolume);
    }

    private void PlayOneShot(AudioClip clip, float volumeScale)
    {
        if (clip != null)
            _sfx.PlayOneShot(clip, volumeScale);
    }

    private void ApplySettings()
    {
        _music.volume = GameSettings.MusicVolume * GameConfig.MusicLevelVolume;
        _music.mute = !GameSettings.MusicEnabled || !GameConfig.MenuMusicEnabled;

        _sfx.volume = GameSettings.SfxVolume;
        _ambience.volume = GameSettings.SfxVolume * GameConfig.AmbienceVolume;
        _beam.volume = GameSettings.SfxVolume * GameConfig.BeamSoundVolume;
    }

    private AudioSource CreateSource(bool loop, bool ignoreListenerPause)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.ignoreListenerPause = ignoreListenerPause;
        source.spatialBlend = 0f; // 2D sound
        return source;
    }
}
