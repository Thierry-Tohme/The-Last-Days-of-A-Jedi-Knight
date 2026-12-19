using UnityEngine;

/// <summary>Vader's thrown saber: flies out, turns at its limit or a wall, and returns to his hand.</summary>
public class ThrownSaber : MonoBehaviour
{
    [SerializeField] float speed = 11f;
    [SerializeField] float hitRadius = 0.6f;
    [SerializeField] float extraBlockCost = 5f;
    [SerializeField] float spinDegreesPerSecond = 1300f;

    BossVader _owner;
    PlayerStats _player;
    AudioSource _spinSound;
    float _direction, _distanceLeft, _damage;
    bool _returning, _hitThisLeg;

    public void Throw(BossVader owner, int direction, float distance, float damage)
    {
        _owner = owner;
        _direction = direction;
        _distanceLeft = distance;
        _damage = damage;
        _player = FindFirstObjectByType<PlayerStats>();
        Destroy(gameObject, 6f);

        _spinSound = gameObject.AddComponent<AudioSource>();
        _spinSound.playOnAwake = false;
        Sfx.PlayLoop(SoundId.BossSaberThrow, _spinSound);
    }

    // Also runs when the saber is caught or destroyed.
    void OnDisable()
    {
        if (_spinSound != null) _spinSound.Stop();
    }

    void Update()
    {
        if (_owner == null)
        {
            if (_spinSound != null) _spinSound.Stop();
            return;
        }
        if (Time.timeScale == 0f) _spinSound.Pause();
        else _spinSound.UnPause();

        transform.Rotate(0f, 0f, -spinDegreesPerSecond * Time.deltaTime);
        float step = speed * Time.deltaTime;
        if (!_returning)
        {
            transform.position += Vector3.right * (_direction * step);
            _distanceLeft -= step;
            if (_distanceLeft <= 0f || Physics2D.OverlapCircle(transform.position, 0.2f, GameLayers.GroundMask)) TurnBack(false);
        }
        else
        {
            transform.position = Vector2.MoveTowards(transform.position, _owner.Hand, step);
            if (Vector2.Distance(transform.position, _owner.Hand) < 0.3f)
            {
                Destroy(gameObject);
                return;
            }
        }

        if (_hitThisLeg || _owner.Sparing || !Physics2D.OverlapCircle(transform.position, hitRadius, GameLayers.PlayerMask)) return;
        HitResult result = _player.TakeDamage(new DamageInfo
        {
            Amount = _damage, Knockback = 5f, ExtraBlockCost = extraBlockCost, Source = _owner.gameObject,
            Direction = new Vector2(_returning ? Mathf.Sign(_owner.Hand.x - transform.position.x) : _direction, 0f)
        });
        if (result == HitResult.Ignored) return;
        _hitThisLeg = true;
        if (result == HitResult.Blocked && !_returning) TurnBack(true);
    }

    /// <param name="harmless">A blocked throw can't hit again on the way home.</param>
    void TurnBack(bool harmless)
    {
        _returning = true;
        _hitThisLeg = harmless;
    }
}
