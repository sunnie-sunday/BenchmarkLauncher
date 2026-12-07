// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Buffers.Binary;
using System.Reflection.PortableExecutable;

namespace BenchmarkLauncher.Benchmarks;

/// <summary>
/// Reads the icon of a benchmark's official launcher from its Windows resources, without
/// running it. The icon is read from the user's own copy at runtime and never bundled.
/// </summary>
internal static class LauncherIcon
{
	// Resource types, from the Windows SDK: RT_ICON holds one image, RT_GROUP_ICON lists them
	private const uint IconType = 3;
	private const uint IconGroupType = 14;

	private static readonly byte[] PngSignature = [0x89, (byte)'P', (byte)'N', (byte)'G'];

	/// <summary>
	/// The largest image of the program's first icon, as a file an image decoder reads: the
	/// PNG itself when stored as one (256 × 256), or else a one-image <c>.ico</c> file.
	/// Null when the program has no icon or isn't a valid Windows program.
	/// </summary>
	public static byte[]? Read(Stream program)
	{
		try
		{
			using var pe = new PEReader(program, PEStreamOptions.LeaveOpen);
			var directory = pe.PEHeaders.PEHeader?.ResourceTableDirectory;
			if (directory is not { Size: > 0 } table)
			{
				return null;
			}

			var resources = Data(pe, table.RelativeVirtualAddress, table.Size);
			if (Leaf(resources, IconGroupType, null) is not { } group)
			{
				return null;
			}

			var groupData = Data(pe, group.Address, group.Size);
			var best = LargestImage(groupData);
			if (best is not { } entry
				|| Leaf(resources, IconType, entry.Id) is not { } image)
			{
				return null;
			}

			var imageData = Data(pe, image.Address, image.Size);
			return imageData.AsSpan().StartsWith(PngSignature)
				? imageData
				: IcoFile(groupData.AsSpan(entry.Offset, 12), imageData);
		}
		catch (Exception exception) when (exception is BadImageFormatException
			or ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidOperationException)
		{
			return null;
		}
	}

	/// <summary>
	/// The icon group's largest image, 256 px being written as 0: its 14-byte entry's offset
	/// and its RT_ICON id. Ties go to the most colors.
	/// </summary>
	private static (int Offset, uint Id)? LargestImage(byte[] group)
	{
		var count = BinaryPrimitives.ReadUInt16LittleEndian(group.AsSpan(4));
		(int Offset, uint Id)? best = null;
		var bestScore = -1;
		for (var index = 0; index < count; index++)
		{
			var offset = 6 + (index * 14);
			var size = group[offset] == 0 ? 256 : group[offset];
			var bits = BinaryPrimitives.ReadUInt16LittleEndian(group.AsSpan(offset + 6));
			if ((size * 256) + bits > bestScore)
			{
				bestScore = (size * 256) + bits;
				best = (offset, BinaryPrimitives.ReadUInt16LittleEndian(group.AsSpan(offset + 12)));
			}
		}

		return best;
	}

	/// <summary>
	/// Walks the resource tree (type, name, language): the data of the given type's resource
	/// with that id, or its first one, in its first language.
	/// </summary>
	private static (int Address, int Size)? Leaf(byte[] resources, uint type, uint? id)
	{
		if (Entry(resources, 0, type) is not { } names
			|| Entry(resources, names, id) is not { } languages
			|| Entry(resources, languages, null) is not { } leaf)
		{
			return null;
		}

		var data = resources.AsSpan(leaf);
		return ((int)BinaryPrimitives.ReadUInt32LittleEndian(data),
			(int)BinaryPrimitives.ReadUInt32LittleEndian(data[4..]));
	}

	/// <summary>
	/// In the directory at <paramref name="offset"/>, the target of the entry with that
	/// numeric id, or of the first entry: an offset in the resource section.
	/// </summary>
	private static int? Entry(byte[] resources, int offset, uint? id)
	{
		var directory = resources.AsSpan(offset);
		var count = BinaryPrimitives.ReadUInt16LittleEndian(directory[12..])
			+ BinaryPrimitives.ReadUInt16LittleEndian(directory[14..]);
		for (var index = 0; index < count; index++)
		{
			var entry = directory[(16 + (index * 8))..];
			if (id is null || BinaryPrimitives.ReadUInt32LittleEndian(entry) == id)
			{
				// The high bit marks a subdirectory, which the offset points to either way
				return (int)(BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]) & 0x7FFFFFFF);
			}
		}

		return null;
	}

	private static byte[] Data(PEReader pe, int address, int size)
	{
		return [.. pe.GetSectionData(address).GetContent(0, size)];
	}

	/// <summary>
	/// A <c>.ico</c> file of one image: the header, the group's entry for it (its first 12
	/// bytes are the same in both) with the image's offset, then the image.
	/// </summary>
	private static byte[] IcoFile(ReadOnlySpan<byte> groupEntry, byte[] image)
	{
		const int HeaderSize = 6 + 16;
		var file = new byte[HeaderSize + image.Length];
		BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(2), 1); // type: icon
		BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(4), 1); // one image
		groupEntry.CopyTo(file.AsSpan(6));
		BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(18), HeaderSize);
		image.CopyTo(file, HeaderSize);
		return file;
	}
}
