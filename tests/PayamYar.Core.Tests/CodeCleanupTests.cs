using Xunit;
using PayamYar.Core.Services;
using PayamYar.Core.Spam;

namespace PayamYar.Core.Tests;

public class CodeCleanupTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static ReceivedSms Sms(string body, TimeSpan age, bool fromContact = false, long id = 1) =>
        new(id, 1, "+989121234567", body, Now.Subtract(age).ToUnixTimeMilliseconds(), 0, Unread: false, fromContact);

    [Fact]
    public void Expired_CodeMessageOlderThanADay_IsSelected()
    {
        var old = Sms("Your verification code is 482913. Do not share it.", TimeSpan.FromHours(25));

        var expired = CodeCleanup.Expired([old], Now);

        Assert.Single(expired);
        Assert.Equal(old, expired[0]);
    }

    [Fact]
    public void Expired_CodeMessageNewerThanADay_IsKept()
    {
        var fresh = Sms("Your verification code is 482913. Do not share it.", TimeSpan.FromHours(23));

        Assert.Empty(CodeCleanup.Expired([fresh], Now));
    }

    [Fact]
    public void Expired_PlainMessage_IsKeptHoweverOld()
    {
        var chat = Sms("See you tomorrow at the office", TimeSpan.FromDays(40));

        Assert.Empty(CodeCleanup.Expired([chat], Now));
    }

    [Fact]
    public void Expired_ContactsMessage_IsKept()
    {
        var friend = Sms("Your verification code is 482913. Do not share it.", TimeSpan.FromDays(2), fromContact: true);

        Assert.Empty(CodeCleanup.Expired([friend], Now));
    }

    [Fact]
    public void Expired_OnlyTheOldCodeOfSeveral_IsSelected()
    {
        var oldCode = Sms("Your verification code is 482913. Do not share it.", TimeSpan.FromDays(3), id: 1);
        var newCode = Sms("Your verification code is 100200. Do not share it.", TimeSpan.FromMinutes(5), id: 2);
        var chat = Sms("Lunch?", TimeSpan.FromDays(3), id: 3);

        var expired = CodeCleanup.Expired([oldCode, newCode, chat], Now);

        Assert.Single(expired);
        Assert.Equal(oldCode, expired[0]);
    }

    [Fact]
    public void CutoffMillis_IsADayBeforeNow() =>
        Assert.Equal(Now.AddHours(-24).ToUnixTimeMilliseconds(), CodeCleanup.CutoffMillis(Now));

    [Fact]
    public void IsCodeMessage_NullOrEmpty_IsFalse()
    {
        Assert.False(CodeCleanup.IsCodeMessage(null));
        Assert.False(CodeCleanup.IsCodeMessage(""));
    }
}
