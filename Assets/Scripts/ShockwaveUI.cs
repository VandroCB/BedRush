using UnityEngine;


// Shows an icon while the player holds a shockwave. Put it on an object that is always active (like the Canvas) and make the icon a child.
public class ShockwaveUI : MonoBehaviour
{
    [SerializeField] private PlayerPowerUps powerUps;
    [Tooltip("The icon (UI Image) to show while the player has a shockwave")]
    [SerializeField] private GameObject icon;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        icon.SetActive(powerUps.HasShockwave);
        powerUps.ShockwaveChanged += OnShockwaveChanged;
    }
    private void OnDestroy()
    {
        if (powerUps != null)
            powerUps.ShockwaveChanged -= OnShockwaveChanged;
    }
    // Update is called once per frame
    private void OnShockwaveChanged(bool hasShockwave)
    {
        icon.SetActive(hasShockwave);
    }
}
