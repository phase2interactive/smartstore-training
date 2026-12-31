using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using NUnit.Framework;
using Smartstore.Core.Catalog.Products;
using Smartstore.Core.Checkout.Cart;

namespace Smartstore.Core.Tests.Checkout.Cart;

[TestFixture]
public class PurchaseLimitValidationTests
{
    private static readonly Product LimitedProduct = new() { Id = 1, MaxQuantityPerCustomer = 2, PurchaseLimitDays = 7 };

    [TestCase(2, 0, 0, true)]
    [TestCase(3, 0, 0, false)]
    [TestCase(2, 1, 0, false)]
    [TestCase(1, 0, 1, true)]
    [TestCase(1, 0, 2, false)]
    public async Task Cart_items_and_purchases_share_one_limit(int quantity, int otherVariantQuantity, int purchased, bool valid)
    {
        var other = new List<ShoppingCartItem>();
        if (otherVariantQuantity > 0)
        {
            other.Add(CreateItem(10, otherVariantQuantity));
        }

        var warnings = await ValidateAsync(CreateItem(11, quantity), other, purchased);

        Assert.That(warnings.Count == 0, Is.EqualTo(valid));
    }

    [Test]
    public async Task Wishlist_is_not_limited()
    {
        var item = CreateItem(11, 5);
        item.ShoppingCartType = ShoppingCartType.Wishlist;

        Assert.That(await ValidateAsync(item, [], 0), Is.Empty);
    }

    private static ShoppingCartItem CreateItem(int id, int quantity)
        => new() { Id = id, CustomerId = 5, Product = LimitedProduct, ProductId = LimitedProduct.Id, Quantity = quantity, ShoppingCartType = ShoppingCartType.ShoppingCart };

    private static async Task<IList<string>> ValidateAsync(ShoppingCartItem item, List<ShoppingCartItem> otherItems, int purchased)
    {
        var limits = new Mock<IPurchaseLimitService>();
        limits
            .Setup(x => x.GetStatusAsync(LimitedProduct, 5, 1, default))
            .ReturnsAsync(new PurchaseLimitStatus(2, 7, purchased));

        var warnings = new List<string>();
        var items = otherItems.Append(item).Select(x => new OrganizedShoppingCartItem(x));
        await new TestValidator(limits.Object).Validate(new AddToCartContext { StoreId = 1 }, item, items, warnings);

        return warnings;
    }

    private class TestValidator(IPurchaseLimitService limits)
        : ShoppingCartValidator(null, null, null, null, null, null, null, null, null, null, null, null, null, null, limits)
    {
        public Task Validate(AddToCartContext ctx, ShoppingCartItem item, IEnumerable<OrganizedShoppingCartItem> items, IList<string> warnings)
            => ValidatePurchaseLimitAsync(ctx, item, items, warnings);
    }
}
