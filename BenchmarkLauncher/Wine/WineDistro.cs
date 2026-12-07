// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

// Ported from XIVLauncher.Core (GPLv3) by goatcorp:
// src/XIVLauncher.Common.Unix/Compatibility/CompatUtil.cs

namespace BenchmarkLauncher.Wine;

/// <summary>The distributions goatcorp builds Wine for.</summary>
internal enum WineDistro
{
	Ubuntu,
	Fedora,
	Arch,
}

internal static class WineDistroDetection
{
	private const string OsReleasePath = "/etc/os-release";

	/// <summary>The build matching this system, Ubuntu's when unknown.</summary>
	public static WineDistro Detect()
	{
		try
		{
			return File.Exists(OsReleasePath)
				? FromOsRelease(File.ReadAllText(OsReleasePath))
				: WineDistro.Ubuntu;
		}
		catch (Exception exception) when (
			exception is IOException or UnauthorizedAccessException)
		{
			return WineDistro.Ubuntu;
		}
	}

	/// <summary>
	/// Picks a build from <c>/etc/os-release</c> like upstream: Flatpak and Snap runtimes use
	/// Ubuntu's, then the first value mentioning a known family wins.
	/// </summary>
	internal static WineDistro FromOsRelease(string content)
	{
		var values = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var line in content.Split('\n'))
		{
			var parts = line.Trim().Split('=', 2);
			if (parts[0].Length > 0)
			{
				values.TryAdd(parts[0], parts.Length == 2 ? parts[1].Trim('"') : "");
			}
		}

		values.TryGetValue("ID", out var id);
		values.TryGetValue("HOME_URL", out var homeUrl);
		if (id == "org.freedesktop.platform"
			|| (id == "ubuntu-core" && homeUrl == "https://snapcraft.io"))
		{
			return WineDistro.Ubuntu;
		}

		foreach (var value in values.Values.Select(value => value.ToLowerInvariant()))
		{
			if (value.Contains("fedora") || value.Contains("tumbleweed"))
			{
				return WineDistro.Fedora;
			}

			if (value.Contains("arch"))
			{
				return WineDistro.Arch;
			}

			if (value.Contains("ubuntu") || value.Contains("debian"))
			{
				return WineDistro.Ubuntu;
			}
		}

		return WineDistro.Ubuntu;
	}
}
