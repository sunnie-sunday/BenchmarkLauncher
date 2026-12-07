// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Wine;

/// <summary>How Wine synchronizes threads.</summary>
internal enum WineSync
{
	/// <summary>Futex-based (Linux 5.16+), recommended.</summary>
	FSync,

	/// <summary>Eventfd-based, for older kernels.</summary>
	ESync,
}

/// <summary>What DXVK's on-screen overlay shows.</summary>
internal enum DxvkHud
{
	None,
	Fps,
	Full,
}

/// <summary>The Wine and DXVK options, with XIVLauncher.Core's defaults.</summary>
/// <param name="CustomWinePath">Folder holding <c>wine</c> and <c>wineserver</c>.</param>
/// <param name="ExtraEnvironment">
/// Space-separated <c>NAME=value</c> pairs added last, e.g. <c>MANGOHUD=1</c>.
/// </param>
/// <param name="DebugChannels"><c>WINEDEBUG</c>; empty leaves Wine's default.</param>
internal sealed record WineSettings(
	WineVersion Wine = WineVersion.Stable,
	string CustomWinePath = "",
	DxvkVersion Dxvk = DxvkVersion.Stable,
	WineSync Sync = WineSync.FSync,
	DxvkHud Hud = DxvkHud.None,
	bool GameMode = false,
	string ExtraEnvironment = "",
	string DebugChannels = "-all");
