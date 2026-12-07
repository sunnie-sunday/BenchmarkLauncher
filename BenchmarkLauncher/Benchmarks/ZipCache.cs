// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Buffers;
using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace BenchmarkLauncher.Benchmarks;

internal enum CacheState
{
	/// <summary>Never extracted, or the extracted copy was removed or is incomplete.</summary>
	Missing,

	/// <summary>Extracted from this zip version, ready to launch.</summary>
	Ready,
}

/// <summary>Progress of an extraction, in uncompressed bytes.</summary>
internal readonly record struct ExtractionProgress(long BytesDone, long BytesTotal, string Entry)
{
	public double Fraction => BytesTotal == 0 ? 1 : (double)BytesDone / BytesTotal;
}

/// <summary>
/// Written into each extracted folder once complete, recording the zip version it came from
/// so the copy can still be listed after that zip is gone.
/// </summary>
internal sealed record CacheMarker(
	string ProfileId,
	long SourceLength,
	string SourcePath,
	DateTime ExtractedUtc);

/// <summary>Not enough free disk space to extract a benchmark.</summary>
internal sealed class InsufficientSpaceException(long required, long available)
	: IOException($"Extracting needs {required / 1048576} MiB but only {available / 1048576} MiB "
		+ "are free.")
{
	public long Required { get; } = required;

	public long Available { get; } = available;
}

/// <summary>
/// Extracts benchmark zips once into the cache, one folder per zip version named after the
/// benchmark and its size. The game reads its data files at random offsets, which a
/// compressed zip can't serve quickly, so it always runs from an extracted copy.
/// </summary>
internal sealed class ZipCache(string root)
{
	public const string MarkerFileName = ".benchmarklauncher.json";

