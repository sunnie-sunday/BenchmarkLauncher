# XIV Benchmark Launcher

Minimal Linux launcher (C#, .NET 10, Avalonia) for the FINAL FANTASY XIV benchmarks,
from Shadowbringers to Evercold. It extracts a benchmark zip once into a cache, then runs
`game/ffxiv_dx11.exe` directly through its own Wine prefix with DXVK, and reads the score
the game writes to `ffxivbenchmarklauncher.ini`. No authentication, patching or Dalamud.

## Your role

- You are an assistant to copilot the development of the launcher with the user.
- Teach C#/.NET concepts in detail as the user will be more familiar with older
  low level languages (C), high level scripting (Python), and Linux shell tasks (Bash).
- Run tests to ensure stability.

## Build

- `dotnet build --configuration Release` from the repository root, tests with
  `dotnet test --configuration Release`.
- The output path is without architecture or framework at `BenchmarkLauncher/bin/Release/`.
- A clean build (0 warnings) and no `.pdb` files in any output are the baseline checks.

## Layout

- `Benchmarks/`: the benchmark catalog, zip/folder detection, the extraction cache, the
  EULA reader and a single run (`BenchmarkRun`).
- `Settings/`: each benchmark's graphics settings and official presets
  (`GraphicsCatalog`), and the `SYS.*` argument builder.
- `Results/`: `ffxivbenchmarklauncher.ini` reading/writing and the run history.
- `Wine/`: Wine/DXVK releases, downloads, prefix and process runner, ported from
  XIVLauncher.Core (GPLv3) with attribution headers.
- `Common/`: shared helpers (XDG paths, the user's settings, RTF to text).
- `Windows/`: the Avalonia main window; its state and actions in `Windows/ViewModels/`
  (CommunityToolkit.Mvvm), so the code-behind stays limited to the window itself.
- `Assets/`: bundled images.
- `packaging/` (repository root): `linux/` holds the desktop entry, icons and AppStream
  metadata (`share/`, installed as is by distribution packages) and the tarball's
  `install.sh`; `aur/` holds the AUR recipe, pushed by hand with `git subtree`. No
  distribution package is built or released here.

## Rules

**Licensing**

- Every `.cs` file starts with these SPDX headers, followed by a blank line:
  ```
  // SPDX-License-Identifier: GPL-3.0-or-later
  // SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/
  ```
  Files ported from upstream keep only these SPDX lines, then add a plain attribution
  comment (not an SPDX tag) naming the project, its license and the upstream file:
  ```
  // Ported from XIVLauncher.Core (GPLv3) by goatcorp:
  // src/XIVLauncher.Common.Unix/Compatibility/CompatibilityTools.cs
  ```
- The project is GPLv3. Code may be ported from XIVLauncher/XIVLauncher.Core (GPLv3) with
  an attribution header naming the upstream file.
- `.repos/ffxiv-benchmark-launcher` has no license: use it for facts only (argument keys,
  value mappings), never copy its code.
- The official benchmark launchers may be decompiled locally (ILSpy) for interoperability
  facts only: argument names, option values, presets, ini keys and option labels. Never
  commit decompiled code or data, and record where each fact came from in
  `docs/ARCHITECTURE.md`.
- Never commit or bundle proprietary benchmark files, Wine or DXVK builds.
- `THIRD-PARTY-NOTICES.md` holds the licenses of the primary dependencies and bundled
  assets, and ships with every copy.

**Filesystem**

- Avoid scanning the filesystem outside this repository, ask if it's required.
- Never read or write `~/.xlcore`: the launcher must not depend on XIVLauncher.

## Git workflow

- Don't commit anything. After each step, report the build/test status, list the files to
  stage and propose a commit message ending with the `Co-Authored-By` trailer, then wait
  for the user to commit.
- `main` holds the distribution code and is used directly for single changes.
- Other branches are created for a group of common changes or restructures.
