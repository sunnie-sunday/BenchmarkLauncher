// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;
using System.Text;
using BenchmarkLauncher.Wine;

namespace BenchmarkLauncher.Benchmarks;

/// <summary>A graphics card as DirectX reports it in the Wine prefix, with its monitors.</summary>
/// <param name="DedicatedVideoMemory">Its own memory (VRAM), in bytes.</param>
internal sealed record GraphicsAdapter(
	string Name,
	uint VendorId,
	uint DeviceId,
	ulong DedicatedVideoMemory,
	IReadOnlyList<string> Monitors)
{
	/// <summary>Microsoft's software renderer, which the official launchers leave out.</summary>
	public bool IsSoftware => VendorId == 0x1414 && DeviceId == 0x8C;

	/// <summary>The card as the official launchers show it, e.g. in the overlay.</summary>
	public string Info => string.Create(
		CultureInfo.InvariantCulture, $"{Name}(VRAM {DedicatedVideoMemory >> 20} MB)");
}

/// <summary>
/// Finds the graphics card the game will use, with the helper every benchmark ships for its
/// launcher, <c>GraphAdapterDesc.exe</c>. Run in the prefix, it sees the cards as the game
/// does, through DXVK, and writes them to <c>data/DxgiDesc.dat</c>.
/// </summary>
internal static class GraphicsAdapters
{
	private const string OutputFile = "data/DxgiDesc.dat";

	/// <summary>
	/// The <c>[EVN]</c> entries naming the card, as the official launchers write them, or none
	/// if it can't be found: they only label the overlay and the score report.
	/// </summary>
	public static async Task<IReadOnlyList<KeyValuePair<string, string>>> DetectAsync(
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
			return [];
		}

		File.Delete(output);
		await tools.RunAsync(
			helper, ["/x", OutputFile.Replace('/', '\\')], directory, logFile, cancellationToken);
		try
		{
			await using var stream = File.OpenRead(output);
			return Entries(Parse(stream, profile));
		}
		catch (Exception exception) when (exception is IOException or InvalidDataException)
		{
			return [];
		}
	}

	/// <summary>
	/// The first card with a monitor, as the official launchers pick by default:
	/// <c>ADAPTER_DX11</c> names it with its first monitor, <c>GPU_INFO_DX11</c> with its VRAM.
	/// </summary>
	internal static IReadOnlyList<KeyValuePair<string, string>> Entries(
		IReadOnlyList<GraphicsAdapter> adapters)
	{
		var adapter = adapters.FirstOrDefault(
			adapter => !adapter.IsSoftware && adapter.Monitors.Count > 0);
		return adapter is null
			? []
			:
			[
				new("ADAPTER_DX11", $"{adapter.Name}({adapter.Monitors[0]})"),
				new("GPU_INFO_DX11", adapter.Info),
			];
	}

	/// <summary>
	/// Reads the helper's file: a <c>DXGI</c> header, then for each card an <c>ADAP</c>
	/// record with its DXGI description, its <c>MONI</c> monitors and their <c>RESO</c>
	/// display modes. Dawntrail added a DLSS flag to each card and Evercold the display size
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

			var monitors = new List<string>();
			var monitorCount = reader.ReadUInt32();
			for (var monitor = 0; monitor < monitorCount; monitor++)
			{
				Expect(reader, "MONI");
				monitors.Add(Text(reader.ReadBytes(64)));
				// Desktop rectangle, attached, rotation, monitor handle, display size
				Skip(reader, 24 + 8 + (hasDisplaySize ? 8 : 0));
				Expect(reader, "RESO");
				var modes = reader.ReadUInt32();
				Skip(reader, modes * 28L); // width, height, refresh rate, format, scanline, scaling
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
