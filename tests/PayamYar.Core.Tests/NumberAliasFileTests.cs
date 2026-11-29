using PayamYar.Core.Services;
using Xunit;

namespace PayamYar.Core.Tests;

public class NumberAliasFileTests
{
    [Fact]
    public void WrittenTags_ComeBackUnchanged()
    {
        var tags = new Dictionary<string, string>
        {
            ["9120000001"] = "Ali (delivery)",
            ["9350000002"] = "علی رضایی",
            ["MYBANK"] = "Bank"
        };

        var back = NumberAliasFile.Parse(NumberAliasFile.Write(tags));

        Assert.Equal(tags.OrderBy(t => t.Key), back.OrderBy(t => t.Key));
    }

    [Fact]
    public void Parse_NormalisesNumbersAndSkipsNoise()
    {
        const string text = "\uFEFF# comment\r\n\r\n+98 912 000 0001\t Sara \r\nno tab here\r\n09350000002\t\r\n\t nobody\r\n09350000003\tKian\r\n";

        var tags = NumberAliasFile.Parse(text);

        Assert.Equal(
            [new KeyValuePair<string, string>("9120000001", "Sara"), new KeyValuePair<string, string>("9350000003", "Kian")],
            tags.OrderBy(t => t.Key));
    }

    [Fact]
    public void Parse_LastLineWinsForTheSameNumber()
    {
        var tags = NumberAliasFile.Parse("09120000001\tOld\n+989120000001\tNew\n");

        Assert.Equal([new KeyValuePair<string, string>("9120000001", "New")], tags);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n  ")]
    public void Parse_EmptyInput_GivesNothing(string? text) => Assert.Empty(NumberAliasFile.Parse(text));
}
