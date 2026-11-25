using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public sealed class CheatManager : MonoBehaviour
{
    private const float MessageDuration = 2.5f;

    private static CheatManager _instance;
    private LevelManager _level;
    private PlayerHealth _player;
    private Flashlight _flashlight;
    private PlayerPowerUps _powerUps;
    private TextMeshProUGUI _message;
    private TextMeshProUGUI _inventory;
    private float _messageUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (!GameConfig.DemoCheatsEnabled || _instance != null)
            return;

        var host = new GameObject("Demo Cheats");
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<CheatManager>();
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);

        _message = CreateLabel("Cheat message", 16f, 22f);
        _inventory = CreateLabel("Stored powers", 46f, 18f);
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void Update()
    {
        if (_message.gameObject.activeSelf && Time.unscaledTime >= _messageUntil)
            _message.gameObject.SetActive(false);

        LevelManager current = LevelManager.Instance;
        if (!ReferenceEquals(_level, current))
            Bind(current);

        bool inLevel = _level != null && _level.isActiveAndEnabled && !SceneFlow.IsTransitioning;
        bool active = inLevel && !PauseMenu.IsPaused && !_level.LevelEnded && Time.timeScale > 0f &&
            _player != null && !_player.IsDead;
        bool showInventory = active && _powerUps != null && (_powerUps.HasStoredMask || _powerUps.HasStoredSuperLantern);
        if (_inventory.gameObject.activeSelf != showInventory)
            _inventory.gameObject.SetActive(showInventory);

        Keyboard keyboard = Keyboard.current;
        if (!inLevel || keyboard == null)
            return;

        if (keyboard.f1Key.wasPressedThisFrame)
        {
            if (_level.TryAdvanceLevel())
                ShowMessage("Next Level");
        }
        else if (keyboard.f8Key.wasPressedThisFrame)
        {
            _level.RestartLevel();
            if (SceneFlow.IsTransitioning)
                ShowMessage("Level Restarted");
        }
        else if (active)
        {
            HandlePlayerCommands(keyboard);
        }
    }

    private void Bind(LevelManager level)
    {
        _level = level;
        _player = level != null ? level.Player : null;
        _flashlight = null;
        _powerUps = null;
        if (_player != null)
        {
            _player.TryGetComponent(out _flashlight);
            _player.TryGetComponent(out _powerUps);
        }
        RefreshInventory();
    }

    private void HandlePlayerCommands(Keyboard keyboard)
    {
        if (keyboard.f2Key.wasPressedThisFrame && _flashlight != null && _flashlight.TryRefillBattery())
            ShowMessage("Battery Restored");
        else if (keyboard.f3Key.wasPressedThisFrame && _player.TryHeal(_player.MaxLives - _player.Lives))
            ShowMessage("Health Restored");
        else if (keyboard.f4Key.wasPressedThisFrame && _powerUps != null && _powerUps.TryStoreMask())
        {
            ShowMessage("Mask Granted");
            RefreshInventory();
        }
        else if (keyboard.f5Key.wasPressedThisFrame && _powerUps != null && _powerUps.TryStoreSuperLantern())
        {
            ShowMessage("Super Flashlight Granted");
            RefreshInventory();
        }
        else if (keyboard.f6Key.wasPressedThisFrame && _powerUps != null && _powerUps.TryPickShockwave())
            ShowMessage("Wave Ready");
        else if (keyboard.f7Key.wasPressedThisFrame)
        {
            _player.GodModeEnabled = !_player.GodModeEnabled;
            ShowMessage(_player.GodModeEnabled ? "God Mode ON" : "God Mode OFF");
        }
        else if (_powerUps != null)
        {
            if (keyboard.zKey.wasPressedThisFrame && _powerUps.TryUseStoredMask())
                RefreshInventory();
            if (keyboard.xKey.wasPressedThisFrame && _powerUps.TryUseStoredSuperLantern())
                RefreshInventory();
        }
    }

    private void RefreshInventory()
    {
        string mask = _powerUps != null && _powerUps.HasStoredMask ? "Z: Mask" : "";
        string lantern = _powerUps != null && _powerUps.HasStoredSuperLantern ? "X: Super Flashlight" : "";
        _inventory.text = mask.Length > 0 && lantern.Length > 0 ? mask + "   " + lantern : mask + lantern;
    }

    private void ShowMessage(string message)
    {
        _message.text = "CHEAT: " + message;
        _message.gameObject.SetActive(true);
        _messageUntil = Time.unscaledTime + MessageDuration;
    }

    private TextMeshProUGUI CreateLabel(string label, float top, float size)
    {
        var labelObject = new GameObject(label, typeof(RectTransform));
        labelObject.transform.SetParent(transform, false);

        var text = labelObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.TopRight;
        text.color = new Color32(245, 232, 191, 255);
        text.raycastTarget = false;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-20f, -top);
        rect.sizeDelta = new Vector2(420f, 25f);
        labelObject.SetActive(false);
        return text;
    }
}

