using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;

namespace Shop.Mixing
{
    #region mixing-code
    [Configuration]
    [ImportResource("file://~/Start/repositories.xml")]
    public class NewConfiguration
    {
        // An object that the XML file describes.
        [Autowired]
        public IOrderRepository Repository { get; set; }

        [ObjectDef]
        public virtual OrderService OrderService() => new OrderService(Repository);
    }
    #endregion
}

namespace Shop.Repositories
{
    [Configuration]
    public class RepositoryConfiguration
    {
        [ObjectDef]
        public virtual IOrderRepository OrderRepository() => new InMemoryOrderRepository();
    }
}

namespace Shop.Tests
{
    using Shop.Mixing;

    public class MixingTests
    {
        [Test]
        public void CodeThatImportsXml()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(NewConfiguration));
            context.Refresh();

            Assert.That(context.GetObject<OrderService>().Report(), Is.EqualTo("Open orders: books, coffee"));
        }

        [Test]
        public void XmlThatScansForCode()
        {
            using var context = new XmlApplicationContext("file://~/Start/scanning.xml");

            Assert.That(context.GetObject<OrderService>().Report(), Is.EqualTo("Open orders: books, coffee"));
        }
    }
}
