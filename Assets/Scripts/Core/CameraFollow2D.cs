using UnityEngine;

/// <summary>Smooth-damped orthographic follow with look-ahead, clamped so the view never leaves the level bounds.</summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] Vector2 offset = new Vector2(0f, 1.5f);
    [SerializeField] float smoothTime = 0.18f;

    [Header("Look-ahead")]
    [SerializeField] float lookAheadDistance = 2f;
    [SerializeField] float lookAheadSmoothTime = 0.45f;
    [SerializeField] float lookAheadMinSpeed = 0.5f;

    [Header("Level bounds (world units, edges of the visible area)")]
    [SerializeField] bool useBounds = true;
    [SerializeField] Vector2 minBounds = new Vector2(0f, 0f);
    [SerializeField] Vector2 maxBounds = new Vector2(60f, 14f);

    Camera _camera;
    Rigidbody2D _targetBody;
    Vector2 _velocity, _shaken;
    float _shakeStrength, _shakeTime, _shakeLeft;
    float _lookAhead, _lookAheadGoal, _lookAheadVelocity;

    /// <summary>Extra sideways look used by cutscenes; 0 in normal play.</summary>
    public float CutsceneLook { get; set; }

    public void Shake(float strength, float seconds)
    {
        _shakeStrength = strength;
        _shakeTime = _shakeLeft = seconds;
    }

    void Awake() => _camera = GetComponent<Camera>();

    void Start()
    {
        if (target == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) target = player.transform;
        }
        SetTarget(target);
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        _targetBody = target != null ? target.GetComponent<Rigidbody2D>() : null;
        SnapToTarget();
    }

    public void SetBounds(Vector2 min, Vector2 max)
    {
        minBounds = min;
        maxBounds = max;
        useBounds = true;
    }

    /// <summary>Jump straight to the target, e.g. after a respawn.</summary>
    public void SnapToTarget()
    {
        if (target == null) return;
        _velocity = _shaken = Vector2.zero;
        _shakeLeft = 0f;
        _lookAhead = _lookAheadGoal = _lookAheadVelocity = 0f;
        Place(Clamp((Vector2)target.position + offset));
    }

    void LateUpdate()
    {
        if (target == null) return;

        // Keep the last direction while standing still, so stopping doesn't drag the view back.
        if (_targetBody != null && Mathf.Abs(_targetBody.linearVelocity.x) > lookAheadMinSpeed)
            _lookAheadGoal = Mathf.Sign(_targetBody.linearVelocity.x) * lookAheadDistance;
        _lookAhead = Mathf.SmoothDamp(_lookAhead, _lookAheadGoal, ref _lookAheadVelocity, lookAheadSmoothTime);

        Vector2 goal = Clamp((Vector2)target.position + offset + Vector2.right * (_lookAhead + CutsceneLook));
        Vector2 p = Clamp(Vector2.SmoothDamp((Vector2)transform.position - _shaken, goal, ref _velocity, smoothTime));
        if (Time.deltaTime > 0f)
        {
            _shaken = Vector2.zero;
            if (_shakeLeft > 0f)
            {
                _shaken = Clamp(p + Random.insideUnitCircle * (_shakeStrength * _shakeLeft / _shakeTime)) - p;
                _shakeLeft -= Time.deltaTime;
            }
        }
        Place(p + _shaken);
    }

    void Place(Vector2 p) => transform.position = new Vector3(p.x, p.y, transform.position.z);

    Vector2 Clamp(Vector2 p)
    {
        if (!useBounds) return p;
        float halfHeight = _camera.orthographicSize, halfWidth = halfHeight * _camera.aspect;
        return new Vector2(ClampAxis(p.x, minBounds.x, maxBounds.x, halfWidth), ClampAxis(p.y, minBounds.y, maxBounds.y, halfHeight));
    }

    // Centres the view when the level is smaller than the screen on that axis.
    static float ClampAxis(float v, float min, float max, float half) =>
        max - min <= half * 2f ? (min + max) * 0.5f : Mathf.Clamp(v, min + half, max - half);

    void OnDrawGizmosSelected()
    {
        if (!useBounds) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube((minBounds + maxBounds) * 0.5f, maxBounds - minBounds);
    }
}
