using System.Globalization;

namespace Laniakea.Host;

// The app's translation of the text the menu draws (LaniakeaOptions.Translate).
internal sealed partial class LaniakeaContext
{
    private const int MaxRemembered = 4096;
    private readonly Dictionary<string, string> _translated = new(StringComparer.Ordinal);
    private Func<string, string?>? _translate;
    private CultureInfo? _culture;
    private bool _reportedTranslationError;
    internal CultureInfo DisplayCulture => _culture ??= ResolveCulture();

    // App-local formatting. Do not change the process or host thread culture.
    private CultureInfo ResolveCulture()
    {
        if (_translate is null) return CultureInfo.InvariantCulture;
        var name = Tr("@culture");
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith('@')) return CultureInfo.InvariantCulture;
        try { return CultureInfo.GetCultureInfo(name); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }

    internal int LanguageVersion { get; private set; }
    private readonly Dictionary<string, string> _headings = new(StringComparer.Ordinal);

    internal string Heading(string original, string fallback)
    {
        if (_translate is null) return fallback;
        if (_headings.TryGetValue(original, out var heading)) return heading;
        var translated = Tr(original);
        if (translated == original) translated = Tr(fallback);
        if (_headings.Count >= MaxRemembered) _headings.Clear();
        return _headings[original] = translated.ToUpper(DisplayCulture);
    }

    /// <summary>The app's <see cref="LaniakeaOptions.Translate"/>; setting it forgets earlier translations.</summary>
    public Func<string, string?>? Translate
    {
        get => _translate;
        set
        {
            lock (_translated)
            {
                _translate = value;
                _translated.Clear();
                _headings.Clear();
                LanguageVersion++;
                _culture = null;
                _reportedTranslationError = false;
            }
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
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                if (!_reportedTranslationError)
                {
                    _reportedTranslationError = true;
                    Faults.Logged?.Invoke("Translation failed. Original text shown", error);
                }
                result = null;
            }

            // Changing text (numbers, names) would fill this forever: start again past the limit.
            if (_translated.Count >= MaxRemembered) _translated.Clear();
            return _translated[text] = result ?? text;
        }
    }
}
