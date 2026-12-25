using System.Text;
using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Objects.Factory.Attributes;

namespace Shop.Resources
{
    #region resources-class
    public class Terms(IResource file)
    {
        public string Read()
        {
            using var reader = new StreamReader(file.InputStream);
            return reader.ReadToEnd();
        }
    }
    #endregion

    #region resources-code
    [Configuration]
    public class TermsConfiguration
    {
        // The container itself.
        [Autowired]
        public IResourceLoader Files { get; set; }

        [ObjectDef]
        public virtual Terms Terms() => new Terms(Files.GetResource("file://~/terms.txt"));
    }
    #endregion

    // Reads text://hello as the text "hello".
    public class TextResource : AbstractResource
    {
        private readonly string _text;

        public TextResource(string name) : base(name) => _text = GetResourceNameWithoutProtocol(name);

        public override Stream InputStream => new MemoryStream(Encoding.UTF8.GetBytes(_text));

        public override string Description => _text;
    }
}

namespace Shop.Tests
{
    using Shop.Resources;

    public class ResourcesTests
    {
        private static readonly string s_terms = Path.Combine(AppContext.BaseDirectory, "terms.txt");

        [SetUp]
        public void WriteFile() => File.WriteAllText(s_terms, "Pay in 14 days.");

        [TearDown]
        public void RemoveFile() => File.Delete(s_terms);

        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(TermsConfiguration));
            context.Refresh();

            Assert.That(context.GetObject<Terms>().Read(), Is.EqualTo("Pay in 14 days."));
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Container/resources.xml");

            Assert.That(context.GetObject<Terms>().Read(), Is.EqualTo("Pay in 14 days."));
        }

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
        public void MissingResources()
        {
            var loader = new ConfigurableResourceLoader();

            Assert.That(() => loader.GetResource("file://~/nothing.txt").InputStream, Throws.TypeOf<FileNotFoundException>());
            Assert.That(loader.GetResource("assembly://Shop/Shop.Texts/nothing.txt").InputStream, Is.Null);
            Assert.That(() => loader.GetResource("assembly://Nothing/Shop.Texts/nothing.txt"), Throws.TypeOf<FileNotFoundException>());
        }

        [Test]
        public void RelativeResources()
        {
            var file = new ConfigurableResourceLoader().GetResource("file://~/Texts/en.txt");

            Assert.That(file.CreateRelative("fi.txt").File.FullName, Is.EqualTo(Path.Combine(AppContext.BaseDirectory, "Texts", "fi.txt")));
            Assert.That(file.CreateRelative("../terms.txt").File.FullName, Is.EqualTo(s_terms));
        }

        [Test]
        public void OwnProtocol()
        {
            #region resources-register
            ResourceHandlerRegistry.RegisterResourceHandler("text", typeof(TextResource));
            #endregion

            var resource = new ConfigurableResourceLoader().GetResource("text://hello");
            Assert.That(new Terms(resource).Read(), Is.EqualTo("hello"));
            Assert.That(resource.Exists);
        }
    }
}
