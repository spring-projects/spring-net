using System.Xml;
using NUnit.Framework;
using Spring.Core.IO;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;

namespace Spring.Objects.Factory.Xml;

/// <summary>
/// A file that uses a namespace for which no XML schema can be found must fail, and not be read again forever.
/// </summary>
[TestFixture]
public sealed class NamespaceWithoutSchemaTests
{
    private const string OwnNamespace = "http://www.example.org/no-schema";

    [TearDown]
    public void ForgetTheOwnParser()
    {
        NamespaceParserRegistry.Reset();
    }

    // the schema of the well-known parser behind /db is the one of /database
    [TestCase("http://www.springframework.net/db")]
    // the table of well-known parsers ignores the case, the set of schemas does not
    [TestCase("http://www.springframework.net/Database")]
    [TestCase("http://www.springframework.net/AOP")]
    public void WellKnownParserWithoutASchemaForTheNamespace(string namespaceUri)
    {
        AssertMissingSchemaIsReported(namespaceUri);
    }

    [Test]
    public void OwnParserRegisteredWithoutASchema()
    {
        NamespaceParserRegistry.RegisterParser(new ParserWithoutSchema());

        AssertMissingSchemaIsReported(OwnNamespace);
    }

    private static void AssertMissingSchemaIsReported(string namespaceUri)
    {
        var xml = $@"<?xml version='1.0' encoding='UTF-8' ?>
<objects xmlns='http://www.springframework.net' xmlns:x='{namespaceUri}'>
    <x:something id='anything'/>
</objects>";

        var loading = Task.Run(() =>
        {
            var reader = new XmlObjectDefinitionReader(new DefaultListableObjectFactory());
            reader.LoadObjectDefinitions(new StringResource(xml));
        });

        Assert.That(Task.WaitAny([loading], TimeSpan.FromSeconds(30)), Is.Zero, "the file is still being read");
        Assert.That(() => loading.GetAwaiter().GetResult(),
            Throws.TypeOf<ObjectDefinitionStoreException>()
                .With.Message.Contains($"No XML schema is registered for the namespace '{namespaceUri}'")
                .And.Message.Contains("something"));
    }

    [NamespaceParser(Namespace = OwnNamespace)]
    private sealed class ParserWithoutSchema : INamespaceParser
    {
        public void Init()
        {
        }

        public IObjectDefinition ParseElement(XmlElement element, ParserContext parserContext) => null;

        public ObjectDefinitionHolder Decorate(XmlNode node, ObjectDefinitionHolder definition, ParserContext parserContext) => null;
    }
}
