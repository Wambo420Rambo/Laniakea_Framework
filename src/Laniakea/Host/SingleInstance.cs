using System.Security.Cryptography;
using System.Text;

namespace Laniakea.Host;

/// <summary>
/// One copy of an app at a time: a second start would draw a second menu
/// and both would write the same settings file. The app holds the returned
/// mutex while it runs and disposes it when it closes.
/// </summary>
internal static class SingleInstance
{
    /// <summary>The claimed mutex, or null if another copy of this app (same exe folder and name) is running.</summary>
    public static Mutex? TryClaim(string title) => TryClaim(title, RuntimeIdentity.Default);

    /// <inheritdoc cref="TryClaim(string)"/>
    public static Mutex? TryClaim(string title, RuntimeIdentity identity)
    {
        // Named after the exe folder and the app's stable key, so two different
        // apps don't block each other. The prefix stays the same across runs:
        // a random one would make every start look like the first copy.
        var key = identity.InstanceKey ?? identity.AppId ?? title;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AppContext.BaseDirectory + "|" + key)))[..16];
        var mutex = new Mutex(initiallyOwned: true, @"Local\" + identity.MutexPrefix + "-" + hash, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }

        return mutex;
    }
}
