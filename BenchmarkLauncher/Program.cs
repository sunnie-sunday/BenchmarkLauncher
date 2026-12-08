// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using Avalonia;

namespace BenchmarkLauncher;

internal static class Program
{
	/// <summary>
	/// The app ID naming the desktop entry and icons in <c>packaging/linux</c>. Used as the
	/// X11 window class so desktops match the window to its entry.
	/// </summary>
	public const string AppId = "io.github.sunnie_sunday.BenchmarkLauncher";

	[STAThread]
	public static int Main(string[] args)
	{
		return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
	}

	public static AppBuilder BuildAvaloniaApp()
	{
		return AppBuilder.Configure<App>()
			.UsePlatformDetect()
			.With(new X11PlatformOptions { WmClass = AppId })
			.WithInterFont();
	}
}
