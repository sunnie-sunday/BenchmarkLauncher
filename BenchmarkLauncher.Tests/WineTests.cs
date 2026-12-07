// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using BenchmarkLauncher.Wine;

namespace BenchmarkLauncher.Tests;

public class WineTests
{
	[Theory]
	[InlineData("ID=arch\nNAME=\"Arch Linux\"", WineDistro.Arch)]
	[InlineData("ID=fedora", WineDistro.Fedora)]
	[InlineData("ID=debian", WineDistro.Ubuntu)]
	[InlineData("ID=org.freedesktop.platform\nNAME=archlike", WineDistro.Ubuntu)]
	internal void PicksTheWineBuildForTheDistribution(string osRelease, WineDistro expected)
	{
		Assert.Equal(expected, WineDistroDetection.FromOsRelease(osRelease));
	}

	[Fact]
	public void BuildsWineEnvironmentLikeXivLauncher()
	{
		var settings = new WineSettings(
			Sync: WineSync.ESync, Hud: DxvkHud.Fps, GameMode: true,
			ExtraEnvironment: "MANGOHUD=1 DXVK_HUD=full");

		var environment = CompatibilityTools.BuildEnvironment(settings, "/prefix", "libfoo.so");

		Assert.Equal("/prefix", environment["WINEPREFIX"]);
		Assert.Equal(
			"msquic=,mscoree=n,b;d3d9,d3d11,d3d10core,dxgi=n,b", environment["WINEDLLOVERRIDES"]);
		Assert.Equal("1", environment["WINEESYNC"]);
		Assert.False(environment.ContainsKey("WINEFSYNC"));
		Assert.Equal("libfoo.so:libgamemodeauto.so.0", environment["LD_PRELOAD"]);
		Assert.Equal("1", environment["MANGOHUD"]);
		Assert.Equal("full", environment["DXVK_HUD"]);

		var wined3d = CompatibilityTools.BuildEnvironment(
			settings with { Dxvk = DxvkVersion.Disabled }, "/prefix", null);
		Assert.EndsWith("dxgi=b", wined3d["WINEDLLOVERRIDES"]);
	}

	[Fact]
	public async Task InstallsAVerifiedArchiveAndRejectsAnAlteredOne()
	{
		using var temp = new TempDirectory();
		var archive = CreateArchive(temp, "dxvk-test");
		var checksum = Convert.ToHexStringLower(SHA512.HashData(File.ReadAllBytes(archive)));
		var tools = temp.Combine("tools");
		Directory.CreateDirectory(tools);
		var cancellationToken = TestContext.Current.CancellationToken;

		await Assert.ThrowsAsync<InvalidDataException>(() => ToolInstaller.InstallAsync(
			new ToolRelease("dxvk-test", "", [new string('0', 128)]), archive, tools,
			cancellationToken));
		Assert.Empty(Directory.EnumerateFileSystemEntries(tools));

		await ToolInstaller.InstallAsync(
			new ToolRelease("dxvk-test", "", [checksum]), archive, tools, cancellationToken);
		Assert.True(File.Exists(Path.Combine(tools, "dxvk-test", "x64", "d3d11.dll")));
		Assert.Equal(["dxvk-test"], Directory.EnumerateFileSystemEntries(tools)
			.Select(Path.GetFileName));
	}

	/// <summary>A .tar.gz holding <c>name/x64/d3d11.dll</c>, like a DXVK release.</summary>
	private static string CreateArchive(TempDirectory temp, string name)
	{
		var content = Directory.CreateDirectory(temp.Combine("content", name, "x64")).FullName;
		File.WriteAllText(Path.Combine(content, "d3d11.dll"), "dll");
		var archive = temp.Combine(name + ".tar.gz");
		using (var file = File.Create(archive))
		using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
		{
			TarFile.CreateFromDirectory(
				temp.Combine("content", name), gzip, includeBaseDirectory: true);
		}

		return archive;
	}
}
