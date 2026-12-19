using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Shared parts of the final level's cutscene entrances: lighting, effects and camera.</summary>
public abstract class Entrance : MonoBehaviour
{
    [Header("Lighting")]
    [SerializeField] Light2D hallLight;
    [SerializeField, Range(0f, 1f)] protected float dimmed = 0.35f;

    [Header("Effects")]
    [SerializeField] protected GameObject gatherVfx;
    [SerializeField] protected GameObject blastVfx;
    [SerializeField] protected GameObject dustVfx;
    [SerializeField] GameObject ringVfx;
    [SerializeField] Color ringColor = Color.white;

    [Header("Sound")]
    [Tooltip("The sound object in the scene. Assign the clip on its Audio Source.")]
    [SerializeField] EntranceSfx sound;

    protected void PlaySound(SoundId fallback)
    {
        if (sound != null) sound.Play(fallback);
        else Sfx.Play(fallback);
    }

    protected void FadeOutSound(float seconds)
    {
        if (sound != null) sound.FadeOut(seconds);
    }

    protected CameraFollow2D View { get; private set; }

    protected virtual void Awake() => View = FindFirstObjectByType<CameraFollow2D>();

    protected float Brightness
    {
        get => hallLight.intensity;
        set => hallLight.intensity = value;
    }

    protected IEnumerator FadeLight(float to, float seconds)
    {
        float from = Brightness;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Brightness = Mathf.Lerp(from, to, t / seconds);
            yield return null;
        }
        Brightness = to;
    }

    protected static GameObject Fx(GameObject prefab, Vector2 position, float scale = 1f)
    {
        GameObject fx = Instantiate(prefab, position, Quaternion.identity);
        fx.transform.localScale = Vector3.one * scale;
        return fx;
    }

    /// <summary>Shockwave, dust, flash of light and camera shake.</summary>
    protected void Impact(Vector2 ground, float size, float shake)
    {
        Fx(ringVfx, ground + Vector2.up * 0.2f, size).GetComponent<SpriteRenderer>().color = ringColor;
        Fx(blastVfx, ground + Vector2.up * 0.6f);
        for (int i = -2; i <= 2; i++) Fx(dustVfx, ground + Vector2.right * (i * size * 0.35f), 2f);
        View.Shake(shake, 0.6f);
        Brightness = 1.7f;
        StartCoroutine(FadeLight(1f, 0.7f));
    }
}