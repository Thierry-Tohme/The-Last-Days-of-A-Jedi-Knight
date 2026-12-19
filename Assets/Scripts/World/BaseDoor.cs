using UnityEngine;

/// <summary>Solid until the player arrives with every required memory chip.</summary>
[RequireComponent(typeof(Collider2D))]
public class BaseDoor : MonoBehaviour
{
    [SerializeField] Collider2D solid;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] Sprite openSprite;

    public bool IsOpen { get; private set; }

    float _nextHint;

    void OnTriggerStay2D(Collider2D other)
    {
        if (IsOpen || other.GetComponentInParent<PlayerStats>() == null) return;
        GameManager game = GameManager.Instance;
        if (game.HasAllChips)
        {
            IsOpen = true;
            solid.enabled = false;
            sprite.sprite = openSprite;
            Sfx.Play(SoundId.DoorOpen);
            Hint("SECURITY CODE ACCEPTED");
        }
        else if (Time.time >= _nextHint)
        {
            _nextHint = Time.time + 4f;
            Sfx.Play(SoundId.DoorLocked);
            Hint("GATE LOCKED: " + game.MemoryChips + "/" + game.MemoryChipsRequired + " MEMORY CHIPS");
        }
    }

    static void Hint(string text)
    {
        if (LevelFlow.Current != null) LevelFlow.Current.UI.ShowHint(text, 2.5f);
    }
}
