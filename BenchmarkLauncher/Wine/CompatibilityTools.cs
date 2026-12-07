// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

// Ported from XIVLauncher.Core (GPLv3) by goatcorp:
// src/XIVLauncher.Common.Unix/Compatibility/CompatibilityTools.cs
// src/XIVLauncher.Common.Unix/Compatibility/Dxvk/Dxvk.cs (InstallDxvk)

using System.Diagnostics;
using BenchmarkLauncher.Common;

namespace BenchmarkLauncher.Wine;

/// <summary>
/// Runs Windows programs in the launcher's own Wine prefix, set up the way XIVLauncher.Core
/// sets up its own: the chosen Wine, a plain prefix, and DXVK copied into it.
/// </summary>
internal sealed class CompatibilityTools(AppPaths paths, WineSettings settings, HttpClient http)
{
	private const string DllOverrides = "msquic=,mscoree=n,b;d3d9,d3d11,d3d10core,dxgi=";
	private const string GameModeLibrary = "libgamemodeauto.so.0";

	public WineSettings Settings { get; } = settings;

	/// <summary>
	/// Makes everything ready to run: downloads the managed Wine and DXVK if missing,
	/// creates or updates the prefix, and copies DXVK into it.
	/// </summary>
	public async Task EnsureReadyAsync(
		IProgress<DownloadProgress>? progress = null,
		CancellationToken cancellationToken = default)
	{
		var installer = new ToolInstaller(http);
		if (Settings.Wine is WineVersion.Stable or WineVersion.Beta or WineVersion.Legacy)
		{
			var release = Releases.Wine(Settings.Wine, WineDistroDetection.Detect());
			await installer.EnsureAsync(
				release, paths.WineDirectory, progress, cancellationToken);
		}

		// Running any command creates the prefix, or updates it after a Wine change
		Directory.CreateDirectory(paths.PrefixDirectory);
		using (var init = Start(["cmd", "/c", "dir %userprofile%/Documents > nul"]))
		{
			await init.WaitForExitAsync(cancellationToken);
		}

		var dxvk = Releases.Dxvk(Settings.Dxvk);
		if (dxvk is not null)
		{
			var folder = await installer.EnsureAsync(
				dxvk, paths.DxvkDirectory, progress, cancellationToken);
			var system32 = Path.Combine(paths.PrefixDirectory, "drive_c", "windows", "system32");
			foreach (var dll in Directory.GetFiles(Path.Combine(folder, "x64")))
			{
				File.Copy(dll, Path.Combine(system32, Path.GetFileName(dll)), overwrite: true);
			}
		}
	}

