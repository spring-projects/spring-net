#region quick-start-configuration
using Spring.Context.Attributes;

namespace Shop;

#region home-configuration
[Configuration]
public class ShopConfiguration
{
    [ObjectDef]
    public virtual IOrderRepository OrderRepository()
        => new InMemoryOrderRepository();

    [ObjectDef]
    public virtual OrderService OrderService()
        => new OrderService(OrderRepository());
}
#endregion
#endregion
