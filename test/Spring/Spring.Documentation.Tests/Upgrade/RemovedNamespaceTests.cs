using System.Text;
using NUnit.Framework;
using Spring.Core.IO;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Xml;

namespace Shop.Tests;

public class RemovedNamespaceTests
{
    [TestCase("remoting", "Spring.Services")]
    [TestCase("wcf", "Spring.Services")]
    [TestCase("ems", "Spring.Messaging.Ems")]
    [TestCase("nvelocity", "Spring.Template.Velocity")]
    public void NamesThePackageThatHadIt(string name, string package)
    {
        var xml = $"""
            <objects xmlns="http://www.springframework.net" xmlns:old="http://www.springframework.net/{name}">
              <old:element />
            </objects>
            """;

        Assert.That(() => new XmlObjectFactory(new InputStreamResource(new MemoryStream(Encoding.UTF8.GetBytes(xml)), "objects.xml")),
            Throws.InstanceOf<ObjectDefinitionStoreException>()
                .With.Message.Contains($"The 'http://www.springframework.net/{name}' namespace was provided by {package}, which was removed in Spring.NET 4.0."));
    }
}
