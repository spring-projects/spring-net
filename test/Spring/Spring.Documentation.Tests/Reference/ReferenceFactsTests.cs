using System.Drawing;
using System.Net;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Core.TypeConversion;
using Spring.Data.Common;
using Spring.Messaging.Nms.Listener;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;
using Spring.Stereotype;

namespace Shop.ReferenceFacts
{
    public class Item
    {
        public string Name { get; set; }

        public object Any { get; set; }

        public Item Other { get; set; }

        public List<string> Tags { get; set; }

        public string Describe() => "original";
    }

    public class OrderService
    {
        public int MaxLines { get; set; }
    }

    public class Greeter
    {
        public virtual string Greet(string name) => "original";

        public virtual string LongGreet(string name) => "original";

        public string Fixed(string name) => "original";
    }

    public class Door
    {
        public event EventHandler Opened;

        public event EventHandler Closed;

        public event EventHandler ReClosed;

        public void Use()
        {
            Opened?.Invoke(this, EventArgs.Empty);
            Closed?.Invoke(this, EventArgs.Empty);
            ReClosed?.Invoke(this, EventArgs.Empty);
        }
    }

    public class DoorListener
    {
        public int Calls { get; private set; }

        public void Handle(object sender, EventArgs args) => Calls++;
    }

    public class Worker
    {
        public int Stopped { get; private set; }

        public void Stop() => Stopped++;

        public object Inner { get; set; }
    }

    [Component("orders")]
    public class BaseOrders;

    public class MoreOrders : BaseOrders;

    [Component]
    public class OtherOrders : BaseOrders;

    public class StepBase
    {
        public List<string> Steps { get; } = [];

        [PostConstruct(Order = 5)]
        public void Base() => Steps.Add("base");
    }

    public class StepDerived : StepBase
    {
        [PostConstruct]
        public void Last() => Steps.Add("last");

        [PostConstruct(Order = 1)]
        public void First() => Steps.Add("first");
    }

    [Configuration]
    public class NamedConfiguration
    {
        [ObjectDef(Names = "a,b")]
        public virtual Item Thing() => new();
    }

    public class Replacer : IMethodReplacer
    {
        public object Implement(object target, System.Reflection.MethodInfo method, object[] arguments) => "replaced";
    }

    public static class Created
    {
        public static List<string> Names { get; } = [];
    }

    // Without [DependsOn], objects are created in the order of their classes.
    [Component("early"), DependsOn("late")]
    public class Early
    {
        public Early() => Created.Names.Add("early");
    }

    [Component("late")]
    public class Late
    {
        public Late() => Created.Names.Add("late");
    }

    [Component]
    public class WithRequired
    {
        [Autowired, Required]
        public Late Late { get; set; }
    }
}

namespace Shop.Tests
{
    using Shop.ReferenceFacts;

    // What the reference pages say about the places where the schema or a name promises more than the code does.
    public class ReferenceFactsTests
    {
        private const string ItemType = "type='Shop.ReferenceFacts.Item, Shop'";

        private static GenericApplicationContext Xml(string body, string attributes = "")
        {
            var context = new GenericApplicationContext();
            new XmlObjectDefinitionReader(context).LoadObjectDefinitions(new StringResource(
                $"""
                 <objects xmlns='http://www.springframework.net' xmlns:aop='http://www.springframework.net/aop' xmlns:tx='http://www.springframework.net/tx'
                          xmlns:nms='http://www.springframework.net/nms' {attributes}>{body}</objects>
                 """));
            context.Refresh();
            return context;
        }

        private static Item GetItem(string content, string attributes = "") =>
            Xml($"<object id='item' {ItemType} {attributes}>{content}</object>").GetObject<Item>("item");

        [Test]
        public void DefaultMergeHasNoEffect()
        {
            static int Count(string merge, string attributes) => Xml(
                $"""
                 <object id='parent' {ItemType}><property name='Tags'><list element-type='string'><value>a</value></list></property></object>
                 <object id='item' parent='parent'><property name='Tags'><list element-type='string' {merge}><value>b</value></list></property></object>
                 """, attributes).GetObject<Item>("item").Tags.Count;

            Assert.That(Count("", "default-merge='true'"), Is.EqualTo(1));
            Assert.That(Count("merge='true'", ""), Is.EqualTo(2));
        }

        [Test]
        public void ScopeNeedsSpringWeb()
        {
            var context = Xml($"<object id='item' {ItemType} scope='session'/>");
            var first = context.GetObject("item");
            Assert.That(context.GetObject("item"), Is.SameAs(first));
        }

        [Test]
        public void ByTypeIgnoresPrimaryAndCandidates() =>
            Assert.That(
                () => Xml($"<object id='a' {ItemType} autowire-candidate='false'/><object id='b' {ItemType} primary='true'/><object id='c' {ItemType} autowire='byType'/>"),
                Throws.TypeOf<UnsatisfiedDependencyException>());

