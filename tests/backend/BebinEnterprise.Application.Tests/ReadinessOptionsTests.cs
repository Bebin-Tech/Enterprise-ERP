using BebinEnterprise.Application.Contracts;

namespace BebinEnterprise.Application.Tests;

public sealed class ReadinessOptionsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(16)]
    public void RejectsTimeoutsOutsideOperationalBounds(int seconds) =>
        Assert.False(new ReadinessOptionsValidator().Validate(new ReadinessOptions(seconds)).IsValid);

    [Fact]
    public void DefaultTimeoutIsValid() =>
        Assert.True(new ReadinessOptionsValidator().Validate(new ReadinessOptions()).IsValid);
}
