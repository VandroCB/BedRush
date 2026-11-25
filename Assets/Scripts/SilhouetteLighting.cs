using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class SilhouetteLighting : MonoBehaviour
{
    private const int BeamBlendStyle = 1;

    [SerializeField] private Transform floorRoot;
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material objectMaterial;

    private readonly List<(SpriteRenderer sprite, Material original, Material silhouette)> _sprites = new();
    private readonly List<ShadowCaster2D> _wallShadows = new();
    private Light2D _beam;
    private int _originalBlendStyle;
    private float _originalShadowIntensity;
    private float _originalShadowSoftness;
    private bool _originalShadowsEnabled;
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

        _beam = flashlight.VisualBeam;
        _originalBlendStyle = _beam.blendStyleIndex;
        _originalShadowIntensity = _beam.shadowIntensity;
        _originalShadowSoftness = _beam.shadowSoftness;
        _originalShadowsEnabled = _beam.shadowsEnabled;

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

    private void SetSilhouettes(bool enabled)
    {
        if (_beam == null || _applied == enabled)
            return;

        _applied = enabled;
        _beam.blendStyleIndex = enabled ? BeamBlendStyle : _originalBlendStyle;
        _beam.shadowIntensity = enabled ? 1f : _originalShadowIntensity;
        _beam.shadowSoftness = enabled ? 0f : _originalShadowSoftness;
        _beam.shadowsEnabled = enabled || _originalShadowsEnabled;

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
