# Architecture

How XIV Benchmark Launcher runs the official FINAL FANTASY XIV benchmarks, and where the
facts it relies on come from.

## Supported benchmarks

Shadowbringers, Endwalker, Dawntrail and Evercold. Their official launchers are .NET
assemblies, so their settings, option ranges and presets could be read exactly (see
[Sources](#sources)). Heavensward and Stormblood are not supported: their launchers are
native code, so their settings could only be guessed.

## Launch flow

1. **Find** a zip or an extracted folder holding a known `ffxiv-<name>-bench.exe` and
   `game/ffxiv_dx11.exe`.
2. **Agree** to the benchmark's license agreement, the first time it is launched.
3. **Extract** a zip once into the data folder's `benchmarks/`: the game reads its data
   files at random offsets, which a compressed zip can't serve quickly.
4. **Prepare** Wine and DXVK.
5. **Detect** the graphics card, write it and the run's settings to `[EVN]` in
   `ffxivbenchmarklauncher.ini`, and remove the previous `[SCORE]`, as the official
   launcher does.
6. **Run** `game/ffxiv_dx11.exe` from the benchmark root with the game arguments. The
   official launcher is never started.
7. **Read** the `[SCORE]` the game wrote back, and add the run to `results.json`.

## Files

| Path | Content |
|------|---------|
| `$XDG_CONFIG_HOME/xiv-benchmark-launcher/settings.json` | display, preset, custom graphics values, Wine options, added folders, agreed EULAs |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/benchmarks/` | extracted zips, one folder per zip version |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/wine/`, `dxvk/` | downloaded Wine and DXVK builds |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/wineprefix/` | the Wine prefix |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/logs/` | Wine's output, one file per run |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/results.json` | every run's score and settings |

Custom graphics values are shared by every benchmark: each one uses the values it accepts
and completes the rest from High (Desktop).

## Read from the user's benchmarks

Nothing from the benchmarks is bundled: these are read at runtime from the user's own
copy, without running the official launcher.

- **License agreement** (`Benchmarks/BenchmarkEula.cs`): the official launcher shows
  Square Enix's agreement before a run, so XIV Benchmark Launcher shows the same text,
  in the game language, the first time each benchmark is launched. It is RTF embedded in
  the launcher's .NET resources. `asset/license.txt` in the zips is not the agreement but
  the third-party licenses.
- **Icon** (`Benchmarks/LauncherIcon.cs`): the official launcher's icon, its largest
  image from the executable's icon resources, once the benchmark is extracted. Before
  that, the list shows Adwaita's archive icon (credited in `THIRD-PARTY-NOTICES.md`).
- **Graphics card** (`Benchmarks/GraphicsAdapters.cs`): each benchmark ships the helper
  its launcher uses, `GraphAdapterDesc.exe` (in `launcher_dxgi/` for Shadowbringers and
  Endwalker, `game/` for Dawntrail and Evercold). Run in the prefix as
  `GraphAdapterDesc.exe /x data\DxgiDesc.dat`, it sees the cards through DXVK as the game
  does, and lists each card with its monitors and their display modes.

## Game arguments

The official launchers start the game with `SYS.<Key>=<value>` arguments, built by
`Settings/ArgumentBuilder.cs` in this order:

| Argument | Value |
|----------|-------|
| `SYS.Language` | 0 Japanese, 1 English, 2 German, 3 French |
| `SYS.Region` | Dawntrail onwards only: 1 Japan, 2 North America, 3 Europe, paired with the language |
| `SYS.Fps` | 1 in the character creator (and the official looped mode), otherwise 0 |
| `SYS.ScreenMode` | 0 windowed, 1 full screen, 2 borderless |
| `SYS.ScreenWidth`, `SYS.ScreenHeight` | the resolution |
| `SYS.FullScreenWidth`, `SYS.FullScreenHeight` | the same resolution again |
| `SYS.Gamma` | 50, the official launchers' default |
| graphics settings | every key of the benchmark's table in `Settings/GraphicsCatalog.cs` |
| `SYS.UiAssetType=1` | Evercold only, always passed by its launcher |
| `Bench.CharacterCreation=1` | character creator only |

The official launchers also pass sound volumes, `SYS.MainAdapter` and, optionally,
`Bench.ScaleUI`. They are left out, so the game uses its defaults and its default card.

## Graphics settings

`Settings/GraphicsCatalog.cs` holds each benchmark's settings, option values and its five
official presets, copied from the official launchers. Larger values mean higher quality,
except the LOD settings, where 1 means simplified models. Shadowbringers and Endwalker
share the same tables. How the benchmarks differ:

| | Shadowbringers, Endwalker | Dawntrail | Evercold |
|---|---|---|---|
| Upscaling, resolution scale, dynamic resolution | – | yes | yes |
| `TextureRezoType`, `GrassEnableDynamicInterference`, `ShadowBgLOD`, `ShadowLightValidType` | – | yes | yes |
| `OcclusionCulling_DX11`, `WaterWet_DX11` | yes | – | – |
| `TextureFilterQuality_DX11` | yes | yes | – |
| `CloudQuality` | – | – | yes |
| `AntiAliasing_DX11` | 0 Off, 1 FXAA | adds 2 TSCMAA + Camera Jitter, 3 TSCMAA | same as Dawntrail |
| `SSAO_DX11` | 0 Off to 4 HBAO+: Quality | adds 5 GTAO: Standard, 6 GTAO: Quality | same as Dawntrail |
| `ShadowSoftShadowType_DX11` | 0 Weak, 1 Strong | adds 2 Strongest | same as Dawntrail |
| `Glare_DX11` | 0 Off to 2 Normal | 0 Off to 2 Normal | 1 Low or 2 Normal |

## `ffxivbenchmarklauncher.ini`

A Windows profile file at the benchmark root, shared by the official launcher and the
game, which creates it with its defaults if missing.

### `[EVN]`: the settings

The game renders with its arguments, but takes from `[EVN]` its overlay's language,
resolution and preset, and the settings recorded in `[SCORE]`: with Evercold, English
1920 × 1080 arguments and a default `[EVN]` gave a Japanese 1280 × 720 overlay and report.
So the same settings are written to `[EVN]` before every run, as the official launcher
does, leaving its other keys (sound, options) as they are:

| Key | Value |
|-----|-------|
| `LAUNGUAGE` (Shadowbringers to Dawntrail), `LANGUAGE` (Evercold) | the `SYS.Language` value |
| `REGION` | the `SYS.Region` value |
| `SPEC_DX11` | 0 to 4: the presets from Maximum to Standard (Laptop); 8: custom |
| `SCREENMODE_DX11`, `SCREENWIDTH_DX11`, `SCREENHEIGHT_DX11`, `GAMMA_DX11` | the display arguments |
| graphics settings | the argument names, except `Parallax_DX11` and `WaterTess_DX11` (Shadowbringers to Dawntrail) and `WaterWetness_DX11` (Shadowbringers, Endwalker) |
| `ADAPTER_DX11` | `<card name>(<monitor>)`, e.g. `AMD Radeon RX 7800 XT (RADV NAVI32)(\\.\DISPLAY1)` |
| `GPU_INFO_DX11` | `<card name>(VRAM <MB> MB)`, shown in the overlay |

The card is the first one the helper lists, skipping Microsoft's software renderer: the
official launchers' default. When none is found, both card keys are removed, so the
overlay names no card rather than an earlier one.

### Resolutions

Like the official launchers (`Settings/ScreenSizes.cs`), the list offers the detected
monitor's display modes from 1024 × 768 up (width ≥ 1024, height ≥ 720), the benchmark's
official sizes first and the others in parentheses:

| Benchmark | Official sizes |
|---|---|
| Shadowbringers | 1024 × 768, 1280 × 720, 1920 × 1080 |
| Endwalker, Dawntrail | 1024 × 768, 1280 × 720, 1920 × 1080, 3840 × 2160 |
| Evercold | 1280 × 720, 1920 × 1080, 2560 × 1440, 3840 × 2160 |

Before the first launch detects a monitor, it offers the launchers' standard sizes and the
user's screen resolutions. A benchmark without the chosen resolution selects the nearest
in pixels, without replacing the user's choice. Only Evercold hides sizes larger than the
desktop in windowed and borderless modes, using the desktop size its helper reports.

### `[SCORE]`: the result

Written by the game at the end of a full run: `SCORE` (an integer), `SCORE_FPSAVERAGE`, the
settings used (`SCORE_<Setting>`, `SCORE_SCREENWIDTH`, …) and the finish time
(`SCORE_TIMEYEAR` to `SCORE_TIMESECOND`). Loading times are not in the ini.

## Wine and DXVK

Benchmarks run in the launcher's own prefix, independent of any XIVLauncher install, set
up like XIVLauncher.Core's: the FINAL FANTASY XIV testing is in its Wine and DXVK builds,
not in the prefix (`Wine/CompatibilityTools.cs`).

1. **Wine**: one of XIVLauncher.Core's builds from
   [goatcorp/wine-xiv-git](https://github.com/goatcorp/wine-xiv-git) (Stable, Beta or
   Legacy, the Ubuntu, Fedora or Arch build from `/etc/os-release`), the system `wine`, or
   a custom folder.
2. **Prefix**: created, or updated after a Wine change, by running
   `cmd /c dir %userprofile%/Documents > nul`. No registry tweaks or Windows version.
3. **DXVK**: one of XIVLauncher.Core's builds (Stable, Beta, Legacy), its `x64` DLLs
   copied into `drive_c/windows/system32`, or disabled for Wine's own WineD3D.
4. **Run**: `wine64` (or `wine`), then `wineserver -w` until the prefix is idle.
   Cancelling runs `wineserver -k`.

Every download is checked against XIVLauncher.Core's SHA-512 before `tar` extracts it.
The environment matches XIVLauncher.Core's, then the user's extra variables are added and
can override it:

| Variable | Value |
|----------|-------|
| `WINEDLLOVERRIDES` | `msquic=,mscoree=n,b;d3d9,d3d11,d3d10core,dxgi=n,b` (`=b` with DXVK disabled) |
| `WINEFSYNC` or `WINEESYNC` | `1` |
| `WINEDEBUG` | `-all` by default |
| `DXVK_HUD` | `0`, `fps` or `full` |
| `DXVK_ASYNC` | `1` |
| `LD_PRELOAD` | the current value, plus `libgamemodeauto.so.0` with gamemode |

`Wine/Releases.cs` is ported from XIVLauncher.Core's
`src/XIVLauncher.Common.Unix/Compatibility/{Wine,Dxvk}/Releases/*.cs`, last synced with
commit `43529419497f9ce640669271a8b65b44501d1315` (2026-08-22). When upstream changes a
release, copy its name, URL and checksums, and check it still extracts to a folder of the
same name.

## Colors

The window takes its colors from [The Lodestone](https://na.finalfantasyxiv.com/lodestone/)
through the Fluent theme's palettes in `App.axaml`: only colors, no images, fonts or logos.
Light follows the news pages, dark the character pages, and the bottom bar is always dark
like the site's navigation bar.

| Role | Light | Dark | Fluent palette entry |
|---|---|---|---|
| Accent (Launch, selection) | `#4769B3` (navigation) | `#4C7EE8` (buttons) | `Accent` |
| Window | `#EEEEEE` (panels) | `#1F1F1F` (panels) | `RegionColor` |
| Sidebar | `#E6E6E6` (page) | `#141414` (page) | `ChromeMediumLow` |
| Controls | Fluent's white | `#2E2E2E` (table cells) | `Alt*`, Fluent's opacities |
| Text | `#404040` | `#CCCCCC` | `BaseHigh` |
| Errors | `#B2122D` (tags) | `#F36466` (messages) | `ErrorText` |
| Bottom bar | `#1B1B1B` | `#1B1B1B` | set on the bar |

## Packaging and releases

The app ID `io.github.sunnie_sunday.BenchmarkLauncher` names the desktop entry and icons,
and is the X11 window class (`Program.AppId`), so desktops match the window to its entry.

- `packaging/linux/share/` installs as is into `/usr/share` (or `/app/share` in a
  Flatpak): the desktop entry, whose `Exec=xiv-benchmark-launcher` expects the executable
  in `PATH`, the hicolor icons and the AppStream metainfo (check it with
  `appstreamcli validate`).
- Icons: `images/icon.png` (256 × 256) is the master, also embedded as the window icon.
  48 to 256 are scaled from it; it doesn't read below 48, so the 32 is a separate drawing,
  scaled to 24 and 16. Each is made with ImageMagick: `magick <from> [-filter Lanczos
  -resize <size>] -strip PNG32:<to>`.
- The .NET runtime isn't contained: uses the system's .NET
  (a Flatpak would bundle it, built by Flathub).
- The release tarball is the executable with `LICENSE`,
  `THIRD-PARTY-NOTICES.md`, `install.sh` and `share/`. `install.sh` adds the entry and
  icons to `$XDG_DATA_HOME` pointing at that executable; `--uninstall` removes them.
- Source builds restore exactly the packages in `packages.lock.json`, which an offline
  Flatpak build can pre-fetch.
- Packaging must not strip the executable: that corrupts the .NET single-file bundle
  appended to it.

No distribution package is built or released here. `packaging/aur/` holds the AUR source
package's `PKGBUILD` and `.SRCINFO`, built by each user from the release tag on Arch's
.NET runtime. The AUR rejects subfolders and commits whose `.SRCINFO` is missing, so the
folder holds only those two files. A release:

1. Set the version in `BenchmarkLauncher.csproj`, the metainfo (a new `<release>`) and the
   `PKGBUILD` (`pkgver`, `pkgrel=1`), then run `makepkg --printsrcinfo > .SRCINFO` in
   `packaging/aur/`.
2. Commit, tag `v<version>` and push both. `publish.yml` checks the tag, the csproj and
   the AUR files agree, then releases the tarball.
3. Push the folder to the AUR with
   `git subtree push --prefix=packaging/aur aur master` (once:
   `git remote add aur ssh://aur@aur.archlinux.org/xiv-benchmark-launcher.git`).

A fix to the recipe alone bumps `pkgrel`, regenerates `.SRCINFO` and is pushed the same
way, without a tag.

## Sources

- The official launchers of the four supported benchmarks (`ffxiv-<name>-bench.exe`),
  decompiled locally with ILSpy for interoperability. Only facts were taken: argument
  names, option values, ranges and presets, ini sections and keys, English option labels,
  the EULA resources and how the language picks one, the graphics card helper and its
  file format, the `ADAPTER_DX11` and `GPU_INFO_DX11` formats, and the resolution rules
  and tables. No decompiled code or data is in this repository.
- `game/ffxiv_dx11.exe` of each benchmark: the `SCORE_*` keys it writes.
- The Lodestone's stylesheets and a rendering of its home page (December 2026): the
  colors.
- [ffxiv-benchmark-launcher](https://github.com/doitsujin/ffxiv-benchmark-launcher), a
  Python launcher for Dawntrail: confirmed launching the game directly and reading the
  score from the ini. It has no license, so none of its code is used.
