#region transactions-configuration
using Spring.Context.Attributes;
using Spring.Data.Common;
using Spring.Data.Core;
using Spring.Transaction;
using AdoTemplate = Spring.Data.Generic.AdoTemplate;

namespace Shop.Purchases;

[Configuration]
[ImportResource("file://~/Data/transaction-aspect.xml")]
public class ShopConfiguration
{
    [ObjectDef]
    public virtual IDbProvider DbProvider()
    {
        var provider = DbProviderFactory.GetDbProvider("SQLite");
        provider.ConnectionString = "Data Source=shop.db";
        return provider;
    }

    [ObjectDef]
    public virtual AdoTemplate AdoTemplate() => new(DbProvider());

    [ObjectDef(Names = "transactionManager")]
    public virtual IPlatformTransactionManager TransactionManager()
        => new AdoPlatformTransactionManager(DbProvider());

    [ObjectDef]
    public virtual IOrderService OrderService() => new OrderService(AdoTemplate());
}
#endregion
