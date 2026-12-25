#region quick-start-usings
using Shop;
using Spring.Context.Support;
#endregion
using NUnit.Framework;

namespace Shop.Tests;

public class QuickStartTests
{
    [Test]
    public void Code()
    {
        var output = ConsoleOutput.Of(() =>
        {
            #region quick-start-program
            #region home-start
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(ShopConfiguration));
            context.Refresh();
            #endregion

            var orders = context.GetObject<OrderService>();
            Console.WriteLine(orders.Report());
            #endregion
        });

        Assert.That(output, Is.EqualTo(new[] { "Open orders: books, coffee" }));
    }

    [Test]
    public void Xml()
    {
        var output = ConsoleOutput.Of(() =>
        {
            #region quick-start-program-xml
            #region home-start-xml
            using var context = new XmlApplicationContext("file://~/objects.xml");
            #endregion

            var orders = context.GetObject<OrderService>();
            Console.WriteLine(orders.Report());
            #endregion
        });

        Assert.That(output, Is.EqualTo(new[] { "Open orders: books, coffee" }));
    }

    [Test]
    public void SameObjectForEachCaller()
    {
        using var context = new XmlApplicationContext("file://~/objects.xml");

        Assert.That(context.GetObject<OrderService>(), Is.SameAs(context.GetObject("orderService")));
    }
}
