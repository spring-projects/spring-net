#region quick-start-classes
namespace Shop;

public interface IOrderRepository
{
    IReadOnlyList<string> OpenOrders();
}

public class InMemoryOrderRepository : IOrderRepository
{
    public IReadOnlyList<string> OpenOrders() => ["books", "coffee"];
}

// Asks for what it needs, and knows nothing of Spring.NET.
public class OrderService(IOrderRepository repository)
{
    public string Report() => "Open orders: " + string.Join(", ", repository.OpenOrders());
}
#endregion