        [Test]
        public void ValueWinsOverRefAndExpression() =>
            Assert.That(GetItem("<property name='Name' value='text' ref='missing' expression='1'/>").Name, Is.EqualTo("text"));

        [Test]
        public void ReplacedMethodNeedsTheParameters()
        {
            static string Greet(string content) => Xml(
                $"""
                 <object id='replacer' type='Shop.ReferenceFacts.Replacer, Shop'/>
                 <object id='greeter' type='Shop.ReferenceFacts.Greeter, Shop'><replaced-method name='Greet' replacer='replacer'>{content}</replaced-method></object>
                 """).GetObject<Greeter>("greeter").Greet("Ada");

            Assert.That(Greet(""), Is.EqualTo("original"));
            Assert.That(Greet("<arg-type match='String'/>"), Is.EqualTo("replaced"));
        }

        [Test]
        public void ReplacedMethodsByTheEndOfTheName()
        {
            static Greeter Get(string method) => Xml(
                $"""
                 <object id='replacer' type='Shop.ReferenceFacts.Replacer, Shop'/>
                 <object id='greeter' type='Shop.ReferenceFacts.Greeter, Shop'>
                   <replaced-method name='{method}' replacer='replacer'><arg-type match='String'/></replaced-method>
                 </object>
                 """).GetObject<Greeter>("greeter");

            Assert.That(Get("Greet").LongGreet("Ada"), Is.EqualTo("replaced"));
            Assert.That(() => Get("Fixed"), Throws.TypeOf<ObjectCreationException>());
        }

        [TestCase("^(Opened|Closed)$", 2)]
        [TestCase("(Opened|Closed)", 3)]
        [TestCase("Closed", 1)]
        public void EventsByName(string name, int calls)
        {
            var context = Xml(
                $"""
                 <object id='door' type='Shop.ReferenceFacts.Door, Shop'/>
                 <object id='listener' type='Shop.ReferenceFacts.DoorListener, Shop'><listener event='{name}' method='Handle'><ref object='door'/></listener></object>
                 """);
            context.GetObject<Door>().Use();

            Assert.That(context.GetObject<DoorListener>().Calls, Is.EqualTo(calls));
        }

        [Test]
        public void SeveralEventsNeedBrackets() =>
            Assert.That(() => Xml(
                """
                <object id='door' type='Shop.ReferenceFacts.Door, Shop'/>
                <object id='listener' type='Shop.ReferenceFacts.DoorListener, Shop'><listener event='Opened|Closed' method='Handle'><ref object='door'/></listener></object>
                """), Throws.Exception);

        [Test]
        public void DefaultMethodsOfTheFile()
        {
            Assert.That(() => GetItemOfFile("default-destroy-method='Missing'"), Throws.Nothing);
            Assert.That(() => GetItemOfFile("default-init-method='Missing'"), Throws.InstanceOf<ObjectCreationException>());

            static void GetItemOfFile(string attributes)
            {
                using var context = Xml($"<object id='item' {ItemType}/>", attributes);
            }
        }

        [Test]
        public void DestroyMethods()
        {
            const string worker = "type='Shop.ReferenceFacts.Worker, Shop' destroy-method='Stop'";
            Worker single, prototype;
            using (var context = Xml(
                       $"""
                        <object id='single' {worker}><property name='Inner'><object {worker}/></property></object>
                        <object id='prototype' {worker} singleton='false'/>
                        """))
            {
                single = context.GetObject<Worker>("single");
                prototype = context.GetObject<Worker>("prototype");
            }

            Assert.That(single.Stopped, Is.EqualTo(1));
            Assert.That(((Worker) single.Inner).Stopped, Is.EqualTo(1));
            Assert.That(prototype.Stopped, Is.Zero);
        }

        [Test]
        public void LookupMethodMustBeVirtual() =>
            Assert.That(() => GetItem("<lookup-method name='Describe' object='item'/>"), Throws.TypeOf<ObjectCreationException>());

        [Test]
        public void ValuesWithATypeAndWithSpaces()
        {
            Assert.That(GetItem("<property name='Any'><value type='System.Int32'>5</value></property>").Any, Is.EqualTo(5));
            Assert.That(GetItem("<property name='Name'><value>  </value></property>").Name, Is.Empty);
            Assert.That(GetItem("<property name='Name'><value xml:space='preserve'>  </value></property>").Name, Is.EqualTo("  "));
        }

        [Test]
        public void PartsHaveAFixedOrder() =>
            Assert.That(() => GetItem("<property name='Name' value='a'/><constructor-arg value='b'/>"), Throws.InstanceOf<ObjectDefinitionStoreException>());

