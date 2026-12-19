using UnityEngine;

/// <summary>Shows a tutorial hint the first time the player passes.</summary>
[RequireComponent(typeof(Collider2D))]
public class HintTrigger : MonoBehaviour
{
    [SerializeField, TextArea] string message;
    [SerializeField] float seconds = 5f;

    bool _shown;

    // Stay, so a hint at the starting point waits for the intro to finish.
    void OnTriggerStay2D(Collider2D other)
    {
        LevelFlow flow = LevelFlow.Current;
        if (_shown || flow == null || !flow.IsPlaying || other.GetComponentInParent<PlayerStats>() == null) return;
        _shown = true;
        flow.UI.ShowHint(message, seconds);
    }
}
