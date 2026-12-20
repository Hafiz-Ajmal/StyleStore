namespace StyleStore.Services;

public static class CartQuantityRules
{
    public const int MaximumQuantity = 99;

    public static bool IsValid(int quantity) => quantity is >= 1 and <= MaximumQuantity;

    public static int Increment(int quantity) => Math.Min(quantity + 1, MaximumQuantity);

    public static int Merge(int existingQuantity, int guestQuantity)
    {
        if (existingQuantity < 0 || guestQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(guestQuantity), "Cart quantities cannot be negative.");

        return Math.Min(existingQuantity + guestQuantity, MaximumQuantity);
    }
}
