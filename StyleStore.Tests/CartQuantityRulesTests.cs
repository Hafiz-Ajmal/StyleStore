using StyleStore.Services;

namespace StyleStore.Tests;

public class CartQuantityRulesTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(99, true)]
    [InlineData(0, false)]
    [InlineData(100, false)]
    public void IsValid_EnforcesSupportedRange(int quantity, bool expected)
    {
        Assert.Equal(expected, CartQuantityRules.IsValid(quantity));
    }

    [Fact]
    public void Increment_CapsAtMaximum()
    {
        Assert.Equal(99, CartQuantityRules.Increment(98));
        Assert.Equal(99, CartQuantityRules.Increment(99));
    }

    [Theory]
    [InlineData(2, 3, 5)]
    [InlineData(98, 4, 99)]
    [InlineData(0, 4, 4)]
    public void Merge_AddsQuantitiesAndCapsResult(int current, int guest, int expected)
    {
        Assert.Equal(expected, CartQuantityRules.Merge(current, guest));
    }

    [Fact]
    public void Merge_RejectsNegativeQuantity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CartQuantityRules.Merge(-1, 2));
    }
}
