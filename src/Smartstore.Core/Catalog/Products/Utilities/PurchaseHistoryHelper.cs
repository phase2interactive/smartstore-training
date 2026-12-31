using Smartstore.Core.Checkout.Orders;
using Smartstore.Core.Data;

namespace Smartstore.Core.Catalog.Products;

/// <summary>
/// Queries the purchase history of a customer.
/// </summary>
internal static class PurchaseHistoryHelper
{
    /// <summary>
    /// Gets the order items of a product that a customer bought in a store since <paramref name="fromUtc"/>.
    /// </summary>
    public static IQueryable<OrderItem> GetPurchasedItems(SmartDbContext db, int productId, int customerId, int storeId, DateTime fromUtc)
    {
        return
            from oi in db.OrderItems.AsNoTracking()
            join o in db.Orders.AsNoTracking() on oi.OrderId equals o.Id
            where oi.ProductId == productId
                && o.CustomerId == customerId
                && o.StoreId == storeId
                && o.CreatedOnUtc >= fromUtc
            select oi;
    }
}
