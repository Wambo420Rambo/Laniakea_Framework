namespace Laniakea.Host;

// The app's translation of the text the menu draws (LaniakeaOptions.Translate).
internal sealed partial class LaniakeaContext
{
    private const int MaxRemembered = 4096;
    private readonly Dictionary<string, string> _translated = new(StringComparer.Ordinal);
    private Func<string, string?>? _translate;

    /// <summary>The app's <see cref="LaniakeaOptions.Translate"/>; setting it forgets earlier translations.</summary>
    public Func<string, string?>? Translate
    {
        get => _translate;
        set
        {
            _translate = value;
            lock (_translated) _translated.Clear();
        }
    }

    /// <summary><paramref name="text"/> as the app translates it; the text itself without a translation.</summary>
    public string Tr(string text)
    {
        if (_translate is not { } translate || text.Length == 0) return text;
        lock (_translated)
        {
            if (_translated.TryGetValue(text, out var known)) return known;
            string? result;
            try
            {
                result = translate(text);
            }
            catch (Exception)
            {
                result = null;
            }

            // Changing text (numbers, names) would fill this forever: start again past the limit.
            if (_translated.Count >= MaxRemembered) _translated.Clear();
            return _translated[text] = result ?? text;
        }
    }
}
