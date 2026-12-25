using System.Drawing;
using NUnit.Framework;
using Spring.Core.IO;
using Spring.Core.TypeConversion;

namespace Shop.Tests;

public class ResourceTests
{
    [TestCase("objects.xml", typeof(FileSystemResource), true)]
    [TestCase("file://objects.xml", typeof(FileSystemResource), true)]
    [TestCase("file://~/objects.xml", typeof(FileSystemResource), true)]
    [TestCase("assembly://Spring.Core/Spring.Objects.Factory.Xml/spring-objects-2.0.xsd", typeof(AssemblyResource), true)]
    [TestCase("config://spring/objects", typeof(ConfigSectionResource), false)]
    [TestCase("http://localhost:1/objects.xml", typeof(UrlResource), false)]
    public void Protocols(string name, Type type, bool exists)
    {
        var resource = new ConfigurableResourceLoader().GetResource(name);

        Assert.That(resource, Is.TypeOf(type));
        Assert.That(resource.Exists, Is.EqualTo(exists));
    }

    [Test]
    public void WebProtocolNeedsSpringWeb() =>
        Assert.That(() => new ConfigurableResourceLoader().GetResource("web://~/objects.xml"), Throws.TypeOf<UriFormatException>());

    [Test]
    public void Converters()
    {
        Assert.That(Convert<TimeSpan>("5s"), Is.EqualTo(TimeSpan.FromSeconds(5)));
        Assert.That(Convert<Uri>("http://localhost/"), Is.EqualTo(new Uri("http://localhost/")));
        Assert.That(Convert<Type>("System.Int32"), Is.EqualTo(typeof(int)));
        Assert.That(Convert<Color>("255,0,0"), Is.EqualTo(Color.FromArgb(255, 0, 0)));
        Assert.That(Convert<Guid>("6b3f1760-0000-0000-0000-000000000000"), Is.EqualTo(new Guid("6b3f1760-0000-0000-0000-000000000000")));
#if NET
        Assert.That(Convert<DateOnly>("2026-12-25"), Is.EqualTo(new DateOnly(2026, 12, 25)));
#endif
    }

    private static T Convert<T>(string text) => (T) TypeConversionUtils.ConvertValueIfNecessary(typeof(T), text, "property");
}
