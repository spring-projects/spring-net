using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;
using Spring.Stereotype;

namespace Shop.Settings
{
    public class Mailer(string server, int retries)
    {
        public string Describe() => $"{server}, {retries} retries";
    }

    #region settings-code
    [Configuration]
    public class MailConfiguration
    {
        [Autowired]
        public IConfiguration Settings { get; set; }

        [ObjectDef]
        public virtual Mailer Mailer()
            => new Mailer(Settings["MailServer"], Settings.GetValue<int>("MailRetries"));
    }
    #endregion

    #region settings-json-source
    public class AppSettingsVariableSource : IVariableSource
    {
        private readonly IConfiguration _settings = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .Build();

        public bool CanResolveVariable(string name) => _settings[name] != null;

        public string ResolveVariable(string name) => _settings[name];
    }
    #endregion
}

namespace Shop.Settings.Scanned
{
    #region settings-value
    [Configuration]
    public class SettingsConfiguration
    {
        [ObjectDef]
        public virtual PropertyPlaceholderConfigurer Settings() => new()
        {
            Properties = new() { ["Currency"] = "EUR" },
            EnvironmentVariableMode = EnvironmentVariableMode.Override
        };
    }

    [Component]
    public class PriceFormatter
    {
        [Value("${Currency}")]
        public string Currency { get; set; }
    }
    #endregion

    [Configuration]
    public class OneClassForBoth
    {
        [Value("${Currency}")]
        public string Currency { get; set; }

        [ObjectDef]
        public virtual PropertyPlaceholderConfigurer Settings() => new() { Properties = new() { ["Currency"] = "EUR" } };
    }

    [Configuration]
    public class VariableConfiguration
    {
        [ObjectDef]
        public virtual VariablePlaceholderConfigurer Settings() => new(new DictionaryVariableSource { { "Currency", "EUR" } });
    }
}

namespace Shop.Tests
{
    using Shop.Settings;
    using Shop.Settings.Scanned;

    public class SettingsTests
    {
        private const string Server = "MailServer";

        [SetUp]
        public void WriteFiles()
        {
            Write("settings.properties", "# the mail server of the shop\nMailServer=localhost\nMailRetries=3\n");
            Write("appsettings.json", """{ "MailServer": "localhost", "MailRetries": 3 }""");
        }

        [TearDown]
        public void RemoveFiles()
        {
            Environment.SetEnvironmentVariable(Server, null);
            Environment.SetEnvironmentVariable("Currency", null);
            File.Delete(PathOf("settings.properties"));
            File.Delete(PathOf("appsettings.json"));
        }

        [Test]
        public void Code()
        {
            #region settings-program
            IConfiguration settings = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json")
                .AddEnvironmentVariables()
                .Build();

            using var context = new CodeConfigApplicationContext();
            context.ObjectFactory.RegisterSingleton("settings", settings);
            context.Register<MailConfiguration>();
            context.Refresh();
            #endregion

            Assert.That(context.GetObject<Mailer>().Describe(), Is.EqualTo("localhost, 3 retries"));
        }

        [Test]
        public void Xml()
        {
            using (var context = new XmlApplicationContext("file://~/Container/settings.xml"))
            {
                Assert.That(context.GetObject<Mailer>().Describe(), Is.EqualTo("localhost, 3 retries"));
            }

            // The first source that knows the name wins.
            Environment.SetEnvironmentVariable(Server, "mail.shop.example");
            using (var context = new XmlApplicationContext("file://~/Container/settings.xml"))
            {
                Assert.That(context.GetObject<Mailer>().Describe(), Is.EqualTo("mail.shop.example, 3 retries"));
            }
        }

        [Test]
        public void XmlWithJson()
        {
            using var context = new XmlApplicationContext("file://~/Container/settings-json.xml");

            Assert.That(context.GetObject<Mailer>().Describe(), Is.EqualTo("localhost, 3 retries"));
        }

        [Test]
        public void ValuesAreNotInTheDebugLog()
        {
            var log = new RecordingLoggerProvider();
            using var factory = LoggerFactory.Create(logging => logging.SetMinimumLevel(LogLevel.Debug).AddProvider(log));
            Spring.LogManager.LoggerFactory = factory;
            try
            {
                using var context = new XmlApplicationContext("file://~/Container/settings.xml");
            }
            finally
            {
                Spring.LogManager.LoggerFactory = null;
            }

            Assert.That(log.Entries, Has.Some.EqualTo((LogLevel.Debug, "Resolving placeholder 'MailServer'.")));
            Assert.That(log.Entries.Select(entry => entry.ToString()), Has.None.Contains("localhost"));
            Assert.That(log.Categories, Has.Some.StartsWith("Spring.Objects.Factory.Config.VariablePlaceholderConfigurer"));
        }

        [Test]
        public void MissingValueStopsTheStart()
        {
            Write("settings.properties", "MailServer=localhost\n");

            Assert.That(() => new XmlApplicationContext("file://~/Container/settings.xml"),
                Throws.TypeOf<ObjectDefinitionStoreException>().With.Message.Contains("Could not resolve placeholder 'MailRetries'"));
        }

        [TestCase("C:/temp", "C:/temp")]
        [TestCase(@"C:\\temp", @"C:\temp")]
        [TestCase(@"C:\temp", "C:\temp")]
        public void ABackslashInAPropertyFileIsAnEscape(string text, string value)
        {
            Write("settings.properties", $"MailServer={text}\nMailRetries=3\n");

            using var context = new XmlApplicationContext("file://~/Container/settings.xml");
            Assert.That(context.GetObject<Mailer>().Describe(), Is.EqualTo($"{value}, 3 retries"));
        }

        [Test]
        public void ValueAttribute()
        {
            Assert.That(Currency(typeof(SettingsConfiguration)), Is.EqualTo("EUR"));

            Environment.SetEnvironmentVariable("Currency", "SEK");
            Assert.That(Currency(typeof(SettingsConfiguration)), Is.EqualTo("SEK"));
        }

        [Test]
        public void ValueAttributeNeedsPropertyPlaceholderConfigurer() =>
            Assert.That(() => Currency(typeof(VariableConfiguration)), Throws.TypeOf<ObjectCreationException>());

        [Test]
        public void ValueAttributeStaysEmptyInTheClassOfTheConfigurer()
        {
            using var context = Start(typeof(OneClassForBoth));

            Assert.That(context.GetObject<OneClassForBoth>().Currency, Is.Null);
        }

        private static string Currency(Type settings)
        {
            using var context = Start(settings, typeof(PriceFormatter));
            return context.GetObject<PriceFormatter>().Currency;
        }

        private static CodeConfigApplicationContext Start(params Type[] types)
        {
            var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(types.Contains);
            context.Refresh();
            return context;
        }

        private static void Write(string name, string text) => File.WriteAllText(PathOf(name), text);

        private static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, name);
    }
}
