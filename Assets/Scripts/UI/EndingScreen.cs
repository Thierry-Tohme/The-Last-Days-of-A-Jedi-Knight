using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Epilogue text typed out on black, one page at a time, then back to the main menu.</summary>
public class EndingScreen : MonoBehaviour
{
    [SerializeField] TMP_Text pageText;
    [SerializeField] CanvasGroup title;
    [SerializeField, TextArea] string[] pages = new string[0];
    [SerializeField] float fadeTime = 0.9f;
    [Tooltip("Letters typed per second.")]
    [SerializeField] float typingSpeed = 32f;
    [Tooltip("How long a page stays once it is fully typed.")]
    [SerializeField] float pageTime = 5f;
    [SerializeField] float titleTime = 5f;

    public int Page { get; private set; } = -1;

    IEnumerator Start()
    {
        var blips = new TypewriterBlips();
        pageText.alpha = 0f;
        title.alpha = 0f;
        yield return new WaitForSeconds(0.8f);
        for (int i = 0; i < pages.Length; i++)
        {
            Page = i;
            pageText.text = "";
            pageText.alpha = 1f;
            blips.Begin(pages[i]);
            // A key press finishes the page; the next one moves on.
            for (float t = 0f; t * typingSpeed < pages[i].Length && !SkipPressed(); t += Time.deltaTime)
            {
                int shown = Mathf.FloorToInt(t * typingSpeed);
                // The rest is there but transparent, so the centred lines stay put while typing.
                pageText.text = pages[i].Insert(shown, "<alpha=#00>");
                blips.Reveal(shown);
                yield return null;
            }
            pageText.text = pages[i];
            yield return null; // so the same press does not also skip the page
            yield return Hold(pageTime);
            for (float t = 0f; t < fadeTime; t += Time.deltaTime) { pageText.alpha = 1f - t / fadeTime; yield return null; }
            pageText.alpha = 0f;
        }
        for (float t = 0f; t < fadeTime; t += Time.deltaTime) { title.alpha = t / fadeTime; yield return null; }
        title.alpha = 1f;
        yield return Hold(titleTime);
        SceneFlow.Load(SceneFlow.MainMenu);
    }

    static IEnumerator Hold(float seconds)
    {
        for (float t = 0f; t < seconds && !SkipPressed(); t += Time.deltaTime) yield return null;
    }

    static bool SkipPressed() =>
        Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame ||
        Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame ||
        Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
}
