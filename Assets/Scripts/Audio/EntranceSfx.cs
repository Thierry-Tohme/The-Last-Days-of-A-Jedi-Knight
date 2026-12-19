using System.Collections;
using UnityEngine;

/// <summary>
/// A cutscene sound in the scene. Assign the clip on the Audio Source; without one, the Sound Library's clip plays.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class EntranceSfx : MonoBehaviour
{
    AudioSource _source;
    bool _paused;

    void Awake() => _source = GetComponent<AudioSource>();

    public void Play(SoundId fallback)
    {
        if (_source.clip != null) _source.Play();
        else Sfx.Play(fallback);
    }

    public void FadeOut(float seconds)
    {
        if (_source == null || !_source.isPlaying) return;
        if (isActiveAndEnabled) StartCoroutine(Fade(seconds));
        else _source.Stop();
    }

    IEnumerator Fade(float seconds)
    {
        float volume = _source.volume;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            _source.volume = volume * (1f - t / seconds);
            yield return null;
        }
        _source.Stop();
        _source.volume = volume;
    }

    // Stay in step with the cutscene when the game is paused.
    void Update()
    {
        bool paused = Time.timeScale == 0f;
        if (paused == _paused) return;
        _paused = paused;
        if (paused) _source.Pause();
        else _source.UnPause();
    }
}