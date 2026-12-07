// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Buffers.Binary;
using BenchmarkLauncher.Benchmarks;

namespace BenchmarkLauncher.Tests;

public class LauncherIconTests
{
	private const int SectionAddress = 0x1000;
	private const int SectionOffset = 0x200;

	private static readonly byte[] Png = [0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2, 3];
	private static readonly byte[] Bitmap = [40, 0, 0, 0, 4, 5, 6];

	[Fact]
	public void ReadsTheLargestImageAsPng()
	{
		// A 32 px bitmap, then the 256 px PNG (written as size 0)
		using var program = Program((32, 1, Bitmap), (0, 2, Png));

		Assert.Equal(Png, LauncherIcon.Read(program));
	}

	[Fact]
	public void WrapsABitmapInAnIcoFile()
	{
		using var program = Program((32, 1, Bitmap), (16, 2, Png));

		var ico = LauncherIcon.Read(program)!;

		Assert.Equal<byte>([0, 0, 1, 0, 1, 0, 32, 32], ico[..8]);
		Assert.Equal(22, BinaryPrimitives.ReadInt32LittleEndian(ico.AsSpan(18)));
		Assert.Equal(Bitmap, ico[22..]);
	}

	[Fact]
	public void IgnoresProgramsWithoutIcon()
	{
		using var managed = File.OpenRead(typeof(LauncherIcon).Assembly.Location);
		using var junk = new MemoryStream(new byte[64]);

		Assert.Null(LauncherIcon.Read(managed));
		Assert.Null(LauncherIcon.Read(junk));
	}

	/// <summary>
	/// A minimal 64-bit Windows program with one resource section: an icon group listing
	/// the images, each an RT_ICON resource.
	/// </summary>
	private static MemoryStream Program(params (byte Size, ushort Id, byte[] Data)[] images)
	{
		var resources = Resources(images);
		var file = new byte[SectionOffset + resources.Length];
		var span = file.AsSpan();
		"MZ"u8.CopyTo(span);
		BinaryPrimitives.WriteInt32LittleEndian(span[0x3C..], 0x40);
		"PE\0\0"u8.CopyTo(span[0x40..]);

		var coff = span[0x44..];
		BinaryPrimitives.WriteUInt16LittleEndian(coff, 0x8664); // x64
		BinaryPrimitives.WriteUInt16LittleEndian(coff[2..], 1); // one section
		BinaryPrimitives.WriteUInt16LittleEndian(coff[16..], 240); // optional header size
		BinaryPrimitives.WriteUInt16LittleEndian(coff[18..], 0x22); // executable, large address

		var optional = span[0x58..];
		BinaryPrimitives.WriteUInt16LittleEndian(optional, 0x20B); // PE32+
		BinaryPrimitives.WriteInt32LittleEndian(optional[32..], 0x1000); // section alignment
		BinaryPrimitives.WriteInt32LittleEndian(optional[36..], 0x200); // file alignment
		BinaryPrimitives.WriteInt32LittleEndian(optional[56..], SectionAddress + 0x1000);
		BinaryPrimitives.WriteInt32LittleEndian(optional[60..], SectionOffset); // headers size
		BinaryPrimitives.WriteInt32LittleEndian(optional[108..], 16); // data directories
		BinaryPrimitives.WriteInt32LittleEndian(optional[128..], SectionAddress); // resources
		BinaryPrimitives.WriteInt32LittleEndian(optional[132..], resources.Length);

		var section = span[(0x58 + 240)..];
		".rsrc"u8.CopyTo(section);
		BinaryPrimitives.WriteInt32LittleEndian(section[8..], resources.Length);
		BinaryPrimitives.WriteInt32LittleEndian(section[12..], SectionAddress);
		BinaryPrimitives.WriteInt32LittleEndian(section[16..], resources.Length);
		BinaryPrimitives.WriteInt32LittleEndian(section[20..], SectionOffset);
		BinaryPrimitives.WriteUInt32LittleEndian(section[36..], 0x40000040); // readable data

		resources.CopyTo(span[SectionOffset..]);
		return new MemoryStream(file);
	}

	/// <summary>
	/// The resource tree, type then id then language, each directory with one entry
	/// except for the images, followed by the data entries and the data.
	/// </summary>
	private static byte[] Resources((byte Size, ushort Id, byte[] Data)[] images)
	{
		var group = new byte[6 + (14 * images.Length)];
		BinaryPrimitives.WriteUInt16LittleEndian(group.AsSpan(2), 1);
		BinaryPrimitives.WriteUInt16LittleEndian(group.AsSpan(4), (ushort)images.Length);
		for (var index = 0; index < images.Length; index++)
		{
			var entry = group.AsSpan(6 + (14 * index));
			entry[0] = entry[1] = images[index].Size;
			BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1); // planes
			BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], 32); // bits per pixel
			BinaryPrimitives.WriteInt32LittleEndian(entry[8..], images[index].Data.Length);
			BinaryPrimitives.WriteUInt16LittleEndian(entry[12..], images[index].Id);
		}

		// Leaves: the group's data, then each image's
		var leaves = new List<(uint Id, byte[] Data)> { (0x7F00, group) };
		leaves.AddRange(images.Select(image => ((uint)image.Id, image.Data)));

		var output = new List<byte>();
		var patches = new List<(int At, Func<int> Target)>();
		void Directory(params (uint Id, Func<int> Target, bool IsDirectory)[] entries)
		{
			var header = new byte[16];
			BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(14), (ushort)entries.Length);
			output.AddRange(header);
			foreach (var (id, target, isDirectory) in entries)
			{
				var at = output.Count;
				output.AddRange(BitConverter.GetBytes(id));
				output.AddRange(new byte[4]);
				patches.Add((at + 4, () => target() | (isDirectory ? int.MinValue : 0)));
			}
		}

		var offsets = new Dictionary<string, int>();
		Func<int> At(string name)
		{
			return () => offsets[name];
		}

		offsets["root"] = output.Count;
		Directory((3, At("icons"), true), (14, At("groups"), true));
		offsets["icons"] = output.Count;
		Directory([.. images.Select(image => ((uint)image.Id, At($"language{image.Id}"), true))]);
		offsets["groups"] = output.Count;
		Directory((0x7F00, At("language32512"), true));
		foreach (var (id, _) in leaves)
		{
			offsets[$"language{id}"] = output.Count;
			Directory((0x409, At($"leaf{id}"), false));
		}

		foreach (var (id, data) in leaves)
		{
			offsets[$"leaf{id}"] = output.Count;
			var leaf = new byte[16];
			patches.Add((output.Count, () => SectionAddress + offsets[$"data{id}"]));
			BinaryPrimitives.WriteInt32LittleEndian(leaf.AsSpan(4), data.Length);
			output.AddRange(leaf);
		}

		foreach (var (id, data) in leaves)
		{
			offsets[$"data{id}"] = output.Count;
			output.AddRange(data);
		}

		var bytes = output.ToArray();
		foreach (var (at, target) in patches)
		{
			BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), target());
		}

		return bytes;
	}
}
