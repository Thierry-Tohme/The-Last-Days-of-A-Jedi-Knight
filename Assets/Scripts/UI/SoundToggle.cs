using UnityEngine;
using UnityEngine.UI;

/// <summary>Button that mutes or unmutes all sound and remembers the choice.</summary>
[RequireComponent(typeof(Button), typeof(Image))]
public class SoundToggle : MonoBehaviour
{
    const string Key = "SoundMuted";

    [SerializeField] Sprite onIcon;
    [SerializeField] Sprite offIcon;

    // Applied at launch, so levels played directly respect the setting too.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply() => AudioListener.volume = PlayerPrefs.GetInt(Key, 0) == 1 ? 0f : 1f;

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
        Refresh();
    }

    void Toggle()
    {
        PlayerPrefs.SetInt(Key, 1 - PlayerPrefs.GetInt(Key, 0));
        PlayerPrefs.Save();
        Apply();
        Refresh();
        Sfx.Play(SoundId.UIButtonClick);
    }

    void Refresh() => GetComponent<Image>().sprite = AudioListener.volume > 0f ? onIcon : offIcon;
}
