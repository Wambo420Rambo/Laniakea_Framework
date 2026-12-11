# Third-party notices

## ClickableTransparentOverlay

The overlay window, input handling and DX11 renderer in `src/Laniakea/Overlay/`
are adapted from ClickableTransparentOverlay
(https://github.com/zaafar/ClickableTransparentOverlay), Copyright (c) zaafar,
licensed under the Apache License, Version 2.0.

The full license text is in `LICENSES/Apache-2.0.txt`
(also at http://www.apache.org/licenses/LICENSE-2.0).
Unless required by applicable law or agreed to in writing, software distributed
under the License is distributed on an "AS IS" BASIS, WITHOUT WARRANTIES OR
CONDITIONS OF ANY KIND, either express or implied.

Changes from the original: rewritten for Laniakea UI (only what Laniakea UI needs), every
waiting window message is handled each frame instead of one, pictures upload
straight from RGBA bytes (no ImageSharp), and the loop stops presenting while
there is nothing to draw.

## Inter

The Inter font in `src/Laniakea/Fonts/` is licensed under the SIL Open Font
License; see `src/Laniakea/Fonts/Inter-LICENSE.txt`.

## Rei Ayanami wallpaper

The Astra pictures in
`samples/Laniakea.Customization.Sample/Assets/astra-background.jpg` and
`astra-portrait.jpg`, and the Astra screenshots made from them, use the
[Rei Ayanami (Evangelion) wallpaper from wallpapercg.com](https://wallpapercg.com/rei-ayanami-evangelion-wallpapers).
The artwork is third-party; its rights remain with its owners. It is included
as the customization sample's example and is not covered by the MIT license
that applies to Laniakea UI's source code.

## NVorbis

OGG Vorbis sounds (`src/Laniakea/Audio/SoundDecoder.cs`) are decoded by NVorbis
0.10.5 (https://github.com/NVorbis/NVorbis), Copyright (c) 2020 Andrew Ward,
licensed under the MIT License. WAV sounds need no third-party decoder.

The package's `netstandard2.0` asset declares two dependencies for its own
build: `System.Memory` 4.5.3 and `System.ValueTuple` 4.5.0 (MIT, .NET
Foundation). On Laniakea UI's `net10.0-windows` target both are supplied by the
shared framework, so no extra `System.Memory` or `System.ValueTuple` assembly
is copied into a consumer's output. The resolved chain is:

```text
Laniakea
└─ NVorbis 0.10.5 (MIT)
   ├─ System.Memory >= 4.5.3   (framework-provided on .NET 10)
   └─ System.ValueTuple >= 4.5.0 (framework-provided on .NET 10)
```

## Dear ImGui

The menu is drawn with Dear ImGui 1.91.6 (https://github.com/ocornut/imgui),
Copyright (c) 2014-2024 Omar Cornut, MIT License; the native library ships
inside the ImGui.NET package. Full text: `LICENSES/DearImGui-MIT.txt`.

## Packages

| Package | License | Text |
|---|---|---|
| ImGui.NET 1.91.6.1 (Eric Mellino and contributors) | MIT | `LICENSES/ImGui.NET-MIT.txt` |
| Vortice.Direct3D11 / Vortice.DirectComposition 3.5.0 (Amer Koleci and contributors) | MIT | `LICENSES/Vortice.Windows-MIT.txt` |
| StbImageSharp 2.30.16 | Unlicense OR MIT (used under the Unlicense) | none required |
| NVorbis 0.10.5 (Andrew Ward) | MIT | `LICENSES/NVorbis-MIT.txt` |