        [TestCase("<aop:config><aop:advisor advice-ref='x'/></aop:config>")]
        [TestCase("<tx:advice/>")]
        public void RequiredInSpiteOfTheSchema(string element) =>
            Assert.That(() => Xml(element), Throws.InstanceOf<ObjectDefinitionStoreException>());

        [TestCase("", true)]
        [TestCase("pubsub-domain='true'", true)]
        [TestCase("pubsub-domain='false'", false)]
        public void PubSubDomainOfTheListenerDecides(string pubSubDomain, bool topic)
        {
            var factory = new DefaultListableObjectFactory();
            new XmlObjectDefinitionReader(factory).LoadObjectDefinitions(new StringResource(
                $"""
                 <objects xmlns='http://www.springframework.net' xmlns:nms='http://www.springframework.net/nms'>
                   <nms:listener-container destination-type='topic'>
                     <nms:listener id='orders' ref='handler' destination='shop.orders' {pubSubDomain}/>
                   </nms:listener-container>
                 </objects>
                 """));

            var definition = factory.GetObjectDefinition("orders");
            Assert.That(definition.ObjectType, Is.EqualTo(typeof(SimpleMessageListenerContainer)));
            Assert.That(Convert.ToBoolean(definition.PropertyValues.GetPropertyValue("PubSubDomain").Value), Is.EqualTo(topic));
        }

        // The runtime redirects old versions of its own assemblies, so these names need no redirect.
        [TestCase("SqlServer-1.1", true)]
        [TestCase("SqlServer-2.0", true)]
        [TestCase("OracleClient-2.0", true)]
        [TestCase("Odbc-1.1", true)]
        [TestCase("OleDb-4.0", true)]
        [TestCase("SqlServer", false)]
        public void ProviderOfOneRuntime(string name, bool netFramework)
        {
            if (netFramework != RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.Ordinal))
            {
                Assert.That(() => DbProviderFactory.GetDbProvider(name), Throws.TypeOf<NoSuchObjectDefinitionException>());
            }
            else if (netFramework)
            {
                Assert.That(DbProviderFactory.GetDbProvider(name), Is.Not.Null);
            }
            else
            {
                // The name is known, but this project has no driver for it.
                Assert.That(() => DbProviderFactory.GetDbProvider(name), Throws.TypeOf<UnsatisfiedDependencyException>());
            }
        }

        [Test]
        public void AttributesOnScannedClasses()
        {
            static void Start(params Type[] types)
            {
                using var context = new CodeConfigApplicationContext();
                context.ScanWithTypeFilter(types.Contains);
                context.Refresh();
            }

            Created.Names.Clear();
            Start(typeof(Early), typeof(Late));
            Assert.That(Created.Names, Is.EqualTo(new[] { "early", "late" }), "[DependsOn] has no effect on a class");

            using (var context = new CodeConfigApplicationContext())
            {
                context.ScanWithTypeFilter(type => typeof(BaseOrders).IsAssignableFrom(type));
                context.Refresh();
                Assert.That(context.GetObjectNamesForType(typeof(BaseOrders)), Is.EquivalentTo(new[] { "orders", typeof(OtherOrders).FullName }), "MoreOrders has the name of its base class");
            }

            using (var context = new CodeConfigApplicationContext())
            {
                context.ScanWithTypeFilter(type => type == typeof(NamedConfiguration));
                context.Refresh();
                Assert.That(context.GetObject("Thing"), Is.SameAs(context.GetObject("a")).And.SameAs(context.GetObject("b")));
            }

            Assert.That(() => Start(typeof(WithRequired), typeof(Late)), Throws.TypeOf<ObjectInitializationException>().Or.TypeOf<ObjectCreationException>());
        }

        [Test]
        public void StepsOfTheBaseClassComeFirst()
        {
            var context = Xml(
                """
                <context:attribute-config xmlns:context='http://www.springframework.net/context'/>
                <object id='steps' type='Shop.ReferenceFacts.StepDerived, Shop'/>
                """);

            Assert.That(context.GetObject<StepDerived>().Steps, Is.EqualTo(new[] { "base", "first", "last" }));
        }

        private static bool Validate(string rules, object value)
        {
            var context = Xml($"<v:group xmlns:v='http://www.springframework.net/validation' id='rules'>{rules}</v:group>");
            return context.GetObject<Spring.Validation.IValidator>("rules").Validate(value, new Spring.Validation.ValidationErrors());
        }

        private const string Pass = "<v:condition test='true'/>";
        private const string Fail = "<v:condition test='false'/>";
        private const string Skipped = "<v:condition test='false' when='false'/>";

