using UnityEngine;

/// <summary>Place one in each level scene to declare which abilities are unlocked and how many chips are needed.</summary>
[DefaultExecutionOrder(-100)]
public class LevelSettings : MonoBehaviour
{
    [SerializeField] bool blasterUnlocked;
    [SerializeField] bool doubleJumpUnlocked;
    [SerializeField, Min(0)] int memoryChipsRequired;

    void Awake() => GameManager.Instance.BeginLevel(blasterUnlocked, doubleJumpUnlocked, memoryChipsRequired);
}
