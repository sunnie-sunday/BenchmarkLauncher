// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.IO.Compression;
using System.Text;

namespace BenchmarkLauncher.Tests;

/// <summary>A temporary folder deleted after each test.</summary>
public sealed class TempDirectory : IDisposable
{
	public TempDirectory()
	{
		Path = Directory.CreateTempSubdirectory("benchmarklauncher-tests-").FullName;
	}

	public string Path { get; }

	public string Combine(params string[] parts)
	{
		return System.IO.Path.Combine([Path, .. parts]);
	}

	/// <summary>
	/// Writes a zip whose entries hold their own name as text (directories end in /).
	/// </summary>
	public string CreateZip(string fileName, params string[] entryNames)
	{
		var path = Combine(fileName);
		if (File.Exists(path))
		{
			File.Delete(path);
		}

		using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
		foreach (var name in entryNames)
		{
			var entry = archive.CreateEntry(name);
			if (!name.EndsWith('/'))
			{
				using var stream = entry.Open();
				stream.Write(Encoding.UTF8.GetBytes(name));
			}
		}

		return path;
	}

	/// <summary>Minimal layout of an official benchmark zip, under an optional folder.</summary>
	public string CreateBenchmarkZip(
		string fileName, string launcherExe, string prefix = "", params string[] extra)
	{
		string[] names =
		[
			prefix + launcherExe,
			prefix + "game/",
			prefix + "game/ffxiv_dx11.exe",
			prefix + "game/sqpack/ffxiv/000000.win32.dat0",
			prefix + "data/data.txt",
			.. extra,
		];
		return CreateZip(fileName, names);
	}

	public void Dispose()
	{
		Directory.Delete(Path, recursive: true);
	}
}
