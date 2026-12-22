# Laniakea.MockMemory.Sample: a menu wired to a pretend memory hook

Shows how a menu, feature methods and "game memory" fit together, without any
game. Everything is simulated inside this one program:

- `MockProcess.cs` has the shape of an external tool's process class
  (`Attach`, `Read<T>`, `Write<T>`), but its "memory" is a dictionary from
  made-up addresses to values. No other process is opened, read or written.
- `MockGame.cs` is a pretend game living in that dictionary: players walk
  around, the local player loses health and fires.
- `GameHook.cs` has one mock method per feature: `Esp()`, `Aimbot()`,
  `Immortality()`, `NoRecoil()`, `InfiniteAmmo()`, `SpeedHack()`. Each reads or
  writes the fake memory and nothing else.
- `Settings.cs` is the menu; `Program.cs` connects it: `OnDraw` calls `Esp()`
  every frame, a hook thread calls the other features `TickRate` times a second.

```powershell
dotnet run --project samples/Laniakea.MockMemory.Sample
```

Things to try: turn on the Aimbot and watch the white crosshair circle pull
toward the nearest red box; turn on Immortality and the HP bar stops falling;
open the Memory page to see every mock read and write as it happens, and the
Log page for each feature switching on and off.
