using PayamYar.Core.Services;
using Xunit;

namespace PayamYar.Core.Tests;

public class BidiMarksTests
{
    private const string Lrm = "\u200E";

    [Fact]
    public void Mark_HyphenatedNumber_GetsOneMarkBeforeIt() =>
        Assert.Equal($"به {Lrm}902-806-1389808-1 مانده", BidiMarks.Mark("به 902-806-1389808-1 مانده"));

    [Fact]
    public void Mark_PersianDigits_AreMarkedToo() =>
        Assert.Equal($"به {Lrm}۹۰۲-۸۰۶-۱۳۸۹۸۰۸-۱", BidiMarks.Mark("به ۹۰۲-۸۰۶-۱۳۸۹۸۰۸-۱"));

    [Theory]
    [InlineData("مبلغ 2,500,000 ریال")]
    [InlineData("تاریخ 1405/9/10 ساعت 21:57")]
    [InlineData("کد 5-abc")]
    [InlineData("بدون عدد")]
    [InlineData("")]
    public void Mark_NothingToKeepTogether_IsUnchanged(string text) => Assert.Equal(text, BidiMarks.Mark(text));

    [Fact]
    public void Mark_IsRepeatable()
    {
        var once = BidiMarks.Mark("از 902-806-1389808-1");

        Assert.Equal(once, BidiMarks.Mark(once));
    }

    [Fact]
    public void Mark_TwoNumbers_EachGetsAMark()
    {
        var marked = BidiMarks.Mark("از 1-2-3 به 4-5-6");

        Assert.Equal($"از {Lrm}1-2-3 به {Lrm}4-5-6", marked);
    }

    [Fact]
    public void Strip_GivesBackTheOriginal()
    {
        const string original = "به 902-806-1389808-1 مانده 2,795,384,799";

        Assert.Equal(original, BidiMarks.Strip(BidiMarks.Mark(original)));
    }

    [Fact]
    public void Mark_NonJoiner_BecomesNarrowNoBreakSpace() =>
        Assert.Equal("بیمه\u202Fنامه و کرده\u202Fاند", BidiMarks.Mark("بیمه\u200Cنامه و کرده\u200Cاند"));

    [Fact]
    public void Mark_MixedPersianLatinNumber_KeepsNonJoinerWordWhole()
    {
        // The shape of a bank/service SMS: a Latin word and a number inside Persian text, with
        // non-joiner words that must not be split across lines when drawn.
        var marked = BidiMarks.Mark("درخواست بیمه شخص ثالث None شما با کد پیگیری 12345678 ثبت شد. پس از صدور بیمه\u200Cنامه، اطلاع\u200Cرسانی خواهد شد.");

        Assert.DoesNotContain('\u200C', marked);
        Assert.Contains("بیمه\u202Fنامه", marked);
        Assert.Contains("اطلاع\u202Fرسانی", marked);
    }

    [Fact]
    public void Strip_NonJoiner_GivesBackTheOriginal()
    {
        const string original = "پس از صدور بیمه\u200Cنامه، اطلاع\u200Cرسانی خواهد شد";

        Assert.Equal(original, BidiMarks.Strip(BidiMarks.Mark(original)));
    }

    [Fact]
    public void Mark_And_Strip_NullAndEmpty_AreEmpty()
    {
        Assert.Equal(string.Empty, BidiMarks.Mark(null));
        Assert.Equal(string.Empty, BidiMarks.Strip(null));
    }
}
