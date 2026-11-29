using UnityEngine;
using UnityEngine.Rendering;

public class PauseBlurEffect : MonoBehaviour
{
    public Volume pauseVolume;
    public float fadeSpeed = 4f;

    void Update()
    {
        float target = PauseMenu.isPaused ? 1f : 0f;

        pauseVolume.weight = Mathf.MoveTowards(
            pauseVolume.weight, target, fadeSpeed * Time.unscaledDeltaTime);
    }
}