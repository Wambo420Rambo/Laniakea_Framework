namespace Laniakea.Panels;

/// <summary>
/// Dialogs waiting to be shown, one at a time, oldest first, on top of
/// everything while the menu is open. Safe to add to from any thread.
/// </summary>
internal sealed class Modals
{
    internal sealed class Dialog
    {
        public Dialog(string title, Action<Ui, Action> body)
        {
            (Title, Body) = (title, body);
            Close = () => Closed = true;
        }

        public string Title { get; }
        public Action Close { get; }
        public Action<Ui, Action> Body { get; }
        public Ui? Ui;
        public float Height = 120f;
        public bool Closed;
    }

    private readonly object _lock = new();
    private readonly List<Dialog> _waiting = [];
    private volatile int _count;

    public void Show(string title, Action<Ui, Action> body)
    {
        lock (_lock)
        {
            _waiting.Add(new Dialog(title, body));
            _count = _waiting.Count;
        }
    }

    /// <summary>The dialog on screen now, if any (closed ones drop off).</summary>
    public Dialog? Current
    {
        get
        {
            if (_count == 0) return null;
            lock (_lock)
            {
                for (var i = _waiting.Count - 1; i >= 0; i--)
                    if (_waiting[i].Closed) _waiting.RemoveAt(i);
                _count = _waiting.Count;
                return _waiting.Count > 0 ? _waiting[0] : null;
            }
        }
    }

    /// <summary>How many dialogs are waiting or on screen.</summary>
    public int Count => _count;
}
