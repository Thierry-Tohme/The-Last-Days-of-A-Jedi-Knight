using UnityEngine;
using UnityEngine.UI;

/// <summary>Title screen: new game, continue, controls and quit.</summary>
public class MainMenu : MonoBehaviour
{
    [SerializeField] GameObject mainPanel;
    [SerializeField] GameObject controlsPanel;
    [SerializeField] Button newGameButton;
    [SerializeField] Button continueButton;
    [SerializeField] Button controlsButton;
    [SerializeField] Button quitButton;
    [SerializeField] Button backButton;

    public Button NewGameButton => newGameButton;
    public Button ContinueButton => continueButton;

    void Start()
    {
        SceneFlow.EnsureEventSystem();
        foreach (Button b in new[] { newGameButton, continueButton, controlsButton, quitButton, backButton })
            b.onClick.AddListener(() => Sfx.Play(SoundId.UIButtonClick));
        newGameButton.onClick.AddListener(NewGame);
        continueButton.onClick.AddListener(() => SceneFlow.Load(SceneFlow.Levels[SceneFlow.HighestLevel]));
        controlsButton.onClick.AddListener(() => ShowControls(true));
        backButton.onClick.AddListener(() => ShowControls(false));
        quitButton.onClick.AddListener(Quit);
        continueButton.interactable = SceneFlow.HighestLevel > 0;
        if (!continueButton.interactable) continueButton.GetComponentInChildren<TMPro.TMP_Text>().alpha = 0.35f;
        ShowControls(false);
    }

    void NewGame()
    {
        SceneFlow.HighestLevel = 0;
        SceneFlow.Load(SceneFlow.Levels[0]);
    }

    void ShowControls(bool show)
    {
        mainPanel.SetActive(!show);
        controlsPanel.SetActive(show);
        (show ? backButton : continueButton.interactable ? continueButton : newGameButton).Select();
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
