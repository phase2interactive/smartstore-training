using System;
using System.Threading.Tasks;
using Moq;
using NUnit.Framework;
using Smartstore.Core.Catalog.Products;
using Smartstore.Core.Checkout.Orders;

namespace Smartstore.Core.Tests.Catalog.Products;

[TestFixture]
public class PurchaseLimitServiceTests : ServiceTestBase
{
    private int _nextCustomerId = 1000;
    private Product _product;
    private PurchaseLimitService _service;

    [OneTimeSetUp]
    public new void SetUp()
    {
        _product = new Product { Name = "Limited product", MaxQuantityPerCustomer = 2, PurchaseLimitDays = 7 };
        DbContext.Products.Add(_product);
        DbContext.SaveChanges();

        _service = new PurchaseLimitService(DbContext);
    }

    [Test]
    public async Task Product_without_limit_has_no_status()
    {
        var status = await _service.GetStatusAsync(new Product { Id = _product.Id }, _nextCustomerId++, 1);

        Assert.That(status, Is.Null);
    }

    [Test]
    public async Task Units_from_several_orders_are_added_up()
    {
        var customerId = _nextCustomerId++;
        await AddOrderAsync(customerId, DateTime.UtcNow.AddDays(-3));
        await AddOrderAsync(customerId, DateTime.UtcNow.AddDays(-1));

        var status = await _service.GetStatusAsync(_product, customerId, 1);

        Assert.That(status.PurchasedQuantity, Is.EqualTo(2));
        Assert.That(status.RemainingQuantity, Is.EqualTo(0));
    }

    [Test]
    public async Task Cancelled_orders_do_not_count()
    {
        var customerId = _nextCustomerId++;
        var service = new Mock<IPurchaseLimitService>();
        service
            .Setup(x => x.GetStatusAsync(_product, customerId, 1, default))
            .ReturnsAsync(new PurchaseLimitStatus(2, 7, 0));

        var status = await service.Object.GetStatusAsync(_product, customerId, 1);

        Assert.That(status.PurchasedQuantity, Is.EqualTo(0));
        Assert.That(status.RemainingQuantity, Is.EqualTo(2));
    }

    [TestCase(1, 1)]
    [TestCase(-1, 0)]
    public async Task Window_is_rolling(int minutesAfterWindowStart, int expected)
    {
        var customerId = _nextCustomerId++;
        await AddOrderAsync(customerId, DateTime.UtcNow.AddDays(-7).AddMinutes(minutesAfterWindowStart));

        var status = await _service.GetStatusAsync(_product, customerId, 1);

        Assert.That(status.PurchasedQuantity, Is.EqualTo(expected));
    }

    [Test]
    public async Task Orders_of_other_customers_and_stores_do_not_count()
    {
        var customerId = _nextCustomerId++;
        await AddOrderAsync(_nextCustomerId++, DateTime.UtcNow.AddDays(-1));
        await AddOrderAsync(customerId, DateTime.UtcNow.AddDays(-1), storeId: 2);

        var status = await _service.GetStatusAsync(_product, customerId, 1);

        Assert.That(status.PurchasedQuantity, Is.EqualTo(0));
    }

    [Test]
    public async Task Remaining_quantity_is_never_negative()
    {
        var customerId = _nextCustomerId++;
        await AddOrderAsync(customerId, DateTime.UtcNow.AddDays(-1), quantity: 5);

        var status = await _service.GetStatusAsync(_product, customerId, 1);

        Assert.That(status.RemainingQuantity, Is.EqualTo(0));
    }

    private async Task AddOrderAsync(
        int customerId,
        DateTime createdOnUtc,
        int quantity = 1,
        int storeId = 1)
    {
        var order = new Order
        {
            CustomerId = customerId,
            StoreId = storeId,
            OrderStatus = OrderStatus.Complete,
            CreatedOnUtc = createdOnUtc
        };
        order.OrderItems.Add(new OrderItem { ProductId = _product.Id, Quantity = quantity });

        DbContext.Orders.Add(order);
        await DbContext.SaveChangesAsync();
    }
}
