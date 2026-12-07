// SPDX-License-Identifier: GPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 https://github.com/sunnie-sunday/BenchmarkLauncher/

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BenchmarkLauncher.Common;

/// <summary>
/// Turns an RTF document into plain text, enough for license agreements: paragraphs, tabs,
/// Unicode characters and escaped bytes in each font's character set (Japanese included).
/// Formatting, pictures, fields and the font, colour and style tables are dropped.
/// </summary>
internal static partial class RtfText
{
	// Groups holding data rather than text
	private static readonly HashSet<string> SkippedDestinations = new(StringComparer.Ordinal)
	{
		"colortbl", "stylesheet", "info", "pict", "object", "fldinst",
		"header", "headerl", "headerr", "headerf", "footer", "footerl", "footerr", "footerf",
		"listtable", "listoverridetable", "rsidtbl", "generator", "xmlnstbl", "themedata",
		"colorschememapping", "latentstyles", "datastore", "mmathPr", "pgdsctbl",
	};

	private static readonly Dictionary<string, char> Symbols = new(StringComparer.Ordinal)
	{
		["par"] = '\n',
		["line"] = '\n',
		["row"] = '\n',
		["sect"] = '\n',
		["page"] = '\n',
		["tab"] = '\t',
		["cell"] = '\t',
		["emdash"] = '\u2014',
		["endash"] = '\u2013',
		["bullet"] = '\u2022',
		["lquote"] = '\u2018',
		["rquote"] = '\u2019',
		["ldblquote"] = '\u201c',
		["rdblquote"] = '\u201d',
	};

	static RtfText()
	{
		// Code pages like Shift-JIS (932) aren't available in .NET until registered
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}

	public static string ToPlainText(string rtf)
	{
		var reader = new Reader();
		var index = 0;
		while (index < rtf.Length)
		{
			var character = rtf[index++];
			switch (character)
			{
				case '{':
					reader.OpenGroup();
					break;
				case '}':
					reader.CloseGroup();
					break;
				case '\r' or '\n':
					// Line breaks in RTF source are not text
					break;
				case '\\' when index < rtf.Length:
					index = ReadControl(rtf, index, reader);
					break;
				default:
					reader.Append(character);
					break;
			}
		}

		var text = reader.Finish().Replace("\r", "", StringComparison.Ordinal);
		return ExtraBlankLines().Replace(TrailingSpaces().Replace(text, "\n"), "\n\n").Trim();
	}

