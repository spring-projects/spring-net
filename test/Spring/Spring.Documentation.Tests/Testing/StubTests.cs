using NUnit.Framework;

namespace Shop.WithoutContainer;

#region unit-tests-stub
public class OrderServiceTests
{
    [Test]
    public void ReportsOpenOrders()
    {
        var orders = new OrderService(new TwoOrders());

        Assert.That(orders.Report(), Is.EqualTo("Open orders: pens, paper"));
    }

    private class TwoOrders : IOrderRepository
    {
        public IReadOnlyList<string> OpenOrders() => ["pens", "paper"];
    }
}
#endregion
