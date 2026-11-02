using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/*
One button of the level selection. The thumbnail Image covers the whole button
and is the Button's Target Graphic. Locked levels show the thumbnail darkened
(see LockedLevelBrightness in GameConfig.txt) and can't be clicked.
*/
[RequireComponent(typeof(Button))]
public class LevelButton : MonoBehaviour
{
    [Tooltip("Image that covers the whole button")]
    [SerializeField] private Image thumbnail;
    [SerializeField] private TMP_Text title;
    [Tooltip("Optional: an object (padlock icon) shown only while the level is locked")]
    [SerializeField] private GameObject lockedIcon;

    public void Setup(string levelTitle, Sprite levelThumbnail, bool unlocked, Action onClick)
    {
        Button button = GetComponent<Button>();

        title.text = levelTitle;
        thumbnail.sprite = levelThumbnail;

        // The Image colour multiplies every pixel of the picture, so using the same value for
        // red, green and blue lowers the brightness evenly (1 = normal, 0 = black).
        float brightness = unlocked ? 1f : Mathf.Clamp01(GameConfig.LockedLevelBrightness);
        thumbnail.color = new Color(brightness, brightness, brightness, 1f);

        if (lockedIcon != null)
            lockedIcon.SetActive(!unlocked);

        // The default "disabled" tint is see-through; keep a locked button fully visible.
        ColorBlock colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;

        button.interactable = unlocked;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => onClick());
    }
}
