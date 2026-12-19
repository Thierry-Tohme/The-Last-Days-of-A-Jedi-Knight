using UnityEngine;

/// <summary>
/// The exit portal's opening burst, which runs straight into a hum that fades with distance from Azur.
/// Goes on the portal object that LevelExit switches on when the exit opens and off when Azur enters.
/// Make the two clips with Tools/split_portal.py.
/// </summary>
public class PortalSound : MonoBehaviour
{
    const double StartDelay = 0.1; // both clips need a moment to be scheduled exactly
    const float BlendTime = 1f;

    [SerializeField] AudioClip introClip;
    [SerializeField] AudioClip loopClip;
    [Tooltip("Overall level. The distance scale is multiplied by this.")]
    [SerializeField, Range(0f, 1f)] float volume = 1f;
    [Tooltip("Full volume within this many units of the portal.")]
    [SerializeField] float nearDistance = 2f;
    [Tooltip("Quietest from this many units away.")]
    [SerializeField] float farDistance = 14f;
    [SerializeField, Range(0f, 1f)] float farScale = 0.2f;

    AudioSource _intro, _loop;
    Transform _azur;
    double _loopStart, _introLeft;
    bool _started, _paused;

    void Awake()
    {
        _intro = NewSource(introClip, false);
        _loop = NewSource(loopClip, true);
        _azur = FindFirstObjectByType<PlayerController>().transform;
    }

    AudioSource NewSource(AudioClip clip, bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.loop = loop;
        source.spatialBlend = 0f;
        return source;
    }

    // This object is only active while the portal is open, so the sound always matches what the player sees.
    void Update()
    {
        if (!_started)
        {
            _started = true;
            double start = AudioSettings.dspTime + StartDelay;
            _loopStart = start + (double)introClip.samples / introClip.frequency; // exact, unlike clip.length
            _intro.PlayScheduled(start);
            _loop.PlayScheduled(_loopStart);
        }
        FollowPause();

        float distance = Vector2.Distance(transform.position, _azur.position);
        float scale = Mathf.Lerp(1f, farScale, Mathf.InverseLerp(nearDistance, farDistance, distance));
        _loop.volume = volume * scale;
        // The burst plays at full level, then eases to the hum's level so the join can't be heard.
        float left = introClip.length - _intro.time;
        _intro.volume = volume * Mathf.Lerp(scale, 1f, left / BlendTime);
    }

    /// <summary>Pauses with the game. A hum still waiting for the intro is scheduled again afterwards.</summary>
    void FollowPause()
    {
        bool paused = Time.timeScale == 0f;
        if (paused == _paused) return;
        _paused = paused;
        if (paused)
        {
            _introLeft = _loopStart - AudioSettings.dspTime;
            _intro.Pause();
            if (_introLeft > 0) _loop.Stop();
            else _loop.Pause();
        }
        else
        {
            _intro.UnPause();
            if (_introLeft > 0)
            {
                _loopStart = AudioSettings.dspTime + _introLeft;
                _loop.PlayScheduled(_loopStart);
            }
            else _loop.UnPause();
        }
    }

    // Azur entered, or the scene is unloading. What can be heard fades out over the music crossfade time.
    void OnDisable()
    {
        MusicManager.FadeOut(_intro);
        MusicManager.FadeOut(_loop);
        _started = _paused = false;
    }
}
