using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.Infrastructure.Tests.Tables;

public class Rfc4180CsvTests
{
    [Fact]
    public void Read_HandlesQuotesCommasLineBreaksAndBlankLines()
    {
        const string text = "a,b,c\r\n\"x, y\",\"say \"\"hi\"\"\",\"two\nlines\"\n\nlast,,\n";

        List<TableRecord> records = Rfc4180Csv.Read(new StringReader(text));

        Assert.Equal(3, records.Count);
        Assert.Equal(["x, y", "say \"hi\"", "two\nlines"], records[1].Fields);
        Assert.Equal(2, records[1].LineNumber);
        Assert.Equal(["last", "", ""], records[2].Fields);
        Assert.Equal(5, records[2].LineNumber);
    }

    [Theory]
    [InlineData("a,\"open\nb,c", "no closing quote")]
    [InlineData("a,b\"c", "can only start a value")]
    [InlineData("a,\"b\"c", "after a closing quote")]
    public void Read_RejectsMalformedQuotes(string text, string expected)
    {
        FormatException ex = Assert.Throws<FormatException>(() => Rfc4180Csv.Read(new StringReader(text)));

        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_QuotesOnlyWhenNeededAndReadsBack()
    {
        string[] fields = ["plain", "with, comma", "with \"quote\"", " padded ", "1:2:222:1:3:0:0"];
        using var writer = new StringWriter();

        Rfc4180Csv.WriteRecord(writer, fields);

        Assert.Equal("plain,\"with, comma\",\"with \"\"quote\"\"\",\" padded \",1:2:222:1:3:0:0\r\n", writer.ToString());
        Assert.Equal(fields, Rfc4180Csv.Read(new StringReader(writer.ToString())).Single().Fields);
    }
}
