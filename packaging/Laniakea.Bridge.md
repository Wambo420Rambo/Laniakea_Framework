# Laniakea.Bridge

**The game side of a Laniakea UI menu.** Your mod or plugin inside the game
connects to the Laniakea UI menu, which runs as its own process, over a named
pipe. Read the menu's settings, run its buttons, publish values and notes.

- `netstandard2.0`, **no dependencies**: loads in BepInEx 5/6 (Mono and
  IL2CPP), Mono, .NET Framework and .NET 6+.
- Every `Get` returns its fallback while the menu is not connected, so the game
  never waits on the menu.
- `Set` and `Publish` format values on the calling thread. Use small snapshots;
  oversized collection JSON or values that throw during formatting are skipped
  and logged without disconnecting.

```
dotnet add package Laniakea.Bridge
```

```csharp
using Laniakea.Bridge;

var link = LaniakeaLink.Connect("MyGame");      // same name as menu.OpenBridge("MyGame")
link.On("AddGold", () => Gold += 100);           // a [Button] in the menu
var immortality = link.Setting("Immortality", false);    // a handle: no lookup or parsing per frame

// every frame, on the game thread:
link.Poll();
if (immortality.Value) Health = MaxHealth;
link.Publish("Enemies", enemies.Count);

// on unload:
link.Dispose();
```

The menu side is the [`Laniakea`](https://www.nuget.org/packages/Laniakea)
package. The step-by-step BepInEx tutorial is at
<https://wambo420rambo.github.io/Laniakea_Framework/getting-started/bepinex>,
and the full bridge reference is at
<https://wambo420rambo.github.io/Laniakea_Framework/bridge/overview>. MIT licensed.
