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

using GenOnlineService.Portal.Client;
using Xunit;

namespace GenOnlineService.Tests
{
	public class PortalMotdTests
	{
		private static PortalMotdRow Row(string text, PortalMotdTheme theme = PortalMotdTheme.ZeroHour) => PortalMotd.Parse(text, 0, theme)[0];

		private static string Flat(PortalMotdRow row) => String.Concat(row.Runs.Select(r => r.Text));

		[Fact]
		public void PlainLineIsOneRunInTheRowColour()
		{
			PortalMotdRow row = Row("  Hello world \r");
			Assert.False(row.Heading);
			Assert.Equal("#FFFFFF", row.Color);
			PortalMotdRun run = Assert.Single(row.Runs);
			Assert.Equal(new PortalMotdRun("Hello world", null, false), run);
		}

		[Fact]
		public void EmptyLineIsABlankRow()
		{
			IReadOnlyList<PortalMotdRow> rows = PortalMotd.Parse("a\n\nb", 0);
			Assert.Equal(3, rows.Count);
			Assert.Empty(rows[1].Runs);
		}

		[Fact]
		public void EmptyMessageHasNoRows()
		{
			Assert.Empty(PortalMotd.Parse("", 0));
			Assert.Empty(PortalMotd.Parse(null, 0));
		}

		[Fact]
		public void HeadingIsBoldInTheNoticeColour()
		{
			PortalMotdRow row = Row("# News");
			Assert.True(row.Heading);
			Assert.Equal("#FFC20F", row.Color);
			Assert.Equal(new PortalMotdRun("News", null, true), Assert.Single(row.Runs));
		}

		[Fact]
		public void EndBoldInsideAHeadingKeepsItBold()
		{
			PortalMotdRow row = Row("# a[b]b[/b]c");
			Assert.All(row.Runs, r => Assert.True(r.Bold));
			Assert.Equal("abc", Flat(row));
		}

		[Fact]
		public void EscapedHashShowsLiteralHash()
		{
			PortalMotdRow row = Row("\\# not a heading");
			Assert.False(row.Heading);
			Assert.Equal("# not a heading", Flat(row));
		}

		[Fact]
		public void HashWithoutSpaceIsPlainText()
		{
			PortalMotdRow row = Row("#tag");
			Assert.False(row.Heading);
			Assert.Equal("#tag", Flat(row));
		}

		[Fact]
		public void RetailPrefixSetsTheRowColour()
		{
			PortalMotdRow row = Row("\\ff112233Hello");
			Assert.Equal("rgb(17 34 51 / 1)", row.Color);
			Assert.Equal("Hello", Flat(row));
			Assert.Empty(row.Problems);
		}

		[Fact]
		public void DoubleBackslashShowsOne()
		{
			PortalMotdRow row = Row("\\\\ff112233Hello");
			Assert.Equal("#FFFFFF", row.Color);
			Assert.Equal("\\ff112233Hello", Flat(row));
		}

		[Fact]
		public void InvalidRetailCodeIsReportedAndShownAsWritten()
		{
			PortalMotdRow row = Row("\\zzzzzzzzHello");
			Assert.Contains(PortalMotdProblem.InvalidCode, row.Problems);
			Assert.Equal("\\zzzzzzzzHello", Flat(row));
		}

		[Fact]
		public void ShortRetailCodeShowsAsWritten()
		{
			PortalMotdRow row = Row("\\ff112233");
			Assert.Contains(PortalMotdProblem.CodeWithoutText, row.Problems);
			Assert.Equal("\\ff112233", Flat(row));
		}

		[Fact]
		public void RoleColourWrapsTheText()
		{
			PortalMotdRow row = Row("a[c=error]b[/c]c");
			Assert.Equal(
				[new PortalMotdRun("a", null, false), new PortalMotdRun("b", "#FF5E5E", false), new PortalMotdRun("c", null, false)],
				row.Runs);
		}

		[Fact]
		public void RoleNamesIgnoreCase()
		{
			Assert.Equal("#00A2E8", Row("[C=ADMIN]x[/c]").Runs[0].Color);
		}

		[Fact]
		public void HexColourWrapsTheText()
		{
			Assert.Equal("#12AB34", Row("[c=#12ab34]x[/c]").Runs[0].Color);
		}

		[Fact]
		public void ColoursNestAndPop()
		{
			PortalMotdRow row = Row("[c=error]a[c=success]b[/c]c[/c]d");
			Assert.Equal(["#FF5E5E", "#5FD38A", "#FF5E5E", null], row.Runs.Select(r => r.Color));
			Assert.Equal("abcd", Flat(row));
		}

		[Fact]
		public void NestingStopsAtEightLevels()
		{
			string text = String.Concat(Enumerable.Repeat("[c=error]", 9)) + "x";
			PortalMotdRow row = Row(text);
			Assert.Equal("[c=error]x", Flat(row));
		}

		[Fact]
		public void LinkUsesTheLinkColour()
		{
			PortalMotdRow row = Row("[link]go[/link]");
			Assert.Equal(new PortalMotdRun("go", "#7D86FF", false), Assert.Single(row.Runs));
		}

