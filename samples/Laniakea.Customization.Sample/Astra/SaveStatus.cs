namespace Laniakea.Customization.Astra;

/// <summary>When the settings file was last written, as text for the Overview page.</summary>
public sealed class SaveStatus(string? path)
{
    private const long CheckEveryMilliseconds = 1000;

    private string _text = "Not saved";
    private long _nextCheck;

    /// <summary>"Not saved", or the time of the last save. A label reads it every frame, so the file is looked at once a second.</summary>
    public string Text
    {
        get
        {
            var now = Environment.TickCount64;
            if (path is null || now < _nextCheck) return _text;
            _nextCheck = now + CheckEveryMilliseconds;
            return _text = File.Exists(path) ? File.GetLastWriteTime(path).ToString("HH:mm:ss") : "Not saved";
        }
    }
}
