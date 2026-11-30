using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

public class SilhouetteLighting : MonoBehaviour
{
    private const int RevealBlendStyle = 1;

    [SerializeField] private Transform floorRoot;
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material objectMaterial;

    private readonly List<(Renderer renderer, Material original, Material silhouette)> _renderers = new();
    private readonly List<(ShadowCaster2D caster, bool enabled)> _wallShadows = new();
    private readonly List<(Light2D light, int blendStyle, float shadowIntensity, float shadowSoftness, bool shadowsEnabled)> _revealLights = new(3);
    private bool _initialized;
    private bool _applied;

    private void OnEnable()
    {
        GameSettings.Changed += ApplySettings;
        ApplySettings();
    }

    private void Start()
    {
        if (floorRoot == null)
            Debug.LogWarning("Assign the floor's transform to Floor Root in Silhouette Lighting.", this);
        if (floorMaterial == null || objectMaterial == null)
            Debug.LogWarning("Assign both silhouette materials in Silhouette Lighting.", this);

        GameObject[] roots = gameObject.scene.GetRootGameObjects();
        Flashlight flashlight = null;
        foreach (GameObject root in roots)
        {
            flashlight = root.GetComponentInChildren<Flashlight>();
            if (flashlight != null)
                break;
        }

        if (flashlight != null)
        {
            RegisterRevealLight(flashlight.VisualBeam);
            if (flashlight.TryGetComponent(out PlayerPowerUps powerUps))
            {
                RegisterRevealLight(powerUps.VisualLantern);
                RegisterRevealLight(powerUps.VisualSuperLantern);
            }
        }
        if (_revealLights.Count == 0)
            Debug.LogWarning("Silhouette Lighting could not find any player reveal lights in this scene.", this);

        int walls = LayerMask.NameToLayer("Walls");
        foreach (GameObject root in roots)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not (SpriteRenderer or TilemapRenderer) ||
                    renderer.GetComponentInParent<PlayerHealth>(true) != null ||
                    renderer.GetComponentInParent<Canvas>(true) != null)
                    continue;

                if (floorRoot == null && renderer is TilemapRenderer)
                    continue;

                bool isFloor = floorRoot != null && renderer.transform.IsChildOf(floorRoot);
                Material silhouette = isFloor ? floorMaterial : objectMaterial;
                if (silhouette != null)
                    _renderers.Add((renderer, renderer.sharedMaterial, silhouette));
            }

            foreach (ShadowCaster2D wall in root.GetComponentsInChildren<ShadowCaster2D>(true))
            {
                if (wall.gameObject.layer == walls)
                    _wallShadows.Add((wall, wall.enabled));
            }
        }

        _initialized = true;
        ApplySettings();
    }

    private void OnDisable()
    {
        GameSettings.Changed -= ApplySettings;
        SetSilhouettes(false);
    }

    private void ApplySettings() => SetSilhouettes(GameSettings.SilhouetteMode);

    private void RegisterRevealLight(Light2D light)
    {
        if (light != null)
            _revealLights.Add((light, light.blendStyleIndex, light.shadowIntensity, light.shadowSoftness, light.shadowsEnabled));
    }

    private void SetSilhouettes(bool enabled)
    {
        if (!_initialized || _applied == enabled)
            return;

        _applied = enabled;

        foreach (var entry in _revealLights)
        {
            if (entry.light == null)
                continue;

            entry.light.blendStyleIndex = enabled ? RevealBlendStyle : entry.blendStyle;
            entry.light.shadowIntensity = enabled ? 1f : entry.shadowIntensity;
            entry.light.shadowSoftness = enabled ? 0f : entry.shadowSoftness;
            entry.light.shadowsEnabled = enabled || entry.shadowsEnabled;
        }

        foreach (var entry in _wallShadows)
        {
            if (entry.caster != null)
                entry.caster.enabled = enabled || entry.enabled;
        }

        foreach (var entry in _renderers)
        {
            if (entry.renderer != null)
                entry.renderer.sharedMaterial = enabled ? entry.silhouette : entry.original;
        }
    }
}
