// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using BenchmarkLauncher.Common;

namespace BenchmarkLauncher.Tests;

public class AppPathsTests
{
	[Fact]
	public void ReadsTheDownloadFolderFromUserDirs()
	{
		using var home = new TempDirectory();
		const string userDirs = "XDG_DOWNLOAD_DIR=\"$HOME/Downloads\"";

		Assert.Equal(
			home.Combine("Downloads"),
			AppPaths.ParseUserDirs(userDirs, "XDG_DOWNLOAD_DIR", home.Path));
	}

	[Fact]
	public void TreatsADisabledDownloadFolderAsUnset()
	{
		Assert.Null(AppPaths.ParseUserDirs(
			"XDG_DOWNLOAD_DIR=\"$HOME\"", "XDG_DOWNLOAD_DIR", "/home/user"));
	}

	[Fact]
	public void FindsTheBundledDownloadsFolderFromARepositoryBuild()
	{
		using var repository = new TempDirectory();
		var downloads = Directory.CreateDirectory(repository.Combine("Downloads")).FullName;
		File.WriteAllText(Path.Combine(downloads, "README.md"), "");
		var output = Directory.CreateDirectory(
			repository.Combine("BenchmarkLauncher", "bin", "Release")).FullName;

		Assert.Equal(downloads, AppPaths.FindBundledDownloads(output));
	}

	[Fact]
	public void TheExecutableIsNamedLikeTheAppFolders()
	{
		// The csproj's AssemblyName names the executable and the avares:// resource URIs
		Assert.Equal(AppPaths.AppName, typeof(AppPaths).Assembly.GetName().Name);
	}
}