	/// <summary>
	/// Runs a Windows program until it and everything it started in the prefix have exited,
	/// adding Wine's output to <paramref name="logFile"/>. Cancelling kills the prefix.
	/// </summary>
	/// <returns>The program's exit code.</returns>
	public async Task<int> RunAsync(
		string program,
		IReadOnlyList<string> arguments,
		string workingDirectory,
		string logFile,
		CancellationToken cancellationToken = default)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(logFile)!);
		await using var log = new StreamWriter(logFile, append: true) { AutoFlush = true };
		using var process = Start([program, .. arguments], workingDirectory, redirectErrors: true);
		process.ErrorDataReceived += (_, line) =>
		{
			if (line.Data is not null)
			{
				lock (log)
				{
					log.WriteLine(line.Data);
				}
			}
		};
		process.BeginErrorReadLine();

		try
		{
			await process.WaitForExitAsync(cancellationToken);
			// The game may outlive the loader process: wait for the whole prefix
			await RunWineServerAsync("-w", CancellationToken.None);
		}
		catch (OperationCanceledException)
		{
			await RunWineServerAsync("-k", CancellationToken.None);
			// Let the output finish before the log is closed
			await process.WaitForExitAsync(CancellationToken.None);
			throw;
		}

		return process.ExitCode;
	}

	/// <summary>
	/// Wine's environment: the prefix, DLL overrides so DXVK's DLLs win over Wine's,
	/// synchronization, DXVK options, gamemode, then the user's extra variables.
	/// </summary>
	internal static Dictionary<string, string> BuildEnvironment(
		WineSettings settings, string prefix, string? ldPreload)
	{
		var environment = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["WINEPREFIX"] = prefix,
			["WINEDLLOVERRIDES"] = DllOverrides
				+ (settings.Dxvk == DxvkVersion.Disabled ? "b" : "n,b"),
			["DXVK_HUD"] = settings.Hud switch
			{
				DxvkHud.Fps => "fps",
				DxvkHud.Full => "full",
				_ => "0",
			},
			["DXVK_ASYNC"] = "1",
			[settings.Sync == WineSync.ESync ? "WINEESYNC" : "WINEFSYNC"] = "1",
		};

		if (!string.IsNullOrEmpty(settings.DebugChannels))
		{
			environment["WINEDEBUG"] = settings.DebugChannels;
		}

		ldPreload ??= "";
		if (settings.GameMode && !ldPreload.Contains(GameModeLibrary, StringComparison.Ordinal))
		{
			ldPreload = ldPreload.Length == 0 ? GameModeLibrary : $"{ldPreload}:{GameModeLibrary}";
		}

		environment["LD_PRELOAD"] = ldPreload;

		var extra = settings.ExtraEnvironment.Split(
			' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (var pair in extra)
		{
			var separator = pair.IndexOf('=');
			if (separator > 0)
			{
				environment[pair[..separator]] = pair[(separator + 1)..];
			}
		}

		return environment;
	}

	/// <summary>
	/// The folder holding <c>wine</c> and <c>wineserver</c>, or null when the chosen Wine
	/// can't be found (a managed one that isn't downloaded yet counts as found).
	/// </summary>
	public string? FindBinDirectory()
	{
		return Settings.Wine switch
		{
			WineVersion.System => Environment.GetEnvironmentVariable("PATH")?
				.Split(':', StringSplitOptions.RemoveEmptyEntries)
				.FirstOrDefault(directory => File.Exists(Path.Combine(directory, "wine"))),
			WineVersion.Custom => Directory.Exists(Settings.CustomWinePath)
				? Settings.CustomWinePath
				: null,
			_ => Path.Combine(
				paths.WineDirectory,
				Releases.Wine(Settings.Wine, WineDistroDetection.Detect()).Name,
				"bin"),
		};
	}

	private Process Start(
		IReadOnlyList<string> arguments, string workingDirectory = "", bool redirectErrors = false)
	{
		var bin = FindBinDirectory()
			?? throw new FileNotFoundException($"{Settings.Wine} Wine was not found.");
		// Upstream runs wine64; newer system Wine only ships wine, which handles both
		var wine = Path.Combine(bin, "wine64");
		if (!File.Exists(wine))
		{
			wine = Path.Combine(bin, "wine");
		}

		var startInfo = new ProcessStartInfo(wine)
		{
			WorkingDirectory = workingDirectory,
			UseShellExecute = false,
			RedirectStandardError = redirectErrors,
		};
		foreach (var argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		var environment = BuildEnvironment(
			Settings, paths.PrefixDirectory, Environment.GetEnvironmentVariable("LD_PRELOAD"));
		foreach (var (name, value) in environment)
		{
			startInfo.Environment[name] = value;
		}

		return Process.Start(startInfo) ?? throw new IOException($"Could not start {wine}.");
	}

	private async Task RunWineServerAsync(string argument, CancellationToken cancellationToken)
	{
		var bin = FindBinDirectory();
		var server = bin is null ? null : Path.Combine(bin, "wineserver");
		if (server is null || !File.Exists(server))
		{
			return;
		}

		var startInfo = new ProcessStartInfo(server) { UseShellExecute = false };
		startInfo.ArgumentList.Add(argument);
		startInfo.Environment["WINEPREFIX"] = paths.PrefixDirectory;
		using var process = Process.Start(startInfo);
		if (process is not null)
		{
			await process.WaitForExitAsync(cancellationToken);
		}
	}
}