        [TestCase("<v:any>" + Skipped + Fail + "</v:any>", true)]
        [TestCase("<v:exclusive>" + Skipped + Pass + "</v:exclusive>", false)]
        [TestCase("<v:exclusive>" + Pass + Pass + Pass + "</v:exclusive>", false)]
        [TestCase("<v:exclusive fast-validate='false'>" + Pass + Pass + Pass + "</v:exclusive>", false)]
        [TestCase("<v:regex test=\"''\"/>", true)]
        [TestCase("<v:regex test=\"'a'\"/>", false)]
        [TestCase("<v:regex test=\"'ab'\" expression='a'/>", false)]
        [TestCase("<v:required test='0'/>", false)]
        [TestCase("<v:required test='DateTime.MaxValue'/>", false)]
        [TestCase("<v:group when='false'><v:collection context='null'>" + Fail + "</v:collection></v:group>", true)]
        public void Rules(string rules, bool valid) => Assert.That(Validate(rules, "value"), Is.EqualTo(valid));

        [Test]
        public void RulesThatThrow()
        {
            Assert.That(() => Validate("<v:regex test='null' expression='a'/>", "value"), Throws.ArgumentException);
            Assert.That(() => Validate("<v:collection context='null' when='false'>" + Fail + "</v:collection>", "value"), Throws.ArgumentException);
            Assert.That(
                () => Validate("<v:condition test='false'><v:exception throw='new System.ArgumentException(ToString())'/></v:condition>", "value"),
                Throws.TypeOf<Spring.Validation.ValidationException>());
            Assert.That(
                () => Validate("<v:group>" + Pass + "<v:exception throw=\"new System.ArgumentException('no')\"/></v:group>", "value"),
                Throws.InstanceOf<ObjectDefinitionStoreException>(), "what to do comes before the rules");
        }

        [Test]
        public void ConvertedTexts()
        {
            static T Convert<T>(string text) => (T) TypeConversionUtils.ConvertValueIfNecessary(typeof(T), text, null);

            Assert.That(Convert<Color>("255,0,0"), Is.EqualTo(Color.FromArgb(255, 0, 0)));
            Assert.That(Convert<Color>("128,255,0,0").A, Is.EqualTo(128));
            Assert.That(Convert<NetworkCredential>(@"shop\ada:secret").Domain, Is.EqualTo("shop"));
            Assert.That(Convert<NetworkCredential>("ada:secret").UserName, Is.EqualTo("ada"));
            Assert.That(Convert<TimeSpan>("5"), Is.EqualTo(TimeSpan.FromDays(5)));
            Assert.That(Convert<Microsoft.Extensions.Logging.LogLevel>("warn"), Is.EqualTo(Microsoft.Extensions.Logging.LogLevel.Warning));
            Assert.That(Convert<string[]>("a, b"), Is.EqualTo(new[] { "a", " b" }));
            Assert.That(Convert<int[]>("1,2"), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(() => Convert<NetworkCredential>("ada:pass-word"), Throws.Exception);
        }

        [Test]
        public void VariablesFromFoldersAndArguments()
        {
            Assert.That(
                new SpecialFolderVariableSource().ResolveVariable("ApplicationData"),
                Is.EqualTo(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)));
            Assert.That(new CommandLineArgsVariableSource(["/retries:5"]).ResolveVariable("retries"), Is.EqualTo("5"));
        }

        [Test]
        public void AnUnknownPlaceholderEndsTheReplacement()
        {
            var values = new DictionaryVariableSource();
            values.Add("known", "K");
            var context = new GenericApplicationContext();
            context.ObjectFactory.RegisterObjectDefinition("item", new RootObjectDefinition(typeof(Item))
            {
                PropertyValues = new Spring.Objects.MutablePropertyValues { { "Name", "${known}-${missing}-${known}" } }
            });
            context.AddObjectFactoryPostProcessor(new VariablePlaceholderConfigurer(values) { IgnoreUnresolvablePlaceholders = true });
            context.Refresh();

            Assert.That(context.GetObject<Item>("item").Name, Is.EqualTo("K-${missing}-${known}"));
        }

        [Test]
        public void OverrideFromAFile()
        {
            var context = new GenericApplicationContext();
            context.ObjectFactory.RegisterObjectDefinition("orderService", new RootObjectDefinition(typeof(OrderService)));
            context.AddObjectFactoryPostProcessor(new PropertyOverrideConfigurer
            {
                Locations = [new FileSystemResource("file://~/Reference/overrides.xml")]
            });
            context.Refresh();

            Assert.That(context.GetObject<OrderService>("orderService").MaxLines, Is.EqualTo(50));
        }

        [Test]
        public void OverrideAProperty()
        {
            var context = new GenericApplicationContext();
            context.ObjectFactory.RegisterObjectDefinition("item", new RootObjectDefinition(typeof(Item)));
            context.AddObjectFactoryPostProcessor(new PropertyOverrideConfigurer { Properties = new() { ["item.Name"] = "other" } });
            context.Refresh();

            Assert.That(context.GetObject<Item>("item").Name, Is.EqualTo("other"));
        }
    }
}
