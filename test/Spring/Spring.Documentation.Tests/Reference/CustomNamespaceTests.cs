using System.Xml;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;

namespace Shop.CustomNamespaces
{
    public class Product
    {
        public string Name { get; set; }

        public decimal Price { get; set; }
    }

    public class Offer
    {
        public Product Product { get; set; }
    }

    #region custom-namespaces-parser
    public class ProductParser : AbstractSingleObjectDefinitionParser
    {
        protected override Type GetObjectType(XmlElement element) => typeof(Product);

        protected override void DoParse(XmlElement element, ObjectDefinitionBuilder builder)
        {
            builder.AddPropertyValue("Name", element.GetAttribute("id"));
            builder.AddPropertyValue("Price", element.GetAttribute("price"));
        }
    }

    [NamespaceParser(
        Namespace = "http://shop.example/schema",
        SchemaLocation = "file://~/Reference/custom-namespaces-schema.xml")]
    public class ShopNamespaceParser : NamespaceParserSupport
    {
        public override void Init() => RegisterObjectDefinitionParser("product", new ProductParser());
    }
    #endregion
}

namespace Shop.Tests
{
    using Shop.CustomNamespaces;

    public class CustomNamespaceTests
    {
        [Test]
        public void ProductsFromXml()
        {
            #region custom-namespaces-register
            NamespaceParserRegistry.RegisterParser(typeof(ShopNamespaceParser));

            using var context = new XmlApplicationContext("file://~/Reference/custom-namespaces.xml");
            var book = context.GetObject<Product>("book");
            #endregion

            Assert.That(book.Name, Is.EqualTo("book"));
            Assert.That(book.Price, Is.EqualTo(12.5m));
            Assert.That(context.GetObject<Offer>("offer").Product.Price, Is.EqualTo(7m));
        }

        [TestCase("<s:product id='book' />", "price")]
        [TestCase("<s:product price='1' />", "Id is required")]
        [TestCase("<s:service />", "service")]
        public void Mistakes(string element, string message)
        {
            NamespaceParserRegistry.RegisterParser(typeof(ShopNamespaceParser));
            var reader = new XmlObjectDefinitionReader(new DefaultListableObjectFactory());
            var xml = $"<objects xmlns='http://www.springframework.net' xmlns:s='http://shop.example/schema'>{element}</objects>";

            Assert.That(
                () => reader.LoadObjectDefinitions(new Spring.Core.IO.StringResource(xml)),
                Throws.InstanceOf<ObjectDefinitionStoreException>().With.Message.Contains(message));
        }
    }
}
