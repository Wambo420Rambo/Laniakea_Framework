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
        if (Translate is null) return CultureInfo.InvariantCulture;
        var name = Tr("@culture");
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith('@')) return CultureInfo.InvariantCulture;
        try { return CultureInfo.GetCultureInfo(name); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }

    internal int LanguageVersion { get; private set; }
    private readonly Dictionary<string, string> _headings = new(StringComparer.Ordinal);

    internal string Heading(string original, string fallback)
    {
        if (Translate is null) return fallback;
        if (_headings.TryGetValue(original, out var heading)) return heading;
        var translated = Tr(original);
        if (translated == original) translated = Tr(fallback);
        if (_headings.Count >= MaxRemembered) _headings.Clear();
        return _headings[original] = translated.ToUpper(DisplayCulture);
    }

    /// <summary>The app's <see cref="LaniakeaOptions.Translate"/>; setting it forgets earlier translations.</summary>
    public Func<string, string?>? Translate
    {
        get
        {
            lock (_translated) return _translate;
        }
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
        if (text.Length == 0) return text;

        Func<string, string?>? translate;
        int version;
        lock (_translated)
        {
            translate = _translate;
            if (translate is null) return text;
            if (_translated.TryGetValue(text, out var known)) return known;
            version = LanguageVersion;
        }

        // User code runs outside the lock: a slow or blocking translator must
        // not hold up other callers, and it may itself call Translate.
        string? result;
        Exception? failure = null;
        try
        {
            result = translate(text);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            result = null;
            failure = error;
        }

        string shown;
        var report = false;
        lock (_translated)
        {
            // The translator changed while the callback ran: this result belongs
            // to the old language and must not enter the new cache.
            if (LanguageVersion != version) return result ?? text;
            if (failure is not null && !_reportedTranslationError)
            {
                _reportedTranslationError = true;
                report = true;
            }
            // Changing text (numbers, names) would fill this forever: start again past the limit.
            if (_translated.Count >= MaxRemembered) _translated.Clear();
            shown = _translated[text] = result ?? text;
        }

        if (report)
        {
            try
            {
                Faults.Logged?.Invoke("Translation failed. Original text shown", failure!);
            }
            catch (Exception)
            {
                // A broken error log must not turn a failed translation into a crash.
            }
        }
        return shown;
    }
}
