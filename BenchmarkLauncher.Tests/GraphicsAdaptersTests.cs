// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Text;
using BenchmarkLauncher.Benchmarks;
using BenchmarkLauncher.Settings;

namespace BenchmarkLauncher.Tests;

public class GraphicsAdaptersTests
{
	[Theory]
	[InlineData("shadowbringers")]
	[InlineData("dawntrail")]
	[InlineData("evercold")]
	public void PicksTheFirstRealCardWithAMonitor(string id)
	{
		var profile = BenchmarkCatalog.FindById(id)!;
		using var file = new MemoryStream();
		using (var writer = new BinaryWriter(file, Encoding.ASCII, leaveOpen: true))
		{
			// Header: format version, three cards, reserved
			writer.Write("DXGI"u8);
			Write(writer, 1, 3, 0);

			// Microsoft's software renderer, a card without monitor, then the one to pick
			Adapter(writer, profile, "Microsoft Basic Render Driver", 0x1414, 0x8C, 0, 1);
			Adapter(writer, profile, "Integrated", 0x1002, 0x164E, 512L << 20, 0);
			Adapter(writer, profile, "Graphics Card", 0x1002, 0x747E, 16368L << 20, 2);
		}

		file.Position = 0;
		var adapter = GraphicsAdapters.Default(GraphicsAdapters.Parse(file, profile));

		Assert.Equal(file.Length, file.Position);
		Assert.Equal(
			[
				new("ADAPTER_DX11", @"Graphics Card(\\.\DISPLAY1)"),
				new("GPU_INFO_DX11", "Graphics Card(VRAM 16368 MB)"),
			],
			adapter?.Entries);
		Assert.Equal([new(800, 600), new(1920, 1080)], adapter?.Monitors[0].Modes);
		Assert.Equal(
			id == "evercold" ? new ScreenSize(1920, 1080) : null,
			adapter?.Monitors[0].DisplaySize);
	}

	[Fact]
	public void OffersTheMonitorsModesOrElseTheTableAndDesktop()
	{
		var evercold = BenchmarkCatalog.FindById("evercold")!;
		ScreenSize[] modes = [new(800, 600), new(1024, 768), new(1600, 900), new(1920, 1080)];

		var detected = ScreenSizes.For(
			evercold, modes, [], ScreenMode.Windowed, null).Select(choice => $"{choice}");
		var fallback = ScreenSizes.For(
			BenchmarkCatalog.FindById("shadowbringers")!, [], [new(2560, 1440)],
			ScreenMode.Windowed, null);

		Assert.Equal(["1920 × 1080", "(1024 × 768)", "(1600 × 900)"], detected);
		Assert.Equal(
			[new(1024, 768), new(1280, 720), new(1920, 1080)],
			fallback.Where(choice => choice.IsOfficial).Select(choice => choice.Size));
		Assert.Equal(17, fallback.Count);
		Assert.Equal("(2560 × 1440)", $"{fallback[^1]}");
	}

	[Fact]
	public void EvercoldHidesModesLargerThanTheDesktopOnlyWhenNotFullScreen()
	{
		var evercold = BenchmarkCatalog.FindById("evercold")!;
		var shadowbringers = BenchmarkCatalog.FindById("shadowbringers")!;
		ScreenSize[] modes = [new(1920, 1080), new(3840, 2160)];
		var desktop = new ScreenSize(1920, 1080);

		var windowed = ScreenSizes.For(
			evercold, modes, [], ScreenMode.Windowed, desktop).Select(choice => choice.Size);
		var fullScreen = ScreenSizes.For(
			evercold, modes, [], ScreenMode.FullScreen, desktop).Select(choice => choice.Size);
		var other = ScreenSizes.For(
			shadowbringers, modes, [], ScreenMode.Windowed, desktop).Select(choice => choice.Size);

		Assert.DoesNotContain(new ScreenSize(3840, 2160), windowed);
		Assert.Contains(new ScreenSize(3840, 2160), fullScreen);
		Assert.Contains(new ScreenSize(3840, 2160), other);
	}

	/// <summary>One card's record, each monitor with two display modes, one repeated.</summary>
	private static void Adapter(
		BinaryWriter writer, BenchmarkProfile profile, string name, uint vendor, uint device,
		long videoMemory, int monitors)
	{
		writer.Write("ADAP"u8);
		writer.Write(0u);
		writer.Write(Field(name, 256));
		Write(writer, vendor, device, 0, 0);
		writer.Write(videoMemory);
		writer.Write(new byte[16 + 8]);
		if (profile.Id is "dawntrail" or "evercold")
		{
			Write(writer, 0, 0);
		}

		writer.Write((uint)monitors);
		for (var monitor = 1; monitor <= monitors; monitor++)
		{
			writer.Write("MONI"u8);
			writer.Write(Field($@"\\.\DISPLAY{monitor}", 64));
			writer.Write(new byte[24 + 8]);
			if (profile.Id == "evercold")
			{
				Write(writer, 1920, 1080);
			}

			writer.Write("RESO"u8);
			writer.Write(3u);
			foreach (var (width, height) in new[] { (800u, 600u), (1920u, 1080u), (1920u, 1080u) })
			{
				Write(writer, width, height);
				writer.Write(new byte[20]);
			}
		}
	}

	private static void Write(BinaryWriter writer, params uint[] values)
	{
		foreach (var value in values)
		{
			writer.Write(value);
		}
	}

	/// <summary>Text in a fixed-size UTF-16 field, padded with nulls.</summary>
	private static byte[] Field(string text, int size)
	{
		var field = new byte[size];
		Encoding.Unicode.GetBytes(text).CopyTo(field, 0);
		return field;
	}
}