		[Fact]
		public void BoldWrapsTheText()
		{
			PortalMotdRow row = Row("a[b]b[/b]c");
			Assert.Equal([false, true, false], row.Runs.Select(r => r.Bold));
		}

		[Fact]
		public void BoldInsideBoldShowsAsWritten()
		{
			PortalMotdRow row = Row("[b]a [b]b[/b]");
			Assert.Equal("a [b]b", Flat(row));
			Assert.All(row.Runs, r => Assert.True(r.Bold));
		}

		[Fact]
		public void EmptyLinesAreBlankRows()
		{
			Assert.Equal(3, PortalMotd.Parse("a\n\nb", 0).Count);
		}

		[Fact]
		public void UnknownAndMalformedTagsShowAsWritten()
		{
			Assert.Equal("[c=nope]x[/c]", Flat(Row("[c=nope]x[/c]")));
			Assert.Equal("[img=a.png]", Flat(Row("[img=a.png]")));
			Assert.Equal("[c=#12]x", Flat(Row("[c=#12]x")));
			Assert.Equal("a [b", Flat(Row("a [b")));
			Assert.Equal("x[/link]", Flat(Row("x[/link]")));
			Assert.Contains(PortalMotdProblem.UnknownTag, Row("[c=nope]x").Problems);
		}

		[Fact]
		public void DoubleBracketShowsOne()
		{
			PortalMotdRow row = Row("[[b]");
			Assert.Equal("[b]", Flat(row));
			Assert.Empty(row.Problems);
		}

		[Fact]
		public void TagsDoNotSpanLines()
		{
			IReadOnlyList<PortalMotdRow> rows = PortalMotd.Parse("[c=error][b]a\nb", 0);
			Assert.Null(rows[1].Runs[0].Color);
			Assert.False(rows[1].Runs[0].Bold);
			Assert.Contains(PortalMotdProblem.UnclosedTag, rows[0].Problems);
		}

		[Fact]
		public void PrivateUseCharactersAreRemoved()
		{
			Assert.Equal("ab", Flat(Row("ab")));
			Assert.Equal("ab", Flat(Row("ab")));
		}

		[Fact]
		public void GeneralsThemeUsesItsRoleColours()
		{
			PortalMotdRow row = Row("# a[c=dim]b[/c][link]c[/link]", PortalMotdTheme.Generals);
			Assert.Equal("#FFBF00", row.Color);
			Assert.Equal("#A08A6E", row.Runs[1].Color);
			Assert.Equal("#E8AB30", row.Runs[2].Color);
		}

		[Fact]
		public void PlayersOnlineFillsTheTemplate()
		{
			Assert.Equal("1234 online", Flat(PortalMotd.Parse("{0} online", 1234)[0]));
			Assert.Equal("{x", PortalMotd.Fill("{x", 5));
		}

		private static readonly string[] s_ids = "abcdef".Select(c => new string(c, 32)).ToArray();

		[Fact]
		public void AnExactImageLineIsAnImageRowWithNoText()
		{
			PortalMotdRow row = Row($"  [img={s_ids[0]}] \r");
			Assert.Equal(s_ids[0], row.ImageId);
			Assert.Empty(row.Runs);
			Assert.Empty(row.Problems);
			Assert.False(row.Heading);
		}

		[Theory]
		[InlineData("Hello [img=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa]")]
		[InlineData("# [img=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa]")]
		[InlineData("[img=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA]")]
		[InlineData("[img=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa]")]
		[InlineData("[img=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa]")]
		[InlineData("[img=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaz]")]
		[InlineData("[img=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa] more")]
		public void AnyOtherUseOfTheTagIsNoImageRow(string line)
		{
			PortalMotdRow row = Row(line);
			Assert.Null(row.ImageId);
			Assert.Contains("[img=", Flat(row));
		}

		[Fact]
		public void OnlyTheFirstFourImageLinesAreImagesAndTheRestWarn()
		{
			string motd = String.Join("\n", s_ids.Select(id => $"[img={id}]"));
			IReadOnlyList<PortalMotdRow> rows = PortalMotd.Parse(motd, 0);
			Assert.Equal(6, rows.Count);
			Assert.Equal(s_ids.Take(4), rows.Take(4).Select(r => r.ImageId));
			Assert.All(rows.Take(4), r => Assert.Empty(r.Problems));
			for (int i = 4; i < 6; i++)
			{
				Assert.Null(rows[i].ImageId);
				Assert.Equal($"[img={s_ids[i]}]", Flat(rows[i]));
				Assert.Equal([PortalMotdProblem.ExtraImage], rows[i].Problems);
			}
		}

		[Fact]
		public void ImageRowsLeaveTheTextAroundThemAlone()
		{
			IReadOnlyList<PortalMotdRow> rows = PortalMotd.Parse($"Hello\n[img={s_ids[1]}]\n[c=error]x[/c]", 0);
			Assert.Equal("Hello", Flat(rows[0]));
			Assert.Equal(s_ids[1], rows[1].ImageId);
			Assert.Equal("x", Flat(rows[2]));
			Assert.Equal("#FF5E5E", rows[2].Runs[0].Color);
		}
	}
}
