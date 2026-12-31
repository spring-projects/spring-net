using Microsoft.VisualStudio.TestTools.UnitTesting;
using Spring.Testing.Microsoft;

// The MSTest sample of docs/_content/docs/4.x/testing/index.md. Spring.Documentation.Tests can't have it: it uses NUnit.
namespace Shop
{
    // Stands for the service of the quick start.
    public class OrderService
    {
        public string Report() => "Open orders: books, coffee";
    }
}

namespace Shop.Tests
{
    #region testing-mstest
    [TestClass]
    public class OrderServiceTests : AbstractDependencyInjectionSpringContextTests
    {
        protected override string[] ConfigLocations => ["file://~/objects.xml"];

        // Set before each test, with the object of this type.
        public OrderService Orders { get; set; }

        [TestMethod]
        public void ReportsOpenOrders()
        {
            Assert.AreEqual("Open orders: books, coffee", Orders.Report());
        }
    }
    #endregion
}
