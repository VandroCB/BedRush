using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public class PlayerPowerUps : MonoBehaviour
{
    [Header("Lanterns")]
    [Tooltip("Point Light 2D (child of the player). It is only switched on while the lantern is active")]
    [SerializeField] private Light2D lanternLight;
    [SerializeField] private Light2D superLanternLight;

    [Header("Monsters")]
    [Tooltip("Layer of the monsters. Used by the super lantern and the shockwave")]
    [SerializeField] private LayerMask monsterLayers;

    [Header("Mask look (optional)")]
    [Tooltip("The player's Animator. Leave empty if you change the sprites another way")]
    [SerializeField] private Animator animator;
    [SerializeField] private RuntimeAnimatorController normalController;
    [Tooltip("An Animator Override Controller with the masked clips")]
    [SerializeField] private RuntimeAnimatorController maskedController;


    //Raised when the player picks up (true) or uses (false) the shockwave.
    public event Action<bool> ShockwaveChanged;
    public bool LanternActive => LanternTimeLeft > 0f;
    public float LanternTimeLeft { get; private set; }

    public float SuperLanternTimeLeft { get; private set; }
    public float MaskTimeLeft { get; private set; }
    public bool SuperLanternActive => SuperLanternTimeLeft > 0f;
    public bool MaskActive => MaskTimeLeft > 0f;
    public bool HasShockwave { get; private set; }
    public bool HasStoredMask { get; private set; }
    public bool HasStoredSuperLantern { get; private set; }
    internal Light2D VisualLantern => lanternLight;
    internal Light2D VisualSuperLantern => superLanternLight;

    // Switched off by the LevelManager (end screens) and the pause menu.
    public bool ControlEnabled { get; set; } = true;

    private void Awake()
    {
        if (lanternLight == null)
            return;

        SetupHalo(lanternLight, GameConfig.LanternColor,
            GameConfig.LanternIntensity, GameConfig.LanternRadius);
        SetupHalo(superLanternLight, GameConfig.SuperLanternColor,
            GameConfig.SuperLanternIntensity, GameConfig.SuperLanternRadius);
        /*
        lanternLight.color = GameConfig.LanternColor;
        lanternLight.intensity = GameConfig.LanternIntensity;
        lanternLight.pointLightOuterAngle = 360f;
        lanternLight.pointLightInnerAngle = 360f;
        lanternLight.pointLightOuterRadius = GameConfig.LanternRadius;
        lanternLight.pointLightInnerRadius = 0f;
        lanternLight.enabled = false;
        */
    }

    // Update is called once per frame
    private void Update()
    {
        if (LanternTimeLeft > 0f)
        {
            LanternTimeLeft = Mathf.Max(0f, LanternTimeLeft - Time.deltaTime);
            if (LanternTimeLeft == 0f)
                SetLight(lanternLight, false);
        }

        if (SuperLanternTimeLeft > 0f)
        {
            SuperLanternTimeLeft = Mathf.Max(0f, SuperLanternTimeLeft - Time.deltaTime);
            if (SuperLanternTimeLeft == 0f)
                SetLight(superLanternLight, false);
        }

        if (MaskTimeLeft > 0f)
        {
            MaskTimeLeft = Mathf.Max(0f, MaskTimeLeft - Time.deltaTime);
            if (MaskTimeLeft == 0f)
                ApplyMaskLook(false);
        }

        ReadShockwaveInput();
    }
    // The super lantern blinds every monster inside its radius, every physics step.
    private void FixedUpdate()
    {
        if (!SuperLanternActive)
            return;

        foreach (Collider2D hit in Physics2D.OverlapCircleAll(
                     transform.position, GameConfig.SuperLanternRadius, monsterLayers))
        {
            Monster monster = hit.GetComponentInParent<Monster>();
            if (monster == null)
                continue;
            Vector2 away = (Vector2)monster.transform.position - (Vector2)transform.position;
            if (away.sqrMagnitude < 0.0001f)
                away = Vector2.right;   // exactly on top of the player: pick any direction

            // Short timer, renewed every step while inside: the push stops as soon as it leaves.
            monster.Repel(away, Time.fixedDeltaTime * 2f);
        }
    }


    //Starts (or refreshes) the lantern power up
    public void ActivateLantern()
    {
        LanternTimeLeft = GameConfig.LanternDuration;
        SetLight(lanternLight, true);
    }
    public void ActivateSuperLantern()
    {
        SuperLanternTimeLeft = GameConfig.SuperLanternDuration;
        SetLight(superLanternLight, true);
    }

    public void ActivateMask()
    {
        bool wasActive = MaskActive;
        MaskTimeLeft = GameConfig.MaskDuration;
        if (!wasActive)
            ApplyMaskLook(true);
    }
    public bool TryStoreMask()
    {
        if (HasStoredMask)
            return false;

        HasStoredMask = true;
        return true;
    }

    public bool TryStoreSuperLantern()
    {
        if (HasStoredSuperLantern)
            return false;

        HasStoredSuperLantern = true;
        return true;
    }

    public bool TryUseStoredMask()
    {
        if (!ControlEnabled || !HasStoredMask)
            return false;

        HasStoredMask = false;
        ActivateMask();
        return true;
    }

    public bool TryUseStoredSuperLantern()
    {
        if (!ControlEnabled || !HasStoredSuperLantern)
            return false;

        HasStoredSuperLantern = false;
        ActivateSuperLantern();
        return true;
    }

    //Returns false if the player already has one (the pickup stays on the floor).
    public bool TryPickShockwave()
    {
        if (HasShockwave)
            return false;

        HasShockwave = true;
        ShockwaveChanged?.Invoke(true);
        return true;
    }
    //sHOCKWAVE 
    private void ReadShockwaveInput()
    {
        if (!HasShockwave)
            return;

        // Update keeps running with Time.timeScale = 0, so block it when the level is over.
        if (!ControlEnabled)
            return;

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            UseShockwave();
    }

    private void UseShockwave()
    {
        HasShockwave = false;
        ShockwaveChanged?.Invoke(false);

        foreach (Collider2D hit in Physics2D.OverlapCircleAll(
                     transform.position, GameConfig.ShockwaveRadius, monsterLayers))
        {
            Monster monster = hit.GetComponentInParent<Monster>();
            if (monster != null)
                monster.Stun(GameConfig.ShockwaveStunSeconds);
        }
    }

    // Helpers

    private void ApplyMaskLook(bool masked)
    {
        if (animator == null)
            return;

        RuntimeAnimatorController controller = masked ? maskedController : normalController;
        if (controller != null)
            animator.runtimeAnimatorController = controller;
    }

    private static void SetupHalo(Light2D light, Color color, float intensity, float radius)
    {
        if (light == null)
            return;

        light.color = color;
        light.intensity = intensity;
        light.pointLightOuterAngle = 360f;
        light.pointLightInnerAngle = 360f;
        light.pointLightOuterRadius = radius;
        light.pointLightInnerRadius = 0f;
        light.enabled = false;
    }

    private static void SetLight(Light2D light, bool on)
    {
        if (light != null)
            light.enabled = on;
    }
}
