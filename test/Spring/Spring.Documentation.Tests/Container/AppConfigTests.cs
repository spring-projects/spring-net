using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;

namespace Shop.Configured
{
    public class Greeter(string greeting)
    {
        public string Greet(string name) => $"{greeting}, {name}!";
    }
}

namespace Shop.Tests
{
    using Shop.Configured;

    // App.config has the sections of an application of 3.x, and works the same on modern .NET.
    public class AppConfigTests
    {
        // The base class of CustomersTests registers its container too.
        [SetUp, TearDown]
        public void Clear() => ContextRegistry.Clear();

        [Test]
        public void ContainerFromAppConfig()
        {
            #region app-config-context
            IApplicationContext context = ContextRegistry.GetContext();
            #endregion

            Assert.That(context.GetObject<Greeter>("greeter").Greet("world"), Is.EqualTo("Hello from Data Source=shop.db, world!"));
        }
    }
}
