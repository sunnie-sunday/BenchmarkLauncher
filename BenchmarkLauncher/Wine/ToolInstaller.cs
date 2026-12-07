// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

// Ported from XIVLauncher.Core (GPLv3) by goatcorp:
// src/XIVLauncher.Common.Unix/Compatibility/CompatUtil.cs (EnsureChecksumMatch)
// src/XIVLauncher.Common.Unix/Compatibility/CompatibilityTools.cs (DownloadTool)

using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;

namespace BenchmarkLauncher.Wine;

/// <summary>Progress of a download, in bytes. The total is unknown for some servers.</summary>
internal readonly record struct DownloadProgress(string Name, long BytesDone, long? BytesTotal);

/// <summary>
/// Downloads a Wine or DXVK release once into a tools folder, checking its SHA-512 before
/// extracting it. Unlike upstream, the download streams to disk instead of memory, and the
/// archive extracts to a partial folder first so a failure never leaves a broken tool.
/// </summary>
internal sealed class ToolInstaller(HttpClient http)
{
	private const int BufferSize = 1 << 20;

	/// <summary>Installs the release into <paramref name="directory"/> if missing.</summary>
	/// <returns>The release's folder.</returns>
	public async Task<string> EnsureAsync(
		ToolRelease release,
		string directory,
		IProgress<DownloadProgress>? progress = null,
		CancellationToken cancellationToken = default)
	{
		var target = Path.Combine(directory, release.Name);
		if (Directory.Exists(target))
		{
			return target;
		}

		Directory.CreateDirectory(directory);
		var archive = Path.Combine(directory, release.Name + ".download");
		try
		{
			await DownloadAsync(release, archive, progress, cancellationToken);
			await InstallAsync(release, archive, directory, cancellationToken);
		}
		finally
		{
			File.Delete(archive);
		}

		return target;
	}

	/// <summary>
	/// Checks the archive against the release's checksums, then extracts its
	/// <see cref="ToolRelease.Name"/> folder into <paramref name="directory"/>.
	/// </summary>
	internal static async Task InstallAsync(
		ToolRelease release,
		string archive,
		string directory,
		CancellationToken cancellationToken = default)
	{
		string checksum;
		await using (var stream = File.OpenRead(archive))
		{
			var hash = await SHA512.HashDataAsync(stream, cancellationToken);
			checksum = Convert.ToHexStringLower(hash);
		}

		if (!release.Checksums.Contains(checksum, StringComparer.OrdinalIgnoreCase))
		{
			throw new InvalidDataException(
				$"{release.Name} failed its SHA-512 check: the download is corrupt or altered.");
		}

		var staging = Path.Combine(directory, release.Name + ".partial");
		DeleteDirectory(staging);
		Directory.CreateDirectory(staging);
		try
		{
			// tar handles .tar.xz, which .NET can't read
			await RunTarAsync(archive, staging, cancellationToken);
			var extracted = Path.Combine(staging, release.Name);
			if (!Directory.Exists(extracted))
			{
				throw new InvalidDataException($"The archive has no {release.Name} folder.");
			}

			Directory.Move(extracted, Path.Combine(directory, release.Name));
		}
		finally
		{
			DeleteDirectory(staging);
		}
	}

	private async Task DownloadAsync(
		ToolRelease release,
		string path,
		IProgress<DownloadProgress>? progress,
		CancellationToken cancellationToken)
	{
		using var response = await http.GetAsync(
			release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
		response.EnsureSuccessStatusCode();
		var total = response.Content.Headers.ContentLength;

		await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
		await using var output = File.Create(path);
		var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
		try
		{
			var done = 0L;
			var clock = Stopwatch.StartNew();
			int read;
			while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
			{
				await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
				done += read;
				if (clock.ElapsedMilliseconds >= 100)
				{
					clock.Restart();
					progress?.Report(new DownloadProgress(release.Name, done, total));
				}
			}

			progress?.Report(new DownloadProgress(release.Name, done, total));
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer);
		}
	}

	private static async Task RunTarAsync(
		string archive, string destination, CancellationToken cancellationToken)
	{
		var startInfo = new ProcessStartInfo("tar")
		{
			ArgumentList = { "-xf", archive, "-C", destination },
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		using var tar = Process.Start(startInfo)
			?? throw new IOException("Could not start tar.");
		var errors = tar.StandardError.ReadToEndAsync(CancellationToken.None);
		try
		{
			await tar.WaitForExitAsync(cancellationToken);
		}
		catch (OperationCanceledException)
		{
			tar.Kill(entireProcessTree: true);
			throw;
		}
		if (tar.ExitCode != 0)
		{
			throw new IOException($"tar failed ({tar.ExitCode}): {(await errors).Trim()}");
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
