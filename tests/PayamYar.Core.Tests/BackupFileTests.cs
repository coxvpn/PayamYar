using Xunit;
using PayamYar.Core.Services;

namespace PayamYar.Core.Tests;

public class BackupFileTests
{
    private static BackupContent Sample() => new()
    {
        Tags = [new("9121234567", "علی"), new("9351112233", "Courier")],
        TrustedSenders = ["9129990000"],
        BlockedSenders = ["9301110000", "Promo"],
        SpamEnabled = false,
        SpamThreshold = 0.85f,
        SpamRetentionDays = 14,
        QuickReplies = ["", "On my way", "", "", "باشه"],
        AutoCopyDynamicPassword = true,
        AutoDeleteCodes = true
    };

    [Fact]
    public void RoundTrip_KeepsEverything()
    {
        var back = BackupFile.Parse(BackupFile.Write(Sample()));

        Assert.Equal(2, back.Tags.Count);
        Assert.Contains(back.Tags, t => t.Key == "9121234567" && t.Value == "علی");
        Assert.Equal(new[] { "9129990000" }, back.TrustedSenders.ToArray());
        Assert.Equal(new[] { "9301110000", "Promo" }, back.BlockedSenders.ToArray());
        Assert.False(back.SpamEnabled);
        Assert.Equal(0.85f, back.SpamThreshold);
        Assert.Equal(14, back.SpamRetentionDays);
        Assert.Equal(new[] { "", "On my way", "", "", "باشه" }, back.QuickReplies.ToArray());
        Assert.True(back.AutoCopyDynamicPassword);
        Assert.True(back.AutoDeleteCodes);
    }

    [Fact]
    public void ItemCount_CountsTagsSendersAndCustomReplies() =>
        Assert.Equal(2 + 1 + 2 + 2, Sample().ItemCount);

    [Fact]
    public void Parse_OldTagsFile_ReadsTheTags()
    {
        var old = NumberAliasFile.Write([new KeyValuePair<string, string>("9121234567", "Ali")]);

        var content = BackupFile.Parse(old);

        Assert.Single(content.Tags);
        Assert.Equal("Ali", content.Tags[0].Value);
        Assert.Null(content.SpamEnabled);
        Assert.True(content.HasAnything);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ not json")]
    [InlineData("[1, 2, 3]")]
    [InlineData("{}")]
    public void Parse_NothingUsable_HasNothing(string? text) => Assert.False(BackupFile.Parse(text).HasAnything);

    [Fact]
    public void Parse_UnknownFieldsAndMissingSections_AreIgnored()
    {
        var content = BackupFile.Parse("""{"version": 9, "future": {"x": 1}, "blockedSenders": ["9301110000"]}""");

        Assert.Equal(new[] { "9301110000" }, content.BlockedSenders.ToArray());
        Assert.Null(content.SpamEnabled);
        Assert.Null(content.AutoDeleteCodes);
    }

    [Fact]
    public void Parse_OutOfRangeSettings_AreClamped()
    {
        var content = BackupFile.Parse("""{"spam": {"threshold": 7, "retentionDays": -3}}""");

        Assert.Equal(1f, content.SpamThreshold);
        Assert.Equal(1, content.SpamRetentionDays);
    }

    [Fact]
    public void Parse_Settings_AreNotSetWhenAbsent()
    {
        var content = BackupFile.Parse(BackupFile.Write(new BackupContent { Tags = [new("9121234567", "Ali")] }));

        Assert.Null(content.SpamEnabled);
        Assert.Null(content.SpamThreshold);
        Assert.Null(content.AutoCopyDynamicPassword);
    }

    [Fact]
    public void Parse_DuplicateSenders_AreKeptOnce()
    {
        var content = BackupFile.Parse("""{"trustedSenders": ["9121234567", "9121234567", ""]}""");

        Assert.Single(content.TrustedSenders);
    }
}
