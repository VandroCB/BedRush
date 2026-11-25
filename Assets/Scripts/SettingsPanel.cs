using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/*
A settings panel: music volume, effects volume, music on/off, lighting and difficulty.
Every field is optional, so the same script serves two panels:
- Main menu "Settings": sliders + music toggle + difficulty dropdown.
- Pause menu "Sound": volume sliders and lighting (leave the dropdown empty).
Put it on the panel itself. It reads the saved values every time the panel is shown.
*/
public class SettingsPanel : MonoBehaviour
{
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;
    [Tooltip("Optional: turns the menu music on/off")]
    [SerializeField] private Toggle musicToggle;
    [SerializeField] private Toggle silhouetteToggle;
    [Tooltip("Optional: Dropdown - TextMeshPro. Leave empty in the pause menu")]
    [SerializeField] private TMP_Dropdown difficultyDropdown;

    private void OnEnable()
    {
        SetupSlider(musicSlider, GameSettings.MusicVolume, OnMusicVolumeChanged);
        SetupSlider(sfxSlider, GameSettings.SfxVolume, OnSfxVolumeChanged);

        if (musicToggle != null)
        {
            musicToggle.SetIsOnWithoutNotify(GameSettings.MusicEnabled);
            musicToggle.onValueChanged.AddListener(OnMusicEnabledChanged);
        }

        if (silhouetteToggle != null)
        {
            RefreshSilhouetteToggle();
            silhouetteToggle.onValueChanged.AddListener(OnSilhouetteModeChanged);
            GameSettings.Changed += RefreshSilhouetteToggle;
        }

        if (difficultyDropdown != null)
        {
            difficultyDropdown.ClearOptions();
            difficultyDropdown.AddOptions(new List<string>(Enum.GetNames(typeof(Difficulty))));
            difficultyDropdown.SetValueWithoutNotify((int)GameSettings.CurrentDifficulty);
            difficultyDropdown.onValueChanged.AddListener(OnDifficultyChanged);
        }
    }

    private void OnDisable()
    {
        if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(OnMusicVolumeChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxVolumeChanged);
        if (musicToggle != null) musicToggle.onValueChanged.RemoveListener(OnMusicEnabledChanged);
        if (difficultyDropdown != null) difficultyDropdown.onValueChanged.RemoveListener(OnDifficultyChanged);
        if (silhouetteToggle != null)
        {
            GameSettings.Changed -= RefreshSilhouetteToggle;
            silhouetteToggle.onValueChanged.RemoveListener(OnSilhouetteModeChanged);
        }

        PlayerPrefs.Save();
    }

    private static void SetupSlider(Slider slider, float value, UnityAction<float> onChanged)
    {
        if (slider == null)
            return;

        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(onChanged);
    }

    private void OnMusicVolumeChanged(float value) => GameSettings.MusicVolume = value;
    private void OnSfxVolumeChanged(float value) => GameSettings.SfxVolume = value;
    private void OnMusicEnabledChanged(bool isOn) => GameSettings.MusicEnabled = isOn;
    private void OnSilhouetteModeChanged(bool value) => GameSettings.SilhouetteMode = value;
    private void RefreshSilhouetteToggle() => silhouetteToggle.SetIsOnWithoutNotify(GameSettings.SilhouetteMode);
    private void OnDifficultyChanged(int index) => GameSettings.CurrentDifficulty = (Difficulty)index;
}
