# Architecture

How XIV Benchmark Launcher runs the official FINAL FANTASY XIV benchmarks, and where each fact
it relies on comes from.

## Supported benchmarks

Shadowbringers, Endwalker, Dawntrail and Evercold. Their official launchers are .NET
assemblies, so their settings, option ranges and presets could be read exactly (see
[Sources](#sources)). Heavensward and Stormblood are not supported: their launchers are
native code, so their settings could only be guessed.

## Launch flow

1. **Find** a benchmark: a zip or an extracted folder holding a known
   `ffxiv-<name>-bench.exe` and `game/ffxiv_dx11.exe` (`Benchmarks/BenchmarkSource.cs`).
2. **Agree** to the benchmark's license agreement, read from its official launcher, the
   first time it is launched (see [License agreement](#license-agreement)).
3. **Extract** a zip once into `$XDG_DATA_HOME/xiv-benchmark-launcher/benchmarks/<id>-<size>/`
   (`Benchmarks/ZipCache.cs`). The game reads its data files at random offsets, which a
   compressed zip can't serve quickly.
4. **Prepare** Wine and DXVK (see [Wine and DXVK](#wine-and-dxvk)).
5. **Detect** the graphics card with the benchmark's own helper (see
   [Graphics card](#graphics-card)), then **write** it and the run's settings to the
   `[EVN]` section of `ffxivbenchmarklauncher.ini`
   and remove the previous `[SCORE]` (`Results/BenchIni.cs`), as the official launcher
   does: see [`ffxivbenchmarklauncher.ini`](#ffxivbenchmarklauncherini).
6. **Run** `game/ffxiv_dx11.exe` with the benchmark root as working directory and the
   arguments below. The official launcher is never started.
7. **Read** the `[SCORE]` section the game wrote back, and append the run to
   `$XDG_DATA_HOME/xiv-benchmark-launcher/results.json` (`Results/ResultHistory.cs`).

Steps 2 to 7 are `RunBenchmarkAsync` in `Windows/ViewModels/MainViewModel.cs`, and
steps 5 to 7 are `Benchmarks/BenchmarkRun.cs`.

## Files

| Path | Content |
|------|---------|
| `$XDG_CONFIG_HOME/xiv-benchmark-launcher/settings.json` | display, preset, custom graphics values, Wine options, extra scanned folders, agreed EULAs |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/benchmarks/` | extracted zips, one folder per zip version |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/wine/`, `dxvk/` | downloaded Wine and DXVK builds |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/wineprefix/` | the Wine prefix |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/logs/` | Wine's output, one file per run |
| `$XDG_DATA_HOME/xiv-benchmark-launcher/results.json` | every run's score and settings |

Custom graphics values are shared by every benchmark: each one uses the values it accepts
and completes the rest from High (Desktop) (`GraphicsProfile.Resolve`).

## License agreement

Each official launcher shows Square Enix's software license agreement before a run. As
XIV Benchmark Launcher bypasses it, it shows the same agreement, with Agree and Decline,
the first time each benchmark is launched, and remembers the answer in `settings.json`.

The text is read from the user's own copy of the official launcher, inside the zip or the
benchmark folder (`Benchmarks/BenchmarkEula.cs`): it is RTF, stored as a string in the
launcher's embedded `ffxivbenchmarklanucher_proto.Properties.Resources.resources`, which
is found through the executable's .NET metadata without loading or running it. The
resource is `FFXIV_<Name>_Benchmark_EULA_<Language>` (Shadowbringers to Dawntrail) or
`FFXIV_Benchmark_EULA_<Language>` (Evercold), where the language is `JA`, `EN_NA_`, `DE`
or `FR`, following the game language. `Common/RtfText.cs` turns it into plain text,
decoding each font's character set: the English agreements are declared Japanese
(`\ansicpg932`) but written in Western fonts.

`asset/license.txt` in the zips is not the agreement: it lists the licenses of third-party
components.

## Benchmark icons

Once a benchmark is extracted (or added as a folder), the list shows its official
launcher's icon, read at runtime from the user's own copy and never bundled
(`Benchmarks/LauncherIcon.cs`). It is a standard Windows icon resource, found by walking
the executable's resource tree without running it: the first `RT_GROUP_ICON` lists the
images and their `RT_ICON` ids, and the largest is used. Every launcher has a 256 × 256
PNG, used as is; a bitmap image would be wrapped in a one-image `.ico` file.

Before extraction, the list shows the archive icon of GNOME's Adwaita icon theme
(LGPL v3, conveyed under the GPL v3), bundled in `BenchmarkLauncher/Assets/` and credited
in `THIRD-PARTY-NOTICES.md`.

## Desktop integration

The app ID `io.github.sunnie_sunday.BenchmarkLauncher` names the desktop entry and the
icons, and is the X11 window class (`Program.AppId`), so desktops match the window to its
entry and show the theme icon.

- `images/icon.png` (256 × 256) is the master icon: the README's, and embedded as the
  window icon for when no entry is installed.
- `packaging/linux/share/` mirrors `/usr/share`: the desktop entry and the hicolor icons
  from 16 to 256 pixels. The master doesn't read below 48, so 32 is a separate, simpler
  drawing, and 24 and 16 are scaled from it. To regenerate them, from the repository root
  (`hicolor` is `packaging/linux/share/icons/hicolor`, and each file is
  `apps/<app id>.png`):

  | Sizes | From | Command |
  |---|---|---|
  | 256 | `images/icon.png` | `magick <from> -strip PNG32:<to>` |
  | 128, 64, 48 | `images/icon.png` | `magick <from> -filter Lanczos -resize <size> -strip PNG32:<to>` |
  | 24 | `hicolor/32x32` | `magick <from> -filter Triangle -resize 24x24 -strip PNG32:<to>` |
  | 16 | `hicolor/32x32` | `magick <from> -filter Box -resize 16x16 -strip PNG32:<to>` |

  The 32 has no other source: edit it in place.
- The release tarball carries `install.sh` and `share/` next to the executable. The script
  copies the entry and icons into `$XDG_DATA_HOME` with `Exec` and `TryExec` pointing at
  that executable, so the entry disappears from menus if the folder moves.
  `--uninstall` removes them.
- `share/metainfo/` holds the AppStream metadata software centers show (summary,
  description, screenshot, releases). Check it with `appstreamcli validate`, and add a
  `<release>` for each version.

## Distribution

Releases ship only the self-contained tarball and its `SHA256SUMS`; no distribution
package is built or released from this repository. The AUR package's recipe is kept here
(below) but built by each user; a Flathub manifest would live in Flathub's own repository.
What they rely on here:

- `packaging/linux/share/` installs as is into `/usr/share` (or `/app/share` in a
  Flatpak): every file is named after the app ID, as Flatpak requires, and the desktop
  entry's plain `Exec=xiv-benchmark-launcher` expects the executable in `PATH`.
- The AppStream metainfo validates with `appstreamcli validate`, as Flathub checks.
- `THIRD-PARTY-NOTICES.md` must ship with every copy: the licenses of the packages
  referenced directly (MIT) require their notices to accompany it.
- Source builds restore exactly the NuGet packages in `packages.lock.json`
  (`RestoreLockedMode`), which an offline Flatpak build can pre-fetch from.
- Packaging the published executable must not strip it (`options=('!strip')` in a
  `PKGBUILD`): stripping corrupts the .NET single-file bundle appended to it.

### AUR

`packaging/aur/` holds the `xiv-benchmark-launcher` source package: it builds the tagged
release from git, framework-dependent on Arch's `dotnet-runtime-10.0`, runs the tests, and
installs `packaging/linux/share/`. The AUR repository is a filtered copy of that folder,
pushed by hand with `git subtree`, so its history is this repository's commits that touched
the folder. The AUR rejects subfolders and any commit without a `PKGBUILD` and a matching
`.SRCINFO`, so the folder holds only those two files and both always change together.

A release:

1. Set the version in `BenchmarkLauncher.csproj` (`<Version>`), the metainfo (a new
   `<release>`) and the `PKGBUILD` (`pkgver`, with `pkgrel=1`), then regenerate
   `.SRCINFO` from `packaging/aur/` with `makepkg --printsrcinfo > .SRCINFO`.
2. Commit, tag `v<version>` and push both. `publish.yml` fails if the tag, the csproj and
   the AUR files disagree.
3. Push the folder to the AUR:
   ```sh
   git remote add aur ssh://aur@aur.archlinux.org/xiv-benchmark-launcher.git  # once
   git subtree push --prefix=packaging/aur aur master
   ```

A fix to the recipe alone bumps `pkgrel` instead, regenerates `.SRCINFO`, and is pushed
the same way without a new tag.

## Wine and DXVK

Benchmarks run in the launcher's own Wine prefix,
`$XDG_DATA_HOME/xiv-benchmark-launcher/wineprefix`, independent of any XIVLauncher install. It
is set up like XIVLauncher.Core sets up its own, because the FINAL FANTASY XIV testing is in
the Wine and DXVK builds, not in the prefix (`Wine/CompatibilityTools.cs`):

1. **Wine**: one of XIVLauncher.Core's managed builds from
   [goatcorp/wine-xiv-git](https://github.com/goatcorp/wine-xiv-git) (Stable, Beta or
   Legacy, picking the Ubuntu, Fedora or Arch build from `/etc/os-release`), or the system
   `wine`, or a custom folder.
2. **Prefix**: created, or updated after a Wine change, by running
   `cmd /c dir %userprofile%/Documents > nul`. No registry tweaks or Windows version.
3. **DXVK**: one of XIVLauncher.Core's builds (Stable, Beta, Legacy) with its `x64` DLLs
   copied into `drive_c/windows/system32`, or disabled for Wine's own WineD3D.
4. **Run**: `wine64` (or `wine`) with the game's Unix path and arguments, then
   `wineserver -w` until the prefix is idle. Cancelling runs `wineserver -k`.

Every download is checked against XIVLauncher.Core's SHA-512 before `tar` extracts it
(`Wine/ToolInstaller.cs`). Nothing is bundled with the launcher.

The environment matches XIVLauncher.Core's:

| Variable | Value |
|----------|-------|
| `WINEPREFIX` | the launcher's prefix |
| `WINEDLLOVERRIDES` | `msquic=,mscoree=n,b;d3d9,d3d11,d3d10core,dxgi=n,b` (`=b` with DXVK disabled) |
| `WINEFSYNC` or `WINEESYNC` | `1` |
| `WINEDEBUG` | `-all` by default |
| `DXVK_HUD` | `0`, `fps` or `full` |
| `DXVK_ASYNC` | `1` |
| `LD_PRELOAD` | the current value, plus `libgamemodeauto.so.0` with gamemode |

The user's extra variables (e.g. `MANGOHUD=1`) are added last and can override any of them.

### Syncing with XIVLauncher.Core

`Wine/Releases.cs` is ported from XIVLauncher.Core's
`src/XIVLauncher.Common.Unix/Compatibility/{Wine,Dxvk}/Releases/*.cs`, last synced with
commit `43529419497f9ce640669271a8b65b44501d1315` (2026-08-22). When upstream changes a
release, copy its name, download URL and checksums, then check that the release still
extracts to a folder of the same name.

## Game arguments

Every official launcher starts the game with space-separated `SYS.<Key>=<value>` arguments,
built by `Settings/ArgumentBuilder.cs` in this order:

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

The official launchers also pass sound volumes and mutes, the graphics adapter name
(`SYS.MainAdapter`) and, optionally, `Bench.ScaleUI`. XIV Benchmark Launcher leaves them out, so
the game uses its defaults and its default adapter.

## Graphics settings per benchmark

`Settings/GraphicsCatalog.cs` holds each benchmark's settings, option values and the five
official presets (Maximum, High Desktop, High Laptop, Standard Desktop, Standard Laptop),
copied from each official launcher's tables. Larger values mean higher quality, except the
LOD settings (`LodType_DX11`, `ShadowLOD_DX11`, `ShadowBgLOD`), where 1 means simplified
models.

How they differ:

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

Shadowbringers and Endwalker share the same launcher code and tables. Some settings have
another name in the ini's `[EVN]` section than in the game arguments: see
[`[EVN]`](#evn-the-settings-read-by-the-game-too).

## `ffxivbenchmarklauncher.ini`

A Windows profile file at the benchmark root, shared by the official launcher (`[EVN]`
settings, `[GUI]`, `[STATUS]`) and the game. The game creates it with its defaults if it is
missing.

### `[EVN]`: the settings, read by the game too

The official launcher saves its settings to `[EVN]` as they change, and builds the game's
arguments from them, so the two always match. In a benchmark run the game **renders with
the arguments** but takes from `[EVN]` the language of its overlay, the resolution and
preset the overlay shows, and the settings recorded in `[SCORE]`. Tested with Evercold:
English 1920×1080 arguments with the default `[EVN]` rendered at 1920×1080, under a
Japanese "1280X720 最高品質" overlay, and the report said 1280×720. The character creator
followed the arguments alone. So `ArgumentBuilder.BuildEnvironment` writes the same
settings to `[EVN]` before every run, leaving the other keys (sound, options) as they are:

| Key | Value |
|-----|-------|
| `LAUNGUAGE` (Shadowbringers to Dawntrail), `LANGUAGE` (Evercold) | the `SYS.Language` value |
| `REGION` | the `SYS.Region` value paired with the language |
| `SPEC_DX11` | 0 to 4: the presets from Maximum to Standard (Laptop); 8: custom |
| `SCREENMODE_DX11`, `SCREENWIDTH_DX11`, `SCREENHEIGHT_DX11`, `GAMMA_DX11` | the display arguments |
| graphics settings | the argument names, except `Parallax_DX11` and `WaterTess_DX11` (Shadowbringers to Dawntrail) and `WaterWetness_DX11` (Shadowbringers, Endwalker) |
| `ADAPTER_DX11` | `<card name>(<monitor>)`, e.g. `AMD Radeon RX 7800 XT (RADV NAVI32)(\\.\DISPLAY1)` |
| `GPU_INFO_DX11` | `<card name>(VRAM <MB> MB)`, shown in the overlay under the processor |

### Graphics card

Each benchmark ships the helper its launcher uses to list the graphics cards:
`launcher_dxgi/GraphAdapterDesc.exe` (Shadowbringers, Endwalker) or
`game/GraphAdapterDesc.exe` (Dawntrail, Evercold). Run in the prefix as
`GraphAdapterDesc.exe /x data\DxgiDesc.dat` from the benchmark root, it sees the cards
through DXVK as the game does and writes them to `data/DxgiDesc.dat`
(`Benchmarks/GraphicsAdapters.cs`), in little-endian:

- `DXGI`, then the format version, the number of cards and a reserved value (3 × u32).
- For each card, `ADAP` and a record size (u32), then its DXGI description: the name
  (128 UTF-16 characters), vendor, device, subsystem and revision (4 × u32), dedicated
  video, dedicated system and shared system memory (3 × u64, bytes), the LUID (2 × u32),
  from Dawntrail a DLSS flag and padding (2 × u32), and the number of monitors (u32).
- For each monitor, `MONI`, its device name (32 UTF-16 characters), desktop rectangle,
  attached flag and rotation (6 × u32), monitor handle (u64), in Evercold the desktop size
  (2 × u32), then `RESO`, the number of display modes (u32) and each mode (7 × u32: width,
  height, refresh rate numerator and denominator, format, scanline order, scaling).

The official launchers list the monitors of every card except Microsoft's software
renderer (vendor 0x1414, device 0x8C) and default to the first one. XIV Benchmark Launcher
writes that card to `[EVN]`; it doesn't pass the official `SYS.MainAdapter` argument, so
the game keeps its default card. When no card is found (the helper is missing, fails or
writes an unreadable file), both entries are removed, so the overlay names no card rather
than the one found on an earlier run.

### Resolutions

The official launchers offer the display modes of the chosen monitor from 1024 × 768 up
(width ≥ 1024, height ≥ 720), without duplicates. Each launcher has a table of standard
sizes, some marked official: those come first, and the others are shown in parentheses.

| Benchmark | Official sizes |
|---|---|
| Shadowbringers | 1024 × 768, 1280 × 720, 1920 × 1080 |
| Endwalker, Dawntrail | 1024 × 768, 1280 × 720, 1920 × 1080, 3840 × 2160 |
| Evercold | 1280 × 720, 1920 × 1080, 2560 × 1440, 3840 × 2160 |

The rest of every table: 1152 × 864, 1280 × 768, 1280 × 780, 1280 × 960, 1280 × 1024,
1360 × 768, 1440 × 1080, 1600 × 900, 1600 × 1000, 1600 × 1024, 1600 × 1200, 1680 × 1050,
1920 × 1200 (and 1024 × 768 in Evercold, no longer official there).

XIV Benchmark Launcher builds its list the same way (`Settings/ScreenSizes.cs`), from the
modes of the detected card's first monitor, saved in `settings.json` after each launch.
Before the first launch, when no monitor has been detected yet, it offers the benchmark's
table and the resolutions of the user's screens, which are always among the monitor's
modes. The resolution the user picked is kept as a preference: a benchmark that doesn't
offer it selects the nearest in pixels, as the official launchers do, without replacing
it.

Only Evercold's launcher hides, in windowed and borderless modes, the sizes larger than
the desktop (`IsEnableAtWinAndVFS`); the other three show every mode in every screen mode.
Evercold's helper reports the desktop size in each `MONI` record, which XIV Benchmark Launcher
saves with the monitor's modes and uses for that filter. DXGI lists every mode the monitor
supports, so a 4K monitor on a 1080p desktop would otherwise offer 4K.

### `[SCORE]`: the result

The game writes `[SCORE]` at the end of a full run:

- `SCORE`: the score, an integer.
- `SCORE_FPSAVERAGE`: the average frame rate, a decimal number.
- `SCORE_<Setting>`, `SCORE_SCREENWIDTH`, `SCORE_SCREENHEIGHT`, `SCORE_SCREENMODE`: the
  settings the run used.
- `SCORE_TIMEYEAR` to `SCORE_TIMESECOND`: when the run finished.

Loading times are not in the ini: the official launchers read them from binary files in
`data/`, which XIV Benchmark Launcher doesn't use yet.

## Colors

The window takes its colors from [The Lodestone](https://na.finalfantasyxiv.com/lodestone/),
through the Fluent theme's palettes in `App.axaml`. Only colors are taken: no images,
fonts or logos. The light theme follows the news pages, the dark theme the character and
database pages, and the bottom bar is always dark like the site's navigation bar.

| Role | Light | Dark | Fluent palette entry |
|---|---|---|---|
| Accent (Launch, selection) | `#4769B3` (navigation) | `#4C7EE8` (buttons) | `Accent` |
| Window | `#EEEEEE` (panels) | `#1F1F1F` (panels) | `RegionColor` |
| Sidebar | `#E6E6E6` (page) | `#141414` (page) | `ChromeMediumLow` |
| Controls | Fluent's white | `#2E2E2E` (table cells) | `Alt*`, Fluent's opacities |
| Text | `#404040` | `#CCCCCC` | `BaseHigh` |
| Errors | `#B2122D` (tags) | `#F36466` (messages) | `ErrorText` |
| Bottom bar | `#1B1B1B` | `#1B1B1B` | set on the bar |

## Sources

- The official launchers of the four supported benchmarks (`ffxiv-<name>-bench.exe`),
  decompiled locally with ILSpy for interoperability. Only facts were taken: argument
  names, option values and ranges, preset values, ini sections and keys, and the English
  option labels from their string tables. No decompiled code or data is in this
  repository.
- The same launchers' license agreement dialog: the names of the EULA resources and how
  the language picks one.
- The same launchers' graphics card detection: the helper's path and arguments, the
  layout of `DxgiDesc.dat` and the `ADAPTER_DX11` and `GPU_INFO_DX11` formats.
- The same launchers' resolution list: the minimum size, the tables of standard and
  official sizes, the order and the nearest-size fallback.
- `game/ffxiv_dx11.exe` of each benchmark: the `SCORE_*` keys it writes.
- The Lodestone's stylesheets and a rendering of its home page (December 2026): the
  colors above.
- [ffxiv-benchmark-launcher](https://github.com/doitsujin/ffxiv-benchmark-launcher), a
  Python launcher for Dawntrail: confirmed launching the game directly and reading the
  score from the ini. It has no license, so none of its code is used.
