// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;
using System.Text;
using BenchmarkLauncher.Settings;
using BenchmarkLauncher.Wine;

namespace BenchmarkLauncher.Benchmarks;

/// <summary>A monitor and the display modes it offers, without duplicates.</summary>
/// <param name="Name">Its device name, e.g. <c>\\.\DISPLAY1</c>.</param>
/// <param name="Modes">Its display modes, without duplicates.</param>
/// <param name="DisplaySize">
/// Its desktop size, when the benchmark's helper reports it (Evercold only).
/// </param>
internal sealed record DisplayMonitor(
	string Name, IReadOnlyList<ScreenSize> Modes, ScreenSize? DisplaySize = null);

/// <summary>A graphics card as DirectX reports it in the Wine prefix, with its monitors.</summary>
/// <param name="DedicatedVideoMemory">Its own memory (VRAM), in bytes.</param>
internal sealed record GraphicsAdapter(
	string Name,
	uint VendorId,
	uint DeviceId,
	ulong DedicatedVideoMemory,
	IReadOnlyList<DisplayMonitor> Monitors)
{
	/// <summary>Microsoft's software renderer, which the official launchers leave out.</summary>
	public bool IsSoftware => VendorId == 0x1414 && DeviceId == 0x8C;

	/// <summary>The card as the official launchers show it, e.g. in the overlay.</summary>
	public string Info => string.Create(
		CultureInfo.InvariantCulture, $"{Name}(VRAM {DedicatedVideoMemory >> 20} MB)");

	/// <summary>
	/// The <c>[EVN]</c> entries naming the card, as the official launchers write them:
	/// <c>ADAPTER_DX11</c> with its first monitor, <c>GPU_INFO_DX11</c> with its VRAM.
	/// </summary>
	public IReadOnlyList<KeyValuePair<string, string>> Entries =>
	[
		new(GraphicsAdapters.AdapterKey, $"{Name}({Monitors[0].Name})"),
		new(GraphicsAdapters.InfoKey, Info),
	];
}

/// <summary>
/// Finds the graphics card the game will use, with the helper every benchmark ships for its
/// launcher, <c>GraphAdapterDesc.exe</c>. Run in the prefix, it sees the cards as the game
/// does, through DXVK, and writes them to <c>data/DxgiDesc.dat</c>.
/// </summary>
internal static class GraphicsAdapters
{
	public const string AdapterKey = "ADAPTER_DX11";
	public const string InfoKey = "GPU_INFO_DX11";

	/// <summary>
	/// The <c>[EVN]</c> keys naming the card, removed when it can't be found so the overlay
	/// doesn't show a previous card.
	/// </summary>
	public static readonly IReadOnlyList<string> IniKeys = [AdapterKey, InfoKey];

	private const string OutputFile = "data/DxgiDesc.dat";

	/// <summary>
	/// The card the game uses by default, or null if it can't be found: it only labels the
	/// overlay and the score report, and lists the monitor's resolutions.
	/// </summary>
	public static async Task<GraphicsAdapter?> DetectAsync(
		CompatibilityTools tools,
		BenchmarkProfile profile,
		string directory,
		string logFile,
		CancellationToken cancellationToken = default)
	{
		var helper = Path.Combine(directory, HelperPath(profile));
		var output = Path.Combine(directory, OutputFile);
		if (!File.Exists(helper))
		{
			return null;
		}

		File.Delete(output);
		await tools.RunAsync(
			helper, ["/x", OutputFile.Replace('/', '\\')], directory, logFile, cancellationToken);
		try
		{
			await using var stream = File.OpenRead(output);
			return Default(Parse(stream, profile));
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException)
		{
			return null;
		}
	}

	/// <summary>
	/// The first card with a monitor, as the official launchers pick by default, leaving out
	/// Microsoft's software renderer.
	/// </summary>
	internal static GraphicsAdapter? Default(IReadOnlyList<GraphicsAdapter> adapters)
	{
		return adapters.FirstOrDefault(
			adapter => !adapter.IsSoftware && adapter.Monitors.Count > 0);
	}

	/// <summary>
	/// Reads the helper's file: a <c>DXGI</c> header, then for each card an <c>ADAP</c>
	/// record with its DXGI description, its <c>MONI</c> monitors and their <c>RESO</c>
	/// display modes. Dawntrail added a DLSS flag to each card and Evercold the desktop size
	/// to each monitor (see <c>docs/ARCHITECTURE.md</c>).
	/// </summary>
	internal static IReadOnlyList<GraphicsAdapter> Parse(Stream stream, BenchmarkProfile profile)
	{
		var hasDlssFlag = profile.Id is "dawntrail" or "evercold";
		var hasDisplaySize = profile.Id is "evercold";
		using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
		Expect(reader, "DXGI");
		reader.ReadUInt32(); // format version
		var count = reader.ReadUInt32();
		reader.ReadUInt32();

		var adapters = new List<GraphicsAdapter>();
		for (var index = 0; index < count; index++)
		{
			Expect(reader, "ADAP");
			reader.ReadUInt32(); // record size
			var name = Text(reader.ReadBytes(256));
			var vendor = reader.ReadUInt32();
			var device = reader.ReadUInt32();
			Skip(reader, 8); // subsystem, revision
			var videoMemory = reader.ReadUInt64();
			Skip(reader, 16 + 8); // dedicated and shared system memory, LUID
			if (hasDlssFlag)
			{
				Skip(reader, 8); // DLSS support, padding
			}

			var monitors = new List<DisplayMonitor>();
			var monitorCount = reader.ReadUInt32();
			for (var monitor = 0; monitor < monitorCount; monitor++)
			{
				Expect(reader, "MONI");
				var monitorName = Text(reader.ReadBytes(64));
				// Desktop rectangle, attached, rotation and monitor handle
				Skip(reader, 24 + 8);
				ScreenSize? displaySize = null;
				if (hasDisplaySize)
				{
					displaySize = new ScreenSize(
						(int)reader.ReadUInt32(), (int)reader.ReadUInt32());
				}

				Expect(reader, "RESO");
				var modes = new List<ScreenSize>();
				var modeCount = reader.ReadUInt32();
				for (var mode = 0; mode < modeCount; mode++)
				{
					var size = new ScreenSize((int)reader.ReadUInt32(), (int)reader.ReadUInt32());
					Skip(reader, 20); // refresh rate, format, scanline order, scaling
					if (!modes.Contains(size))
					{
						modes.Add(size);
					}
				}

				monitors.Add(new DisplayMonitor(monitorName, modes, displaySize));
			}

			adapters.Add(new GraphicsAdapter(name, vendor, device, videoMemory, monitors));
		}

		return adapters;
	}

	/// <summary>Where each benchmark keeps the helper.</summary>
	private static string HelperPath(BenchmarkProfile profile)
	{
		return profile.Id is "shadowbringers" or "endwalker"
			? "launcher_dxgi/GraphAdapterDesc.exe"
			: "game/GraphAdapterDesc.exe";
	}

	private static void Expect(BinaryReader reader, string marker)
	{
		if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != marker)
		{
			throw new InvalidDataException($"{OutputFile} has no {marker} record where expected.");
		}
	}

	private static void Skip(BinaryReader reader, long bytes)
	{
		reader.BaseStream.Seek(bytes, SeekOrigin.Current);
	}

	/// <summary>A fixed-size UTF-16 field, ending at its first null character.</summary>
	private static string Text(byte[] field)
	{
		var text = Encoding.Unicode.GetString(field);
		var end = text.IndexOf('\0');
		return end < 0 ? text : text[..end];
	}
}
