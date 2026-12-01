/*
**    GeneralsOnline Game Services - Backend Services for Command & Conquer Generals Online: Zero Hour
**    Copyright (C) 2025  GeneralsOnline Development Team
**
**    This program is free software: you can redistribute it and/or modify
**    it under the terms of the GNU Affero General Public License as
**    published by the Free Software Foundation, either version 3 of the
**    License, or (at your option) any later version.
**
**    This program is distributed in the hope that it will be useful,
**    but WITHOUT ANY WARRANTY; without even the implied warranty of
**    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
**    GNU Affero General Public License for more details.
**
**    You should have received a copy of the GNU Affero General Public License
**    along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

using System.Globalization;
using System.Text;

namespace GenOnlineService.Portal.Client
{
	public enum PortalMotdTheme
	{
		ZeroHour,
		Generals
	}

	public enum PortalMotdProblem
	{
		// A backslash followed by more than 8 characters that are no colour code: the game shows the line as written
		InvalidCode,
		// The line is a backslash and at most 8 characters: the game shows it as it is, backslash included
		CodeWithoutText,
		// A bracket tag the game does not know, so it shows the tag as written
		UnknownTag,
		// A colour, link or bold tag that is still open at the end of the line
		UnclosedTag,
		// An image line after the fourth: the game shows it as written
		ExtraImage
	}

	// A null colour means the colour of the row
	public sealed record PortalMotdRun(string Text, string? Color, bool Bold);

	// ImageId is set on a row that is exactly [img=<32 lowercase hex>], within the first 4 of the message
	public sealed record PortalMotdRow(string Color, bool Heading, IReadOnlyList<PortalMotdRun> Runs, IReadOnlyList<PortalMotdProblem> Problems, string? ImageId = null);

	// The markup as the game client reads it: {0} is the players online, lines are trimmed, an empty line is a blank row,
	// a leading double backslash shows one, a backslash plus more than 8 characters takes 8 as the ARGB colour, "# " starts a heading,
	// [c=role], [c=#RRGGBB], [b] and [link] nest on a stack of at most 8 and never span lines, "[[" shows one bracket
	public static class PortalMotd
	{
		private const int MaximumDepth = 8;

		// MotdImages.MaximumPerMotd on the host
		public const int MaximumImages = 4;

		private const char Backslash = (char)92;

		private const string White = "#FFFFFF";

		private static readonly Dictionary<string, (string ZeroHour, string Generals)> s_roles = new(StringComparer.Ordinal)
		{
			["text"] = ("#FFFFFF", "#FFFFFF"),
			["muted"] = ("#C0C0C0", "#C0C0C0"),
			["dim"] = ("#8589C5", "#A08A6E"),
			["notice"] = ("#FFC20F", "#FFBF00"),
			["error"] = ("#FF5E5E", "#FF5E5E"),
			["success"] = ("#5FD38A", "#5FD38A"),
			["admin"] = ("#00A2E8", "#00A2E8"),
			["mention"] = ("#FF8800", "#FF8800"),
			["link"] = ("#7D86FF", "#E8AB30")
		};

		public static IEnumerable<string> Roles => s_roles.Keys;

		public static string RoleColor(string role, PortalMotdTheme theme)
			=> theme == PortalMotdTheme.Generals ? s_roles[role].Generals : s_roles[role].ZeroHour;

		// String.Format as ConfigSources.FormatMotd runs it, the template kept when it is no format string
		public static string Fill(string template, int playersOnline)
		{
			try
			{
				return String.Format(CultureInfo.InvariantCulture, template, playersOnline);
			}
			catch (FormatException)
			{
				return template;
			}
		}

		public static IReadOnlyList<PortalMotdRow> Parse(string? motd, int playersOnline, PortalMotdTheme theme = PortalMotdTheme.ZeroHour)
		{
			var rows = new List<PortalMotdRow>();
			if (String.IsNullOrEmpty(motd))
			{
				return rows;
			}
			// The game strips the private-use characters U+E000 to U+E1FF from the text
			string text = String.Concat(Fill(motd, playersOnline).Where(c => c < '' || c > ''));
			int images = 0;
			foreach (string raw in text.Split('\n'))
			{
				rows.Add(ParseLine(raw, theme, ref images));
			}
			return rows;
		}

		private static PortalMotdRow ParseLine(string raw, PortalMotdTheme theme, ref int images)
		{
			string line = raw.TrimEnd('\r').Trim();
			if (line.Length == 38 && line.StartsWith("[img=", StringComparison.Ordinal) && line[^1] == ']' && line[5..37].All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
			{
				if (++images <= MaximumImages)
				{
					return new PortalMotdRow(White, false, [], [], line[5..37]);
				}
				return new PortalMotdRow(White, false, [new PortalMotdRun(line, null, false)], [PortalMotdProblem.ExtraImage]);
			}
			var problems = new List<PortalMotdProblem>();
			string color = White;
			bool heading = false;
			string body = line;
			if (line.Length > 1 && line[0] == Backslash && (line[1] == Backslash || line[1] == '#'))
			{
				body = line[1..];
			}
			else if (line.Length > 0 && line[0] == Backslash)
			{
				if (line.Length <= 9)
				{
					problems.Add(PortalMotdProblem.CodeWithoutText);
				}
				else
				{
					string code = line.Substring(1, 8);
					if (!code.All(Uri.IsHexDigit))
					{
						problems.Add(PortalMotdProblem.InvalidCode);
						return new PortalMotdRow(color, heading, ParseRuns(line, heading, theme, problems), problems);
					}
					color = $"rgb({Byte(code, 2)} {Byte(code, 4)} {Byte(code, 6)} / {(Byte(code, 0) / 255.0).ToString("0.###", CultureInfo.InvariantCulture)})";
					body = line[9..];
				}
			}
			else if (line.StartsWith("# ", StringComparison.Ordinal))
			{
				heading = true;
				color = RoleColor("notice", theme);
				body = line[2..];
			}
			return new PortalMotdRow(color, heading, ParseRuns(body, heading, theme, problems), problems);
		}

		private static List<PortalMotdRun> ParseRuns(string body, bool heading, PortalMotdTheme theme, List<PortalMotdProblem> problems)
		{
			var runs = new List<PortalMotdRun>();
			var colors = new List<(bool Link, string Color)>();
			var text = new StringBuilder();
			bool bold = false;

			void Flush()
			{
				if (text.Length == 0)
				{
					return;
				}
				string? color = colors.Count > 0 ? colors[^1].Color : null;
				bool isBold = bold || heading;
				if (runs.Count > 0 && runs[^1].Color == color && runs[^1].Bold == isBold)
				{
					runs[^1] = runs[^1] with { Text = runs[^1].Text + text };
				}
				else
				{
					runs.Add(new PortalMotdRun(text.ToString(), color, isBold));
				}
				text.Clear();
			}

			bool Push(bool link, string color)
			{
				if (colors.Count >= MaximumDepth)
				{
					return false;
				}
				Flush();
				colors.Add((link, color));
				return true;
			}

			bool Pop(bool link)
			{
				if (colors.Count == 0 || colors[^1].Link != link)
				{
					return false;
				}
				Flush();
				colors.RemoveAt(colors.Count - 1);
				return true;
			}

			bool Apply(string tag)
			{
				string lower = tag.ToLowerInvariant();
				switch (lower)
				{
					case "b":
						if (bold)
						{
							return false;
						}
						Flush();
						bold = true;
						return true;
					case "/b":
						if (!bold)
						{
							return false;
						}
						Flush();
						bold = false;
						return true;
					case "link":
						return Push(true, RoleColor("link", theme));
					case "/link":
						return Pop(true);
					case "/c":
						return Pop(false);
				}
				if (!lower.StartsWith("c=", StringComparison.Ordinal))
				{
					return false;
				}
				string value = lower[2..];
				if (s_roles.ContainsKey(value))
				{
					return Push(false, RoleColor(value, theme));
				}
				return value.Length == 7 && value[0] == '#' && value[1..].All(Uri.IsHexDigit) && Push(false, value.ToUpperInvariant());
			}

			for (int i = 0; i < body.Length;)
			{
				if (body[i] != '[')
				{
					text.Append(body[i++]);
					continue;
				}
				if (i + 1 < body.Length && body[i + 1] == '[')
				{
					text.Append('[');
					i += 2;
					continue;
				}
				int end = body.IndexOf(']', i + 1);
				if (end < 0 || !Apply(body[(i + 1)..end]))
				{
					text.Append('[');
					i++;
					if (!problems.Contains(PortalMotdProblem.UnknownTag))
					{
						problems.Add(PortalMotdProblem.UnknownTag);
					}
					continue;
				}
				i = end + 1;
			}
			Flush();
			if (colors.Count > 0 || bold)
			{
				problems.Add(PortalMotdProblem.UnclosedTag);
			}
			return runs;
		}

		// Two hex digits of a colour code that IsHexDigit already accepted
		private static byte Byte(string code, int at)
		{
			int value = 0;
			for (int i = at; i < at + 2; i++)
			{
				int digit = HexValue(code[i]);
				if (digit < 0)
				{
					break;
				}
				value = value * 16 + digit;
			}
			return (byte)value;
		}

		private static int HexValue(char c) => c switch
		{
			>= '0' and <= '9' => c - '0',
			>= 'a' and <= 'f' => c - 'a' + 10,
			>= 'A' and <= 'F' => c - 'A' + 10,
			_ => -1
		};
	}
}
