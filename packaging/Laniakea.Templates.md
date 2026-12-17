# Laniakea.Templates

`dotnet new` templates for [Laniakea UI](https://www.nuget.org/packages/Laniakea),
overlay menus for Windows games and tools built from one C# class.

```
dotnet new install Laniakea.Templates
dotnet new laniakea -n MyMod
cd MyMod
dotnet run
```

`laniakea` creates a working overlay menu: one settings class, one page and one
HUD panel. Press **Insert** to show and hide it. **End** exits the app.
Without a target, the keys work across applications.

Use `dotnet new laniakea -n MyMod --languageSwitch` for an English/German
selector. The language changes while the menu runs and is saved locally.
Extend the starter dictionary in `Program.cs` for the rest of the interface.

Needs the .NET 10 SDK and Windows x64. Windows 11 is the baseline; see
[Installation](https://wambo420rambo.github.io/Laniakea_Framework/getting-started/installation#what-you-need)
for supported Windows 10 exceptions. Documentation:
<https://wambo420rambo.github.io/Laniakea_Framework/>. MIT licensed.
