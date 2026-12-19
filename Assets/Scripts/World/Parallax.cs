using UnityEngine;

/// <summary>Scrolls a repeating background slower than the level. The sprite must be at least three repeats wide.</summary>
[DefaultExecutionOrder(100)] // after the camera has moved
public class Parallax : MonoBehaviour
{
    [Tooltip("0 moves with the level, 1 stays fixed to the screen.")]
    [SerializeField, Range(0f, 1f)] float follow = 0.5f;
    [SerializeField] bool followVertically;
    [SerializeField] float repeatWidth = 20f;

    Transform _camera;
    float _startY;

    void Start()
    {
        _camera = Camera.main.transform;
        _startY = transform.position.y;
    }

    void LateUpdate()
    {
        Vector3 c = _camera.position;
        float scrolled = Mathf.Repeat(c.x * (1f - follow), repeatWidth);
        transform.position = new Vector3(c.x - scrolled, followVertically ? c.y : _startY, transform.position.z);
    }
}
