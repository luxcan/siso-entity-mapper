using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SisoEntityMapper.App.Views;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// What a sheet's Ctrl+C puts on the clipboard: text any program reads, and HTML that Excel accepts, whose only
/// formatting is marking cells as text.
/// </summary>
public class GridClipboardTests
{
    private static readonly List<IReadOnlyList<string>> s_rows =
    [
        ["Tank_A1", "01:001:045:001:001:000:000", "12.5", "1:1:13:1:1:0:0", "Tank › M1A1 AIM (AUS)"],
        ["Notes \"quoted\"", "1:2:3", "007", "", "Line\tbreak & <tag>"],
    ];

    [Fact]
    public void Text_IsTabSeparated_QuotingValuesWithTabsOrQuotes()
    {
        string text = GridClipboard.ToText(s_rows);

        string[] lines = text.Split("\r\n");
        Assert.Equal("Tank_A1\t01:001:045:001:001:000:000\t12.5\t1:1:13:1:1:0:0\tTank › M1A1 AIM (AUS)", lines[0]);
        Assert.Equal("\"Notes \"\"quoted\"\"\"\t1:2:3\t007\t\t\"Line\tbreak & <tag>\"", lines[1]);
        Assert.Equal(string.Empty, lines[2]);
    }

    [Fact]
    public void Html_OffsetsCountBytes_EvenWithNonAsciiText()
    {
        byte[] html = GridClipboard.ToHtml(s_rows, NumberFormatInfo.InvariantInfo);
        string header = Encoding.ASCII.GetString(html, 0, 120);

        int Offset(string name) => int.Parse(Regex.Match(header, name + @":(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
        string At(int start, int length) => Encoding.UTF8.GetString(html, start, length);

        Assert.Equal("<html>", At(Offset("StartHTML"), 6));
        Assert.Equal("<table>", At(Offset("StartFragment"), 7));
        Assert.Equal("</table>", At(Offset("EndFragment") - 8, 8));
        Assert.Equal("<!--EndFragment-->", At(Offset("EndFragment"), 18));
        Assert.Equal(html.Length, Offset("EndHTML"));
        Assert.Contains("Tank › M1A1 AIM (AUS)", Encoding.UTF8.GetString(html), StringComparison.Ordinal);
    }

    [Fact]
    public void Html_MarksEverythingButPlainNumbersAsText_AndEscapesIt()
    {
        string html = Encoding.UTF8.GetString(GridClipboard.ToHtml(s_rows, NumberFormatInfo.InvariantInfo));
        const string text = "<td style=\"mso-number-format:'\\@'\">";

        Assert.Contains("<td>12.5</td>", html, StringComparison.Ordinal);
        Assert.Contains(text + "01:001:045:001:001:000:000</td>", html, StringComparison.Ordinal);
        Assert.Contains(text + "1:2:3</td>", html, StringComparison.Ordinal);   // not a time
        Assert.Contains(text + "007</td>", html, StringComparison.Ordinal);     // keeps its zeros
        Assert.Contains("<td></td>", html, StringComparison.Ordinal);
        Assert.Contains("Line\tbreak &amp; &lt;tag&gt;", html, StringComparison.Ordinal);
        Assert.Contains("Notes &quot;quoted&quot;", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("12", true)]
    [InlineData("-3.5", true)]
    [InlineData("0.25", true)]
    [InlineData("0", true)]
    [InlineData("12345678901", true)]           // 11 characters: General shows it in full
    [InlineData("-1234567890", true)]
    [InlineData("123456789012", false)]         // General would show 1.23457E+11
    [InlineData("0.123456789012345", false)]    // General would round it
    [InlineData("0.000000000000001", false)]    // General would show 1E-15
    [InlineData("12.50", false)]                // Excel would show 12.5
    [InlineData("-0", false)]                   // Excel would show 0
    [InlineData("0.0", false)]
    [InlineData("007", false)]
    [InlineData(".5", false)]
    [InlineData("1.", false)]
    [InlineData("+5", false)]
    [InlineData(" 5", false)]
    [InlineData("12\n", false)]
    [InlineData("1e5", false)]
    [InlineData("1,000", false)]
    [InlineData("", false)]
    public void PlainNumber_IsOnlyANumberExcelShowsExactlyAsWritten(string value, bool expected)
    {
        Assert.Equal(expected, GridClipboard.IsPlainNumber(value, NumberFormatInfo.InvariantInfo));
    }

    [Fact]
    public void PlainNumber_WhereDecimalsAreWrittenWithAComma_OnlyWholeNumbers()
    {
        NumberFormatInfo german = CultureInfo.GetCultureInfo("de-DE").NumberFormat;

        Assert.True(GridClipboard.IsPlainNumber("12", german));
        Assert.False(GridClipboard.IsPlainNumber("12.5", german)); // German Excel could read it as 12 May
    }

    [Fact]
    public void Html_HasNoFormattingButTheTextMarking()
    {
        string html = Encoding.UTF8.GetString(GridClipboard.ToHtml(s_rows, NumberFormatInfo.InvariantInfo));

        Assert.Equal(["mso-number-format:'\\@'"], Regex.Matches(html, "style=\"([^\"]*)\"").Select(m => m.Groups[1].Value).Distinct());
        Assert.DoesNotContain("<col", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<style", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=", html, StringComparison.Ordinal);
    }
}
