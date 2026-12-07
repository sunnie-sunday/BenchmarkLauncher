// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

// Ported from XIVLauncher.Core (GPLv3) by goatcorp:
// src/XIVLauncher.Common.Unix/Compatibility/Wine/Releases/*.cs
// src/XIVLauncher.Common.Unix/Compatibility/Dxvk/Releases/*.cs

namespace BenchmarkLauncher.Wine;

/// <summary>Which Wine runs the benchmarks.</summary>
internal enum WineVersion
{
	/// <summary>XIVLauncher's recommended build, based on Wine 10.8.</summary>
	Stable,

	/// <summary>XIVLauncher's testing build: Wine 10.8 with lsteamclient patches.</summary>
	Beta,

	/// <summary>XIVLauncher's build for older systems, based on Wine 8.5.</summary>
	Legacy,

	/// <summary>The <c>wine</c> found in <c>PATH</c>.</summary>
	System,

	/// <summary>A folder holding Wine's binaries, chosen by the user.</summary>
	Custom,
}

/// <summary>Which DXVK translates the game's DirectX 11 to Vulkan.</summary>
internal enum DxvkVersion
{
	/// <summary>DXVK 2.6.1 with GPLAsync patches. Needs Mesa 24.0 or Nvidia 535.</summary>
	Stable,

	/// <summary>DXVK 2.7 with GPLAsync patches. Needs Mesa 25.0 or Nvidia 550.</summary>
	Beta,

	/// <summary>DXVK 1.10.3 with Async patches. Needs Mesa 22.0 or Nvidia 470.</summary>
	Legacy,

	/// <summary>Wine's own OpenGL translation (WineD3D): slow, for comparison only.</summary>
	Disabled,
}

/// <summary>A downloadable tool release, verified by SHA-512 before use.</summary>
/// <param name="Name">The folder the archive extracts to.</param>
/// <param name="Checksums">Accepted SHA-512 hashes (lowercase hex), any one may match.</param>
internal sealed record ToolRelease(
	string Name,
	string DownloadUrl,
	IReadOnlyList<string> Checksums);

/// <summary>
/// The Wine and DXVK builds XIVLauncher.Core downloads, tested by its developers for FINAL
/// FANTASY XIV. To update, copy the name, URL and checksums of upstream's releases.
/// </summary>
internal static class Releases
{
	/// <summary>The managed Wine build for a version and distribution.</summary>
	public static ToolRelease Wine(WineVersion version, WineDistro distro)
	{
		return version switch
		{
			WineVersion.Stable => WineXiv("10.8.r0.a2ca9e4", "-nolsc", distro,
				"a4ff42d8e7a8057f794b3f3f6a686b21411f091c8264acd419869c726a1d21b5"
				+ "94b2e024b7b995fea4fb99f3b4538fdda78eb0ab7a44d0905bc1272102eecf6e",
				"1693253de16618db15ee51e1a96af02330eccccba4dc3f0710a63c920e33d506"
				+ "3c67c6b7d4950b61be61105f14eb301ef861278a057e6b4d31ccf8c58f126e60",
				"3c306bd5e153563ba11befee529d34cef2e9138e23d0d6576f5723719ce86769"
				+ "70ff7196aee122348aef82b3afab8987fafe73ef11601c0e07b297a9aa2fe69d"),
			WineVersion.Beta => WineXiv("10.8.r0.a2ca9e4", "", distro,
				"f5ca302bab5d4fc321800333da76daff6d18230dc24c36fc2f7eda4d918407c3"
				+ "ebbb9c5684c43c1d1110ff28b93503fbdc1b2bc9ad7109462884dcdc415dd5cc",
				"eed98e8eeb176626689f77683620d323ace87662a79ef206394508742be6f1a1"
				+ "a581bcdaae08b1c19c1b8da2b077ec5b2dcb0b4937dd384d1d34b2f573040f8f",
				"675a694f8a66c33222da3b713772f22801dff4e39d803df37e2116c6fe2d5190"
				+ "83d307cbcfcc54e062e667bd811b50b5328f6d42b8e2d85c5efec7666c4bf5e2"),
			WineVersion.Legacy => WineXiv("8.5.r4.g4211bac7", "", distro,
				"832de4d834bdbd6e1e069f13efcb56fa1508c9d7ba0609e1161a52d814f2c6f7"
				+ "c89c8e2d1bcff05da7f0b5cab0662f7e5d57865ab7a5c9d144e6bd55051adee5",
				"5158108788f21f03c895216265824eba0080c6aceacd901a1f60e242ed161db2"
				+ "d6cb65304bbc0187310b08513df2a5c40c62a41838ac1765a422f85387109930",
				"ff77e19d35c598bc5602222d4bb4c0b85ae375f99f9ae0000f847a904ef80c12"
				+ "0d89e59da921ee05fe54b0bd583e9cf1fb7f142b95f3ad2d3aba9891b6605f08"),
			_ => throw new ArgumentOutOfRangeException(nameof(version),
				$"{version} Wine is not downloaded."),
		};
	}

	/// <summary>The DXVK build for a version, or null when DXVK is disabled.</summary>
	public static ToolRelease? Dxvk(DxvkVersion version)
	{
		const string Distrib =
			"https://raw.githubusercontent.com/goatcorp/xlcore-distrib/refs/heads/main/";
		return version switch
		{
			DxvkVersion.Stable => new("dxvk-gplasync-v2.6.1-1",
				Distrib + "dxvk-gplasync-v2.6.1-1.tar.gz",
				["4196972aa26ffd7da94542fef065bdb2a4a0926498fe4834ef75f43dd2a8c393"
				+ "db8b0edffa21a2906f664a99679cfea4c371c5a9577eb025410b76d63df8a872"]),
			DxvkVersion.Beta => new("dxvk-gplasync-v2.7-1",
				Distrib + "dxvk-gplasync-v2.7-1.tar.gz",
				["1fe59a91f3d3a09a132d1f9c3f7e94d47154e53e58f935daa090aa6dea5c8e6c"
				+ "64800334a6f3014751492a2f32002d8ce63e8086284df0b8d4cbace0353e0f3b"]),
			DxvkVersion.Legacy => new("dxvk-async-1.10.3",
				"https://github.com/Sporif/dxvk-async/releases/download/1.10.3/"
				+ "dxvk-async-1.10.3.tar.gz",
				["afc856b859f1c36d919055e471ae1dd1900424ea42139ab8c1ae231fe9617234"
				+ "d1dfa53f6bf0e5d183575a224f2b8bc950f258108607f39cc419823d68f06ff2"]),
			_ => null,
		};
	}

	/// <summary>
	/// A goatcorp/wine-xiv-git release. Upstream accepts any of the three distributions'
	/// checksums for whichever tarball it downloads, and so does this.
	/// </summary>
	private static ToolRelease WineXiv(
		string tag, string suffix, WineDistro distro, params string[] checksums)
	{
		var distroName = distro.ToString().ToLowerInvariant();
		return new ToolRelease(
			$"wine-xiv-staging-fsync-git-{tag}{suffix}",
			$"https://github.com/goatcorp/wine-xiv-git/releases/download/{tag}/"
			+ $"wine-xiv-staging-fsync-git-{distroName}-{tag}{suffix}.tar.xz",
			checksums);
	}
}
