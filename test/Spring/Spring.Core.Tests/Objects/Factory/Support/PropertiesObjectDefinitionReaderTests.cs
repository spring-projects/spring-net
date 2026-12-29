using System.Collections.Specialized;
using NUnit.Framework;

namespace Spring.Objects.Factory.Support;

[TestFixture]
public class PropertiesObjectDefinitionReaderTests
{
    [Test]
    public void RegistersTheDefinitionsOfANameValueCollection()
    {
        var factory = new DefaultListableObjectFactory();
        var properties = new NameValueCollection
        {
            { "kerry.class", typeof(TestObject).AssemblyQualifiedName },
            { "kerry.name", "Kerry" },
            { null, "an entry without a name is ignored" }
        };

        int count = new PropertiesObjectDefinitionReader(factory).RegisterObjectDefinitions(properties);

        Assert.That(count, Is.EqualTo(1));
        Assert.That(((TestObject) factory.GetObject("kerry")).Name, Is.EqualTo("Kerry"));
    }
}
