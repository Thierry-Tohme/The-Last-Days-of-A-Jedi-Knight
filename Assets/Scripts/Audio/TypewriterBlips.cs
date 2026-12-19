/// <summary>Plays a blip every few letters as text is revealed. Spaces and punctuation are silent.</summary>
public struct TypewriterBlips
{
    const int LettersPerBlip = 4;

    string _text;
    int _next, _letters;

    public void Begin(string text)
    {
        _text = text;
        _next = _letters = 0;
    }

    /// <summary>Call each frame with the number of characters now visible.</summary>
    public void Reveal(int shown)
    {
        if (_text == null) return;
        bool blip = false;
        for (; _next < shown && _next < _text.Length; _next++)
            if (char.IsLetterOrDigit(_text[_next]) && _letters++ % LettersPerBlip == 0) blip = true;
        if (blip) Sfx.Play(SoundId.DialogueBlip);
    }

    /// <summary>No more blips until the next line, e.g. when the player skips ahead.</summary>
    public void Stop() => _text = null;
}