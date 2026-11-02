using UnityEngine;

/*
Put one in each level scene. Plays the environment sound of that level in a loop (rain for now).
A different level can use a different clip.
*/
public class LevelAudio : MonoBehaviour
{
    [Tooltip("Environment sound that loops during the level (rain)")]
    [SerializeField] private AudioClip ambience;

    private void Start()
    {
        AudioManager.PlayAmbience(ambience);
    }

    private void OnDestroy()
    {
        AudioManager.StopAmbience();
    }
}
