// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.IO.Compression;

namespace BenchmarkLauncher.Benchmarks;

internal enum BenchmarkSourceKind
{
	/// <summary>An official zip, extracted into the cache before launching.</summary>
	Zip,

	/// <summary>An already-extracted folder, launched in place.</summary>
	Folder,

	/// <summary>
	/// A copy in the cache whose zip was not found (deleted, moved, or replaced by another
	/// version): normally still launchable, and removable to free its space.
	/// </summary>
	Extracted,
}

/// <summary>
/// A benchmark found on disk: a zip, an extracted folder, or a cached copy of a zip.
/// </summary>
internal sealed class BenchmarkSource
{
	// Case-insensitive like FindByLauncherExe; keep hidden files, as the plain overload does
	private static readonly EnumerationOptions ExeOptions = new()
	{
		MatchCasing = MatchCasing.CaseInsensitive,
		AttributesToSkip = 0,
		IgnoreInaccessible = false,
	};

	/// <summary>The profile's official launcher in a benchmark folder, if there is one.</summary>
	public static string? FindLauncher(string directory, BenchmarkProfile profile)
	{
		return Directory.EnumerateFiles(directory, profile.LauncherExe, ExeOptions)
			.FirstOrDefault();
	}

	private BenchmarkSource(
		BenchmarkSourceKind kind,
		string path,
		BenchmarkProfile profile,
		string entryPrefix,
		long length,
		string? zipPath)
	{
		Kind = kind;
		Path = path;
		Profile = profile;
		EntryPrefix = entryPrefix;
		Length = length;
		ZipPath = zipPath;
	}

	public BenchmarkSourceKind Kind { get; }

	/// <summary>Full path of the zip file, or of the benchmark folder to launch.</summary>
	public string Path { get; }

	public BenchmarkProfile Profile { get; }

	/// <summary>
	/// Folder inside the zip that holds the benchmark root, ending with <c>/</c>, or empty when
	/// the files are at the zip's root (as in the official zips).
	/// </summary>
	public string EntryPrefix { get; }

	/// <summary>Size of the zip in bytes, 0 for a folder.</summary>
	public long Length { get; }

	/// <summary>
	/// The zip this benchmark comes from: where it was found, or where a cached copy was
	/// extracted from (it may no longer exist). Null for a folder.
	/// </summary>
	public string? ZipPath { get; }

	/// <summary>File name of the zip without its extension, or the folder name.</summary>
	public string Name => ZipPath is not null
		? System.IO.Path.GetFileNameWithoutExtension(ZipPath)
		: System.IO.Path.GetFileName(Path);

	/// <summary>
	/// Identifies a zip by benchmark and size without hashing several GB. Copies and renames
	/// share a cache, while a different size is a different version with its own cache. Only
	/// meaningful for zips and their cached copies; folders are used in place.
	/// </summary>
	public string CacheKey => FormattableString.Invariant($"{Profile.Id}|{Length}");

	/// <summary>
	/// Recognizes a benchmark zip or folder, or returns null for anything else (including
	/// unreadable or corrupt zips).
	/// </summary>
	public static BenchmarkSource? TryOpen(string path)
	{
		try
		{
			if (Directory.Exists(path))
			{
				return TryOpenFolder(path);
			}

			if (File.Exists(path)
				&& path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				return TryOpenZip(path);
			}
		}
		catch (Exception exception) when (
			exception is IOException or InvalidDataException or UnauthorizedAccessException)
		{
			// Not a readable benchmark: partial download, corrupt zip, no permission
		}

		return null;
	}

	private static BenchmarkSource? TryOpenFolder(string path)
	{
		var root = System.IO.Path.GetFullPath(path);
		if (!File.Exists(System.IO.Path.Combine(root, BenchmarkCatalog.GameExe)))
		{
			return null;
		}

		foreach (var file in Directory.EnumerateFiles(root, "*.exe", ExeOptions))
		{
			var profile = BenchmarkCatalog.FindByLauncherExe(System.IO.Path.GetFileName(file));
			if (profile is not null)
			{
				return new BenchmarkSource(
					BenchmarkSourceKind.Folder, root, profile, "", 0, null);
			}
		}

		return null;
	}

	private static BenchmarkSource? TryOpenZip(string path)
	{
		var file = new FileInfo(System.IO.Path.GetFullPath(path));
		// Only reads the central directory at the end of the file, not the data
		using var archive = ZipFile.OpenRead(file.FullName);
		var names = archive.Entries
			.Select(entry => entry.FullName)
			.ToHashSet(StringComparer.Ordinal);

		foreach (var name in names)
		{
			var slash = name.LastIndexOf('/');
			var prefix = name[..(slash + 1)];
			// The benchmark root is the zip root, or one folder deep in a re-packed zip
			if (prefix.Count(character => character == '/') > 1)
			{
				continue;
			}

			var profile = BenchmarkCatalog.FindByLauncherExe(name[(slash + 1)..]);
			if (profile is not null && names.Contains(prefix + BenchmarkCatalog.GameExe))
			{
				return new BenchmarkSource(
					BenchmarkSourceKind.Zip, file.FullName, profile, prefix, file.Length,
					file.FullName);
			}
		}

		return null;
	}

	/// <summary>A cached copy, rebuilt from the marker written when it was extracted.</summary>
	internal static BenchmarkSource? FromCache(string directory, CacheMarker marker)
	{
		var profile = BenchmarkCatalog.FindById(marker.ProfileId);
		return profile is null
			? null
			: new BenchmarkSource(
				BenchmarkSourceKind.Extracted, directory, profile, "", marker.SourceLength,
				marker.SourcePath);
	}
}
