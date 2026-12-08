// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

namespace BenchmarkLauncher.Common;

/// <summary>
/// Where the launcher keeps its files, following the XDG base directory specification.
/// </summary>
internal sealed class AppPaths
{
	/// <summary>
	/// The launcher's name outside its code: its config and data folders, its executable
	/// and its User-Agent. Distinct, as a generic name could clash with other software.
	/// </summary>
	public const string AppName = "xiv-benchmark-launcher";

	public AppPaths(string configDirectory, string dataDirectory)
	{
		ConfigDirectory = configDirectory;
		DataDirectory = dataDirectory;
	}

	/// <summary>
	/// Paths for the current user, under <c>$XDG_CONFIG_HOME</c> and <c>$XDG_DATA_HOME</c>.
	/// </summary>
	public static AppPaths Default { get; } = new(
		Path.Combine(XdgDirectory("XDG_CONFIG_HOME", ".config"), AppName),
		Path.Combine(XdgDirectory("XDG_DATA_HOME", Path.Combine(".local", "share")), AppName));

	public string ConfigDirectory { get; }

	public string DataDirectory { get; }

	/// <summary>The user's settings.</summary>
	public string ConfigFile => Path.Combine(ConfigDirectory, "settings.json");

	/// <summary>Extracted benchmarks, one folder per zip.</summary>
	public string BenchmarksDirectory => Path.Combine(DataDirectory, "benchmarks");

	/// <summary>Score history of every run.</summary>
	public string ResultsFile => Path.Combine(DataDirectory, "results.json");

	/// <summary>Managed Wine builds, one folder per release.</summary>
	public string WineDirectory => Path.Combine(DataDirectory, "wine");

	/// <summary>DXVK builds, one folder per release.</summary>
	public string DxvkDirectory => Path.Combine(DataDirectory, "dxvk");

	/// <summary>The Wine prefix every benchmark runs in.</summary>
	public string PrefixDirectory => Path.Combine(DataDirectory, "wineprefix");

	/// <summary>Wine's output of each run.</summary>
	public string LogsDirectory => Path.Combine(DataDirectory, "logs");

	/// <summary>
	/// Folders scanned for benchmark zips: a <c>Downloads</c> folder shipped next to the
	/// launcher (or above it, when run from a repository build), then the user's XDG
	/// download folder. Missing folders are skipped and duplicates removed.
	/// </summary>
	public static IReadOnlyList<string> DownloadDirectories()
	{
		var candidates = new List<string>();
		var bundled = FindBundledDownloads(AppContext.BaseDirectory);
		if (bundled is not null)
		{
			candidates.Add(bundled);
		}

		candidates.Add(UserDownloadDirectory());
		return candidates
			.Where(Directory.Exists)
			.Select(Path.GetFullPath)
			.Select(path => Path.TrimEndingDirectorySeparator(path))
			.Distinct(StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>
	/// Looks for a <c>Downloads/README.md</c> in the launcher's folder and up to four of its
	/// parents. The README requirement keeps it from picking an unrelated <c>Downloads</c>.
	/// </summary>
	internal static string? FindBundledDownloads(string startDirectory)
	{
		var directory = new DirectoryInfo(startDirectory);
		for (var depth = 0; directory is not null && depth <= 4; depth++)
		{
			var downloads = Path.Combine(directory.FullName, "Downloads");
			if (File.Exists(Path.Combine(downloads, "README.md")))
			{
				return downloads;
			}

			directory = directory.Parent;
		}

		return null;
	}

	/// <summary>
	/// The user's download folder from <c>~/.config/user-dirs.dirs</c>, or <c>~/Downloads</c>.
	/// </summary>
	public static string UserDownloadDirectory()
	{
		var home = Home();
		var userDirs = Path.Combine(XdgDirectory("XDG_CONFIG_HOME", ".config"), "user-dirs.dirs");
		if (File.Exists(userDirs))
		{
			try
			{
				var configured = ParseUserDirs(
					File.ReadAllText(userDirs), "XDG_DOWNLOAD_DIR", home);
				if (configured is not null)
				{
					return configured;
				}
			}
			catch (Exception exception) when (
				exception is IOException or UnauthorizedAccessException)
			{
				// Unreadable user-dirs.dirs: use the default download folder
			}
		}

		return Path.Combine(home, "Downloads");
	}

	/// <summary>
	/// Reads one <c>KEY="value"</c> line of a <c>user-dirs.dirs</c> file, where the value is
	/// either absolute or starts with <c>$HOME/</c>.
	/// </summary>
	internal static string? ParseUserDirs(string content, string key, string home)
	{
		foreach (var rawLine in content.Split('\n'))
		{
			var line = rawLine.Trim();
			if (line.StartsWith('#') || !line.StartsWith(key + "=", StringComparison.Ordinal))
			{
				continue;
			}

			var value = line[(key.Length + 1)..].Trim('"');
			if (value == "$HOME" || value == "$HOME/")
			{
				// xdg-user-dirs disables a folder by pointing it at $HOME; treat it as
				// unset so the caller falls back to the default download folder
				return null;
			}

			if (value.StartsWith("$HOME/", StringComparison.Ordinal))
			{
				return Path.Combine(home, value["$HOME/".Length..]);
			}

			return Path.IsPathRooted(value) ? value : null;
		}

		return null;
	}

	private static string XdgDirectory(string variable, string fallbackUnderHome)
	{
		var value = Environment.GetEnvironmentVariable(variable);
		// The specification says relative values are invalid and must be ignored
		return !string.IsNullOrEmpty(value) && Path.IsPathRooted(value)
			? value
			: Path.Combine(Home(), fallbackUnderHome);
	}

	private static string Home()
	{
		return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
	}
}
