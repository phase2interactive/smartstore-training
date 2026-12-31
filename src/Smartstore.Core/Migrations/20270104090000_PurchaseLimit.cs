using FluentMigrator;
using Smartstore.Core.Catalog.Products;
using Smartstore.Core.Data;
using Smartstore.Core.Data.Migrations;
using Smartstore.Data.Migrations;

namespace Smartstore.Core.Migrations;

[MigrationVersion("2027-01-04 09:00:00", "Core: Purchase limit per customer")]
internal class PurchaseLimit : Migration, ILocaleResourcesProvider, IDataSeeder<SmartDbContext>
{
    const string ProductTable = nameof(Product);
    const string MaxQuantityColumn = nameof(Product.MaxQuantityPerCustomer);
    const string DaysColumn = nameof(Product.PurchaseLimitDays);

    public override void Up()
    {
        if (!Schema.Table(ProductTable).Column(MaxQuantityColumn).Exists())
        {
            Create.Column(MaxQuantityColumn).OnTable(ProductTable).AsInt32().NotNullable().WithDefaultValue(0);
            Create.Column(DaysColumn).OnTable(ProductTable).AsInt32().NotNullable().WithDefaultValue(0);
        }
    }

    public override void Down()
    {
        if (Schema.Table(ProductTable).Column(MaxQuantityColumn).Exists())
        {
            Delete.Column(MaxQuantityColumn).FromTable(ProductTable);
            Delete.Column(DaysColumn).FromTable(ProductTable);
        }
    }

    public DataSeederStage Stage => DataSeederStage.Early;
    public bool AbortOnFailure => false;

    public async Task SeedAsync(SmartDbContext context, CancellationToken cancelToken = default)
    {
        await context.MigrateLocaleResourcesAsync(MigrateLocaleResources);
    }

    public void MigrateLocaleResources(LocaleResourcesBuilder builder)
    {
        builder.AddOrUpdate("Admin.Catalog.Products.Fields.MaxQuantityPerCustomer")
            .Value("Maximum quantity per customer")
            .Hint("The number of units one customer can buy within the purchase limit window. 0 means no limit.");

        builder.AddOrUpdate("Admin.Catalog.Products.Fields.PurchaseLimitDays")
            .Value("Purchase limit window (days)")
            .Hint("The number of days in which purchases count toward the maximum quantity per customer.");

        builder.AddOrUpdate("ShoppingCart.PurchaseLimitExceeded")
            .Value("This product is limited to {0} per customer every {1} days. You have bought {2} in that time, so your cart can contain up to {3}.");

        builder.AddOrUpdate("Products.PurchaseLimitRemaining")
            .Value("Limit {0} per customer every {1} days. You can still buy {2}.");
    }
}