	private const string PartialSuffix = ".partial";
	private const int BufferSize = 1 << 20;
	// Room left free after extracting, for the game's screenshots, logs and shader caches
	private const long SpaceMargin = 256L << 20;
	private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);
	private static readonly JsonSerializerOptions MarkerJsonOptions =
		new() { WriteIndented = true };

	public string Root { get; } = root;

	/// <summary>Folder the benchmark runs from: the zip's cache folder, or the source.</summary>
	public string GetPath(BenchmarkSource source)
	{
		return source.Kind == BenchmarkSourceKind.Zip
			? Path.Combine(Root, FormattableString.Invariant(
				$"{source.Profile.Id}-{source.Length}"))
			: source.Path;
	}

	/// <summary>
	/// Whether the benchmark can be launched without extracting. The folder name already
	/// identifies the zip version, so a marker (written last) and the game are enough.
	/// </summary>
	public CacheState GetState(BenchmarkSource source)
	{
		if (source.Kind == BenchmarkSourceKind.Folder)
		{
			return CacheState.Ready;
		}

		var path = GetPath(source);
		return ReadMarker(path) is not null
			&& File.Exists(Path.Combine(path, BenchmarkCatalog.GameExe))
			? CacheState.Ready
			: CacheState.Missing;
	}

	/// <summary>
	/// Every copy in the cache with a marker, as <see cref="BenchmarkSourceKind.Extracted"/>
	/// sources. The scanner keeps the ones whose zip it did not find, and
	/// <see cref="GetState"/> decides whether a copy is complete.
	/// </summary>
	public IEnumerable<BenchmarkSource> EnumerateExtracted()
	{
		if (!Directory.Exists(Root))
		{
			yield break;
		}

		foreach (var directory in Directory.EnumerateDirectories(Root))
		{
			if (directory.EndsWith(PartialSuffix, StringComparison.Ordinal))
			{
				continue;
			}

			var marker = ReadMarker(directory);
			var source = marker is null ? null : BenchmarkSource.FromCache(directory, marker);
			if (source is not null)
			{
				yield return source;
			}
		}
	}

	/// <summary>
	/// Extracts the zip into its cache folder, replacing any previous copy of the same version.
	/// Files go to a <c>.partial</c> folder first, renamed only once complete, so a cancelled
	/// or failed extraction never leaves a half-extracted benchmark behind.
	/// </summary>
	/// <returns>The extracted benchmark folder.</returns>
	public Task<string> ExtractAsync(
		BenchmarkSource source,
		IProgress<ExtractionProgress>? progress = null,
		CancellationToken cancellationToken = default)
	{
		if (source.Kind != BenchmarkSourceKind.Zip)
		{
			throw new ArgumentException("Only zip sources are extracted.", nameof(source));
		}

		// Inflating is CPU-bound and the zip API is synchronous: keep it off the UI thread.
		// Extraction always starts so cancellation goes through the one path that cleans up.
		return Task.Run(() => Extract(source, progress, cancellationToken));
	}

	/// <summary>
	/// Deletes the cached copy (and any leftover partial one) of a zip. Never deletes a
	/// benchmark folder the user extracted themselves.
	/// </summary>
	public void Remove(BenchmarkSource source)
	{
		if (source.Kind == BenchmarkSourceKind.Folder)
		{
			throw new ArgumentException("Only cached copies of zips are removed.",
				nameof(source));
		}

		var path = GetPath(source);
		DeleteDirectory(path + PartialSuffix);
		DeleteDirectory(path);
	}

	/// <summary>Size of the extracted copy on disk in bytes, 0 when missing.</summary>
	public long GetSize(BenchmarkSource source)
	{
		var path = GetPath(source);
		if (!Directory.Exists(path))
		{
			return 0;
		}

		return new DirectoryInfo(path)
			.EnumerateFiles("*", SearchOption.AllDirectories)
			.Sum(file => file.Length);
	}

	internal static CacheMarker? ReadMarker(string directory)
	{
		var file = Path.Combine(directory, MarkerFileName);
		try
		{
			return File.Exists(file)
				? JsonSerializer.Deserialize<CacheMarker>(File.ReadAllText(file))
				: null;
		}
		catch (Exception exception) when (
			exception is JsonException or IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	private string Extract(
		BenchmarkSource source,
		IProgress<ExtractionProgress>? progress,
		CancellationToken cancellationToken)
	{
		var final = GetPath(source);
		var partial = final + PartialSuffix;

		using var archive = ZipFile.OpenRead(source.Path);
		var entries = archive.Entries
			.Where(entry => entry.FullName.StartsWith(source.EntryPrefix, StringComparison.Ordinal))
			.ToList();
		var total = entries.Sum(entry => entry.Length);

		Directory.CreateDirectory(Root);
		DeleteDirectory(partial);
		var partialRoot = Directory.CreateDirectory(partial).FullName
			+ Path.DirectorySeparatorChar;

		try
		{
			// Cancel before touching the previous copy: a cancelled re-extract must not
			// delete a cache that is still usable.
			cancellationToken.ThrowIfCancellationRequested();
			// Anything already there is an incomplete copy: free its space before checking
			DeleteDirectory(final);
			EnsureFreeSpace(total);
			var done = 0L;
			var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
			var clock = Stopwatch.StartNew();
			try
			{
				foreach (var entry in entries)
				{
					cancellationToken.ThrowIfCancellationRequested();
					var name = entry.FullName[source.EntryPrefix.Length..];
					if (name.Length == 0)
					{
						continue;
					}

					var target = ResolveInside(partialRoot, name);
					if (name.EndsWith('/'))
					{
						Directory.CreateDirectory(target);
						continue;
					}

					Directory.CreateDirectory(Path.GetDirectoryName(target)!);
					using (var input = entry.Open())
					using (var output = new FileStream(target, new FileStreamOptions
					{
						Mode = FileMode.CreateNew,
						Access = FileAccess.Write,
						PreallocationSize = entry.Length,
					}))
					{
						int read;
						while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
						{
							cancellationToken.ThrowIfCancellationRequested();
							output.Write(buffer, 0, read);
							done += read;
							if (clock.Elapsed >= ProgressInterval)
							{
								clock.Restart();
								progress?.Report(new ExtractionProgress(done, total, name));
							}
						}
					}

					File.SetLastWriteTimeUtc(target, entry.LastWriteTime.UtcDateTime);
				}
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(buffer);
			}

			var marker = new CacheMarker(
				source.Profile.Id, source.Length, source.Path, DateTime.UtcNow);
			File.WriteAllText(
				Path.Combine(partial, MarkerFileName),
				JsonSerializer.Serialize(marker, MarkerJsonOptions));

			Directory.Move(partial, final);
			progress?.Report(new ExtractionProgress(total, total, ""));
			return final;
		}
		catch
		{
			DeleteDirectory(partial);
			throw;
		}
	}

	/// <summary>
	/// Maps a zip entry name to a path inside the destination, rejecting names that would
	/// escape it (<c>../</c>, absolute paths): the "zip slip" attack.
	/// </summary>
	internal static string ResolveInside(string rootWithSeparator, string entryName)
	{
		var path = Path.GetFullPath(Path.Combine(rootWithSeparator, entryName));
		var directory = Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar;
		if (!directory.StartsWith(rootWithSeparator, StringComparison.Ordinal))
		{
			throw new InvalidDataException($"Zip entry '{entryName}' points outside its folder.");
		}

		return path;
	}

	private void EnsureFreeSpace(long required)
	{
		var available = new DriveInfo(Root).AvailableFreeSpace;
		if (available < required + SpaceMargin)
		{
			throw new InsufficientSpaceException(required + SpaceMargin, available);
		}
	}

	private static void DeleteDirectory(string path)
	{
		if (Directory.Exists(path))
		{
			Directory.Delete(path, recursive: true);
		}
	}
}
