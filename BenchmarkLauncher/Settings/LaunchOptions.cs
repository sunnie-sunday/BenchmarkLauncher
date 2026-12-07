// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Settings;

/// <summary>Values of <c>SYS.ScreenMode</c>.</summary>
internal enum ScreenMode
{
	Windowed = 0,
	FullScreen = 1,
	Borderless = 2,
}

/// <summary>Values of <c>SYS.Language</c>.</summary>
internal enum GameLanguage
{
	Japanese = 0,
	English = 1,
	German = 2,
	French = 3,
}

/// <summary>Display and language options, shared by every benchmark.</summary>
internal sealed record LaunchOptions(
	ScreenMode ScreenMode = ScreenMode.Windowed,
	int Width = 1920,
	int Height = 1080,
	GameLanguage Language = GameLanguage.English);
