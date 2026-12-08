<div align="center">
	<img src="images/icon.png" width="128">
	<h1>XIV Benchmark Launcher</h1>
	<p><em>Linux launcher for FINAL FANTASY XIV benchmarks</em></p>
	<a href="https://www.gnu.org/licenses/gpl-3.0"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="License: GPL v3"></a>
	<a href="https://ai-declaration.md"><img src="https://img.shields.io/badge/䷼%20AI--DECLARATION-copilot-fee2e2?labelColor=fee2e2" alt="AI-DECLARATION: copilot"></a>
</div>

A benchmark launcher for FFXIV quickly slopped together to easily run Evercold's
new benchmark on Linux. Uses its own copy of Wine from
[goatcorp/wine-xiv-git](https://github.com/goatcorp/wine-xiv-git) and DXVK from
[goatcorp/xlcore-distrib](https://github.com/goatcorp/xlcore-distrib) just like
XIVLauncher does, with other fallback options.

![Screenshot](images/screenshot.png)

It scans your XDG `~/Downloads` folder for official benchmark zip files and
easily manage them for you. Works for Shadowbringers, Endwalker, Dawntrail and
Evercold.

## Dependencies

Most should already be installed for FFXIV...

- `dotnet-runtime` for the .NET 10 runtime
- `XWayland` (or `X11`) for the GUI
- `XDG Desktop Portal` for the folder picker
- `Vulkan` drivers for your GPU
- `tar` with `xz` and `gzip` for unpacking Wine/DXVK

Optional:

- `dotnet-sdk` for the .NET 10 SDK to compile yourself
- `wine` for using your own system Wine
- `gamemode` for the GameMode toggle

## Copyright

The launcher is fully open source free software (GPLv3).

No files from **Square Enix** are included in this repository: users will need
to download their own benchmark copy from the official website.
