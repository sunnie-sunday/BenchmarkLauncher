// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Text;
using BenchmarkLauncher.Benchmarks;

namespace BenchmarkLauncher.Tests;

public class GraphicsAdaptersTests
{
	[Theory]
	[InlineData("shadowbringers")]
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
		var entries = GraphicsAdapters.Entries(GraphicsAdapters.Parse(file, profile));

		Assert.Equal(file.Length, file.Position);
		Assert.Equal(
			[
				new("ADAPTER_DX11", @"Graphics Card(\\.\DISPLAY1)"),
				new("GPU_INFO_DX11", "Graphics Card(VRAM 16368 MB)"),
			],
			entries);
	}

	/// <summary>One card's record, each monitor with two display modes.</summary>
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
			writer.Write(new byte[24 + 8 + (profile.Id == "evercold" ? 8 : 0)]);
			writer.Write("RESO"u8);
			writer.Write(2u);
			writer.Write(new byte[2 * 28]);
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
