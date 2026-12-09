using System;

namespace Laniakea.Bridge
{
    /// <summary>How a bind works, as the menu sends it.</summary>
    public enum LinkBindMode
    {
        /// <summary>Active while the key is held.</summary>
        Hold,

        /// <summary>Each press switches it on or off.</summary>
        Toggle,

        /// <summary>Always active.</summary>
        Always,

        /// <summary>Never active.</summary>
        Off,
    }

    /// <summary>
    /// A <c>[Keybind]</c> value the menu sent: the key's name ("F", "Mouse4")
    /// and its mode. Read one with <see cref="LaniakeaLink.GetBind"/>.
    /// </summary>
    public readonly struct LinkBind
    {
        /// <summary>A bind with <paramref name="key"/> and <paramref name="mode"/>.</summary>
        public LinkBind(string key, LinkBindMode mode)
        {
            Key = key;
            Mode = mode;
        }

        /// <summary>The key's name on the wire ("F", "Mouse4"); compare it, or map it to the game's own key type.</summary>
        public string Key { get; }

        /// <summary>How the bind works.</summary>
        public LinkBindMode Mode { get; }

        /// <summary>Reads "Key:Mode" (or a key-only value from before modes were sent, as Hold).</summary>
        public static bool TryParse(string? text, out LinkBind bind)
        {
            bind = default;
            if (string.IsNullOrEmpty(text)) return false;
            var value = text!;
            var colon = value.LastIndexOf(':');
            if (colon <= 0)
            {
                bind = new LinkBind(value, LinkBindMode.Hold);
                return true;
            }

            if (!Enum.TryParse<LinkBindMode>(value.Substring(colon + 1), true, out var mode)) return false;
            bind = new LinkBind(value.Substring(0, colon), mode);
            return true;
        }

        /// <inheritdoc/>
        public override string ToString() => Key + ":" + Mode;
    }
}
