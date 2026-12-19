using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Everything drawn over the HUD: fade, title card, objective, hints, dialogue, pause and Game Over.</summary>
public class LevelUI : MonoBehaviour
{
    [SerializeField] Image fade;
    [SerializeField] Image card;
    [SerializeField] TMP_Text objectiveText;
    [SerializeField] TMP_Text hintText;
    [Tooltip("Dark boxes resized to fit the text, so it reads over bright skies.")]
    [SerializeField] Image objectiveBack;
    [SerializeField] Image hintBack;
    [SerializeField] GameObject dialogueBox;
    [SerializeField] TMP_Text speakerText;
    [SerializeField] TMP_Text dialogueText;
    [SerializeField] GameObject skipPrompt;
    [SerializeField] GameObject pausePanel;
    [SerializeField] GameObject gameOverPanel;
    [SerializeField] Button resumeButton;
    [SerializeField] Button retryButton;
    [SerializeField] Button[] restartButtons;
    [SerializeField] Button[] menuButtons;

    public Button ResumeButton => resumeButton;
    public Button RetryButton => retryButton;
    public Button[] RestartButtons => restartButtons;
    public Button[] MenuButtons => menuButtons;
    public bool IsPauseShown => pausePanel.activeSelf;
    public bool IsGameOverShown => gameOverPanel.activeSelf;
    public string Hint => hintText.gameObject.activeSelf ? hintText.text : "";

    float _hideHintAt;

    void Awake()
    {
        SetFade(1f); // levels open from black
        card.gameObject.SetActive(false);
        objectiveText.text = "";
        objectiveBack.enabled = false;
        HideHint();
        dialogueBox.SetActive(false);
        pausePanel.SetActive(false);
        gameOverPanel.SetActive(false);

        AddClick(resumeButton);
        AddClick(retryButton);
        foreach (Button b in restartButtons) AddClick(b);
        foreach (Button b in menuButtons) AddClick(b);
    }

    static void AddClick(Button button) => button.onClick.AddListener(() => Sfx.Play(SoundId.UIButtonClick));

    void Update()
    {
        if (hintText.gameObject.activeSelf && Time.time >= _hideHintAt) HideHint();
    }

    void HideHint()
    {
        hintText.gameObject.SetActive(false);
        hintBack.enabled = false;
    }

    static void Fit(Image back, TMP_Text text)
    {
        text.ForceMeshUpdate();
        back.enabled = text.text.Length > 0;
        back.rectTransform.sizeDelta = (Vector2)text.textBounds.size + new Vector2(12f, 8f);
    }

    public void ShowCard(bool show) => card.gameObject.SetActive(show);

    public void SetObjective(string text)
    {
        if (objectiveText.text == text) return;
        objectiveText.text = text;
        Fit(objectiveBack, objectiveText);
    }

    public void ShowHint(string text, float seconds)
    {
        hintText.text = text;
        hintText.gameObject.SetActive(true);
        Fit(hintBack, hintText);
        _hideHintAt = Time.time + seconds;
    }

    public void ShowDialogue(string speaker, string text, bool skippable)
    {
        dialogueBox.SetActive(true);
        skipPrompt.SetActive(skippable);
        speakerText.text = speaker;
        dialogueText.text = text;
        dialogueText.maxVisibleCharacters = 0;
    }

    public void RevealDialogue(int characters) => dialogueText.maxVisibleCharacters = characters;
    public void HideDialogue() => dialogueBox.SetActive(false);

    public void ShowPause(bool show) => ShowPanel(pausePanel, show, resumeButton);

    public void ShowGameOver(bool show)
    {
        HideHint();
        ShowPanel(gameOverPanel, show, retryButton);
    }

    static void ShowPanel(GameObject panel, bool show, Button first)
    {
        panel.SetActive(show);
        if (show) first.Select(); // so keyboard and gamepad can navigate
    }

    public IEnumerator FadeTo(float alpha, float seconds)
    {
        float from = fade.color.a;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            SetFade(Mathf.Lerp(from, alpha, t / seconds));
            yield return null;
        }
        SetFade(alpha);
    }

    void SetFade(float alpha)
    {
        fade.color = new Color(0f, 0f, 0f, alpha);
        fade.enabled = alpha > 0f;
    }
}