	/// <summary>Reads what follows a backslash, returning the index after it.</summary>
	private static int ReadControl(string rtf, int index, Reader reader)
	{
		var next = rtf[index];
		if (next == '\'' && index + 2 < rtf.Length)
		{
			reader.AppendByte(Convert.ToByte(rtf.Substring(index + 1, 2), 16));
			return index + 3;
		}

		if (!char.IsAsciiLetter(next))
		{
			switch (next)
			{
				case '*':
					reader.SkipGroup();
					break;
				case '~':
					reader.Append('\u00a0');
					break;
				case '_':
					reader.Append('\u2011');
					break;
				case '\r' or '\n':
					reader.Append('\n');
					break;
				case '\\' or '{' or '}':
					reader.Append(next);
					break;
			}

			return index + 1;
		}

		var start = index;
		while (index < rtf.Length && char.IsAsciiLetter(rtf[index]))
		{
			index++;
		}

		var word = rtf[start..index];
		var parameterStart = index;
		if (index < rtf.Length && rtf[index] == '-')
		{
			index++;
		}

		while (index < rtf.Length && char.IsAsciiDigit(rtf[index]))
		{
			index++;
		}

		int? parameter = int.TryParse(
			rtf.AsSpan(parameterStart, index - parameterStart),
			NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
			? value
			: null;
		if (index < rtf.Length && rtf[index] == ' ')
		{
			index++;
		}

		reader.ApplyWord(word, parameter);
		return index;
	}

	/// <summary>The code page of an RTF font character set, or null for the document's.</summary>
	private static int? CodePage(int charset)
	{
		return charset switch
		{
			0 or 2 => 1252,
			128 => 932,
			129 => 949,
			134 => 936,
			136 => 950,
			161 => 1253,
			162 => 1254,
			177 => 1255,
			178 => 1256,
			186 => 1257,
			204 => 1251,
			222 => 874,
			238 => 1250,
			_ => null,
		};
	}

	[GeneratedRegex(@"[ \t\u00a0]+\n")]
	private static partial Regex TrailingSpaces();

	[GeneratedRegex(@"\n{3,}")]
	private static partial Regex ExtraBlankLines();

	/// <summary>What a group inherits from its parent and restores when it ends.</summary>
	private record struct Group(bool Skip, bool InFontTable, int UnicodeSkip, int? Font);

	private sealed class Reader
	{
		private readonly StringBuilder text = new();
		private readonly List<byte> bytes = [];
		private readonly Stack<Group> groups = new();
		private readonly Dictionary<int, int> fontCodePages = [];
		private Group group = new(false, false, 1, null);
		private int documentCodePage = 1252;
		private int defaultFont;
		private int? definedFont;

		// Characters to drop after a \u character: its fallback for older readers
		private int pendingFallback;

		public void OpenGroup()
		{
			FlushBytes();
			groups.Push(group);
		}

		public void CloseGroup()
		{
			FlushBytes();
			if (groups.Count > 0)
			{
				group = groups.Pop();
			}
		}

		public void SkipGroup()
		{
			group = group with { Skip = true };
		}

		public void ApplyWord(string word, int? parameter)
		{
			if (group.InFontTable)
			{
				// Only the character set of each font is kept from the font table
				if (word == "f" && parameter is not null)
				{
					definedFont = parameter;
				}
				else if (word == "fcharset" && parameter is not null && definedFont is not null
					&& CodePage(parameter.Value) is { } codePage)
				{
					fontCodePages[definedFont.Value] = codePage;
				}

				return;
			}

			if (word == "fonttbl")
			{
				group = group with { Skip = true, InFontTable = true };
			}
			else if (SkippedDestinations.Contains(word))
			{
				SkipGroup();
			}
			else if (Symbols.TryGetValue(word, out var symbol))
			{
				Append(symbol);
			}
			else if (parameter is { } value)
			{
				ApplyParameter(word, value);
			}
		}

		public void Append(char character)
		{
			if (pendingFallback > 0)
			{
				pendingFallback--;
			}
			else if (!group.Skip)
			{
				FlushBytes();
				text.Append(character);
			}
		}

		/// <summary>
		/// Collects <c>\'hh</c> bytes: a multi-byte character (Shift-JIS) is split across
		/// several, so they are decoded together.
		/// </summary>
		public void AppendByte(byte value)
		{
			if (pendingFallback > 0)
			{
				pendingFallback--;
			}
			else if (!group.Skip)
			{
				bytes.Add(value);
			}
		}

		public string Finish()
		{
			FlushBytes();
			return text.ToString();
		}

		private void ApplyParameter(string word, int value)
		{
			switch (word)
			{
				case "u":
					// Negative values are how RTF writes characters above 32767
					if (!group.Skip)
					{
						FlushBytes();
						text.Append((char)(value < 0 ? value + 65536 : value));
					}

					pendingFallback = group.UnicodeSkip;
					break;
				case "uc":
					group = group with { UnicodeSkip = value };
					break;
				case "f":
					// Bytes already read belong to the previous font
					FlushBytes();
					group = group with { Font = value };
					break;
				case "deff":
					defaultFont = value;
					break;
				case "ansicpg":
					documentCodePage = value;
					break;
			}
		}

		private void FlushBytes()
		{
			if (bytes.Count == 0)
			{
				return;
			}

			var codePage = fontCodePages.TryGetValue(group.Font ?? defaultFont, out var font)
				? font
				: documentCodePage;
			text.Append(Encoding.GetEncoding(codePage).GetString([.. bytes]));
			bytes.Clear();
		}
	}
}
