---
title: Performance
description: What Laniakea UI costs per frame, and the fast way to read and change settings, hand data to OnDraw and keep code pages allocation-free.
---

# Performance

<p className="ref-header">Namespace <code>Laniakea</code> · <code>src/Laniakea/Api/Setting.cs</code>, <code>src/Laniakea/Api/Shared.cs</code>, <code>src/Laniakea/Api/Saved.cs</code></p>

The framework is built to add as little work as possible while a game runs. In
the headless test app, the framework's own drawing and the test code page
**allocate nothing per frame** once warmed up, and the tests fail if framework
code adds per-frame garbage (`PerformanceTests`, `CodePageTests`). Application
code can still allocate: the sample menu's `Overlay` page allocates about
40 B/frame for its `Uptime` label (the test allows up to 64 B/frame there), and
the custom Astra and Wayfinder sample pages allocate 416-1472 B/frame in their
own drawing code. This page lists the patterns that keep *your* side of it just
as cheap.

The repository also ships `tools/Laniakea.Benchmarks`: it measures the hidden,
open and 1,000-row menus, both custom sample menus (Astra and Wayfinder),
headless and on a real overlay, plus Bridge latency and offered rates. The
recorded numbers (with date and test setup) are in the
[README](https://github.com/Wambo420Rambo/Laniakea_Framework#performance);
the full run is in
[PERFORMANCE.md](https://github.com/Wambo420Rambo/Laniakea_Framework/blob/main/PERFORMANCE.md).

## Reading settings

| Need | Do | Cost |
|---|---|---|
| One `bool`, `int`, `float` or `Key` | Read the field when the latest value is sufficient, for example `settings.Esp`. | An individual field read, not a frame boundary. |
| Larger values (`Vector4`, `Bind`), collections, or several values that must agree | Read `menu.Snapshot()` and treat it as read-only. | A frame snapshot is refreshed when something changed and reused until then. |
| Whether anything changed | Compare `menu.Version` with the last one you saw | One read. |

Assigning a larger live field to a local does not make the read atomic. A local
list variable would still point at the same mutable list. See
[Threads](./menu-app.mdx#threads) for the full rules.

## Changing settings from a loop

`menu.Set(s => s.Fov, v)` looks the member up from the expression on each
call. From a game loop, look it up once:

```csharp
var fov = menu.Setting(s => s.Fov);   // once
// every tick:
fov.Set(zoomed ? 30f : 90f);           // no lookup, no expression
```

Every `Set` is queued and applied between frames on the menu thread, so many
calls in one frame cost one check. See
[A setting handle for hot paths](./menu-app.mdx#a-setting-handle-for-hot-paths).

`menu.Set(s => { ... })` with a block is different: it can change anything,
so afterwards it checks every row of the menu for a change. That is fine for a
button or a hotkey, but not every frame on a big menu. If it runs more than
120 times in a second, the [log](./log.mdx) says so once (WARN) and names the
cheap form to use instead.

## Handing data to `OnDraw`

Build the data on your own thread and publish it with `Shared<T>`; the draw
reads the latest object without a lock:

```csharp
var targets = new Shared<List<Target>>([]);
targets.Publish(FindTargets());               // your thread: a NEW list each time
foreach (var t in targets.Latest) draw.Circle(t.Screen, 4, colour);   // OnDraw
```

Don't change an object after publishing it. `Age` tells you how old the
latest one is, so stale data can be hidden. See
[`Shared<T>`](../custom-components/extension-api.mdx#sharedt).

## Code pages and custom controls

- A code page runs every frame on the menu thread: no waiting, no file or
  network work there. Do slow work elsewhere and publish the result.
- Keep strings out of the frame: `TextCache<T>` remembers the text for the
  last value, so drawing the same number every frame makes no new string.
- `Saved<T>` is safe from any thread (a short lock); setting the same value
  again does nothing, and only a real change marks the file to be saved.
- `ui.Table` sorts again when a title is clicked, the row count changes, or
  every quarter second, not every frame.

## Things that happen once

| Work | When |
|---|---|
| Reading the settings class | At `Create`. |
| Search index | When pages change. |
| Row list for `Set` and the bridge | When pages change. |
| Pictures | On first use; kept on the GPU, read again when the file changes. |
| Sounds | Decoded on first play (or `Sound.Preload`), kept up to about 64 MB. |
| Fonts | When the scale or theme sizes change, after a short pause. |
| Saving | 500 ms after the last change, written on a background thread. |
| Shaders | Never: the overlay's two shaders ship precompiled. |
| Sound thread | Wakes only while a sound plays; silent, it sleeps until the next `Play`. |

## Trimming and Native AOT

The Laniakea package comes with a source generator; there is nothing to install
or mark. When your app compiles, it describes every settings class (a class
with Laniakea UI attributes on its members) and the plain classes its saved members
hold: the members, their attributes, typed code to read, write and call them,
the constructor and the JSON metadata. The menu uses that instead of
reflection, so the app can be published trimmed or with Native AOT:

```
dotnet publish -c Release -r win-x64 -p:PublishAot=true
```

The settings file looks the same either way: the generated JSON metadata
writes exactly what `System.Text.Json` reflection wrote, so files and configs
from older builds load unchanged.

What the generator covers:

- Settings classes, also with a generic base class (`class Aim : Base<int>`),
  `init` setters and `required` members.
- Saved values: numbers, `bool`, `string`, enums, `DateTime`, `DateOnly`,
  `TimeOnly`, `TimeSpan`, `Guid`, `Vector2/3/4`, `Quaternion`, any nullable of
  those (`long?`, `Speed?`, `Vector2?`), classes and records (a public
  parameterless constructor, or exactly one public constructor), and
  `List<T>`, `T[]`, `Queue<T>`, `HashSet<T>`, `IList<T>`, `IReadOnlyList<T>`,
  `ICollection<T>`, `ISet<T>`, `IEnumerable<T>`, `Dictionary<K, V>`,
  `IDictionary<K, V>` and `IReadOnlyDictionary<K, V>` of those.
- `menu.Saved<T>(...)` and `Control<T>` of any of these types.
- Framework-owned saved values (panel/watermark/notification places) have
  hand-written JSON metadata, so a trimmed or Native AOT app does not need
  reflection for them either.

### Reflection fallback

A normal build still falls back to reflection for anything the generator
didn't describe, so nothing changes for it. A trimmed or Native AOT publish
switches that off: the package sets the runtime switch
`Laniakea.ReflectionFallback` to `false` there, and the trimmer removes the
reflection code. Instead of a half-empty menu or a value that silently isn't
saved, the menu stops at start-up with an error that names the class or the
member and says what to change.

To try this without publishing, put this in the app's project file:

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="Laniakea.ReflectionFallback" Value="false" />
</ItemGroup>
```

When you build with trimming or Native AOT, warning LUI007 points to direct
menu calls whose known settings root cannot be described by the generator.
It can see a concrete object constructed in the call, but it does not trace
which concrete object an abstract or interface variable holds. It also
cannot tell whether a referenced assembly shipped a generated registration
for an external settings class. Build that assembly with the generator and
check that the menu opens in the published app. The warning does not cover
every unsupported saved member type.

LUI008 checks generic containers and array ranks on `[Saved]`
members and direct `menu.Saved` calls, including nested collection arguments.
It follows public fields and properties of supported local data classes and
records, skips unconditional `[JsonIgnore]` members and flags custom structs
without generated support.
It cannot prove that every property of a record is serializable or determine
the concrete type supplied to a generic helper. With reflection disabled,
registering a saved key whose type has no metadata raises
`NotSupportedException` with that key. Test the published app with real data.

For a recent-items queue, assign a new value so the change is tracked.
Editing the existing queue in place does not call the saved value setter.

```csharp
var recent = menu.Saved("recent", new Queue<string>());
var next = new Queue<string>(recent.Value);
next.Enqueue("Settings");
while (next.Count > 10) next.Dequeue();
recent.Value = next;
```

What still needs the fallback:

| Needs reflection | Instead |
| --- | --- |
| A settings class the generated code can't name: a `private` nested class, a generic class, a struct. | Make it `public` or `internal`, non-generic. |
| An `init` property with a Laniakea UI attribute in a generic base class. | Use `set`. |
| A saved class using `System.Text.Json` attributes other than `[JsonIgnore]` and `[JsonPropertyName]` (for example `[JsonInclude]`, `[JsonConverter]`, `[JsonConstructor]`), or with more than one public constructor and none without parameters. | Drop the attribute, or give the class a public parameterless constructor. |
| A saved value of another type (for example `Stack<T>`, a tuple, a struct of your own). | Use one of the types above, or override `ToJson` and `FromJson` in your control. |

When a settings class derives from a type in another
assembly, build that assembly with the generator as well if a base-class
setting uses a private `OnChange` method. The menu can use generated callbacks
from the base assembly; normal builds can fall back to reflection. In a
trimmed build, an inaccessible callback without a generated descriptor fails
at startup. Use an accessible `protected` callback, or generate the base
assembly's descriptor. Custom attributes with argument types the generator
cannot name also need the reflection fallback.

Open the menu in the published app once and check that a changed setting
survives a restart.

## Reloading plugins

If a host and an in-process plugin share the framework assembly, unloading the
plugin's collectible `AssemblyLoadContext` is not supported. Generated shapes
and JSON metadata can retain types for the life of that assembly. For a
separate menu, restart the companion process independently; a Bridge-only game
plugin should call `link.Dispose()` on unload.

## See also

- [The menu app](./menu-app.mdx#threads): thread rules.
- [Extension API](../custom-components/extension-api.mdx) · [Code pages](./code-pages.mdx)
