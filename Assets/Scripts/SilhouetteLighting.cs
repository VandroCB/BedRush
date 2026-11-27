using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class SilhouetteLighting : MonoBehaviour
{
    private const int RevealBlendStyle = 1;

    [SerializeField] private Transform floorRoot;
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material objectMaterial;

    private readonly List<(SpriteRenderer sprite, Material original, Material silhouette)> _sprites = new();
    private readonly List<ShadowCaster2D> _wallShadows = new();
    private readonly List<(Light2D light, int blendStyle, float shadowIntensity, float shadowSoftness, bool shadowsEnabled)> _revealLights = new(3);
    private bool _applied;

    private void OnEnable()
    {
        GameSettings.Changed += ApplySettings;
        ApplySettings();
    }

    private void Start()
    {
        if (floorRoot == null || floorMaterial == null || objectMaterial == null)
            return;

        GameObject[] roots = gameObject.scene.GetRootGameObjects();
        Flashlight flashlight = null;
        foreach (GameObject root in roots)
        {
            flashlight = root.GetComponentInChildren<Flashlight>();
            if (flashlight != null)
                break;
        }

        if (flashlight == null || flashlight.VisualBeam == null)
            return;

        RegisterRevealLight(flashlight.VisualBeam);
        if (flashlight.TryGetComponent(out PlayerPowerUps powerUps))
        {
            RegisterRevealLight(powerUps.VisualLantern);
            RegisterRevealLight(powerUps.VisualSuperLantern);
        }

        foreach (GameObject root in roots)
        {
            foreach (SpriteRenderer sprite in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sprite.transform.IsChildOf(flashlight.transform))
                    continue;

                Material silhouette = sprite.transform.IsChildOf(floorRoot) ? floorMaterial : objectMaterial;
                _sprites.Add((sprite, sprite.sharedMaterial, silhouette));
            }

            foreach (ShadowCaster2D wall in root.GetComponentsInChildren<ShadowCaster2D>(true))
            {
                if (wall.gameObject.layer == LayerMask.NameToLayer("Walls"))
                    _wallShadows.Add(wall);
            }
        }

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
        if (_revealLights.Count == 0 || _applied == enabled)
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

        foreach (ShadowCaster2D wall in _wallShadows)
        {
            if (wall != null)
                wall.enabled = enabled;
        }

        foreach (var entry in _sprites)
        {
            if (entry.sprite != null)
                entry.sprite.sharedMaterial = enabled ? entry.silhouette : entry.original;
        }
    }
}
