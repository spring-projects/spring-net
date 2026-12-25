using System.Configuration;
using System.Xml;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core.TypeConversion;
using Spring.Core.TypeResolution;
using Spring.Objects.Factory.Xml;

namespace Shop.Configured.Sections
{
    public class Weight
    {
        public decimal Kilograms { get; set; }
    }

    public class WeightConverter : System.ComponentModel.TypeConverter;
}

namespace Shop.Tests
{
    using Shop.Configured.Sections;

    // The App.config of this project has the usual sections. This file has the others, and gives each to its own handler.
    public class AppConfigSectionsTests
    {
        private static object Read(string name)
        {
            var file = new XmlDocument();
            file.Load(Path.Combine(AppContext.BaseDirectory, "Reference", "xml-app-config.xml"));

            var type = file.SelectSingleNode($"//sectionGroup[@name='spring']/section[@name='{name}']/@type").Value;
            var handler = (IConfigurationSectionHandler) Activator.CreateInstance(TypeResolutionUtils.ResolveType(type));
            return handler.Create(null, null, file.SelectSingleNode($"/configuration/spring/{name}"));
        }

        [Test]
        public void Parsers()
        {
            Read("parsers");
            Assert.That(NamespaceParserRegistry.GetParser("http://shop.example/schema"), Is.InstanceOf<CustomNamespaces.ShopNamespaceParser>());
        }

        [Test]
        public void TypeAliases()
        {
            Read("typeAliases");
            Assert.That(TypeRegistry.ResolveType("Weight"), Is.EqualTo(typeof(Weight)));
        }

        [Test]
        public void TypeConverters()
        {
            Read("typeConverters");
            Assert.That(TypeConverterRegistry.GetConverter(typeof(Weight)), Is.InstanceOf<WeightConverter>());
        }

        [Test]
        public void Contexts()
        {
            ContextRegistry.Clear();
            Read("parsers");
            try
            {
                Read("context");

                #region xml-app-config-contexts
                var shop = ContextRegistry.GetContext("shop");
                var admin = ContextRegistry.GetContext("admin");
                #endregion

                Assert.That(ContextRegistry.GetContext(), Is.SameAs(shop));
                Assert.That(admin.ParentContext, Is.SameAs(shop));
                Assert.That(admin.ContainsObject("book"));
                Assert.That(shop.ContainsLocalObject("offer"));
            }
            finally
            {
                ContextRegistry.Clear();
            }
        }

        [Test]
        public void UnknownContext() =>
            Assert.That(() => ContextRegistry.GetContext("nothing"), Throws.TypeOf<Spring.Context.ApplicationContextException>());
    }
}
