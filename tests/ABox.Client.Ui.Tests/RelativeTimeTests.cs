using ABox.Client.Ui.Core.Formatting;

namespace ABox.Client.Ui.Tests;

public class RelativeTimeTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch.AddDays(10);

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(30, "just now")]
    [InlineData(60, "1m ago")]
    [InlineData(59 * 60, "59m ago")]
    [InlineData(60 * 60, "1h ago")]
    [InlineData(23 * 60 * 60, "23h ago")]
    [InlineData(24 * 60 * 60, "1d ago")]
    [InlineData(3 * 24 * 60 * 60, "3d ago")]
    public void Formats_each_bucket(int secondsAgo, string expected) =>
        Assert.Equal(expected, RelativeTime.Format(Now.AddSeconds(-secondsAgo), Now));
}
