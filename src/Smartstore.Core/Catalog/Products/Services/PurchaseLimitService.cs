using Smartstore.Core.Data;

namespace Smartstore.Core.Catalog.Products;

/// <summary>
/// Describes how much of a product's purchase limit a customer has used.
/// </summary>
public record PurchaseLimitStatus(int MaxQuantity, int Days, int PurchasedQuantity)
{
    /// <summary>
    /// Gets the number of units the customer can still have in the cart.
    /// </summary>
    public int RemainingQuantity => Math.Max(0, MaxQuantity - PurchasedQuantity);
}

/// <summary>
/// Determines how many units of a product a customer can still buy.
/// </summary>
public partial interface IPurchaseLimitService
{
    /// <summary>
    /// Gets the purchase limit status for a customer in a store, or <c>null</c> if the product has no limit.
    /// </summary>
    Task<PurchaseLimitStatus> GetStatusAsync(Product product, int customerId, int storeId, CancellationToken cancelToken = default);
}

public partial class PurchaseLimitService : IPurchaseLimitService
{
    private readonly SmartDbContext _db;
    private readonly Dictionary<(int ProductId, int CustomerId, int StoreId), int> _purchasedQuantities = [];

    public PurchaseLimitService(SmartDbContext db)
    {
        _db = db;
    }

    public virtual async Task<PurchaseLimitStatus> GetStatusAsync(
        Product product,
        int customerId,
        int storeId,
        CancellationToken cancelToken = default)
    {
        Guard.NotNull(product);

        if (product.MaxQuantityPerCustomer <= 0)
        {
            return null;
        }

        // The cart validates the same product several times per request.
        var key = (product.Id, customerId, storeId);
        if (!_purchasedQuantities.TryGetValue(key, out var purchasedQuantity))
        {
            // Rolling window: a purchase stops counting exactly PurchaseLimitDays x 24 hours after the order was placed.
            var windowStartUtc = DateTime.UtcNow.AddDays(-product.PurchaseLimitDays);

            purchasedQuantity = await CountPurchasedUnitsAsync(product.Id, customerId, storeId, windowStartUtc, cancelToken);
            _purchasedQuantities[key] = purchasedQuantity;
        }

        return new PurchaseLimitStatus(product.MaxQuantityPerCustomer, product.PurchaseLimitDays, purchasedQuantity);
    }

    private Task<int> CountPurchasedUnitsAsync(int productId, int customerId, int storeId, DateTime fromUtc, CancellationToken cancelToken)
    {
        return PurchaseHistoryHelper
            .GetPurchasedItems(_db, productId, customerId, storeId, fromUtc)
            .SumAsync(x => x.Quantity, cancelToken);
    }
}
