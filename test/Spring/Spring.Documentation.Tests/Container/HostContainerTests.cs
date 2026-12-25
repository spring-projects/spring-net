using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;
using Spring.Objects.Factory.Xml;

namespace Shop.Hosted
{
    public interface IPricing
    {
        string Price(string product);
    }

    public class Pricing(IConfiguration settings) : IPricing, IDisposable
    {
        public static int Disposed { get; set; }

        public string Price(string product) => $"{product}: 42 {settings["Currency"]}";

        public void Dispose() => Disposed++;
    }

    #region host-objects
    [Configuration]
    public class ShopConfiguration
    {
        // A service of the host.
        [Autowired]
        public IConfiguration Settings { get; set; }

        [ObjectDef]
        public virtual IPricing Pricing() => new Pricing(Settings);
    }
    #endregion

    public static class ShopContainer
    {
        #region host-start
        public static IApplicationContext Start(IServiceProvider services)
        {
            // Before the first container.
            Spring.LogManager.LoggerFactory = services.GetRequiredService<ILoggerFactory>();

            var context = new CodeConfigApplicationContext();
            context.ObjectFactory.RegisterSingleton("settings", services.GetRequiredService<IConfiguration>());
            context.ScanWithTypeFilter(type => type == typeof(ShopConfiguration));
            context.Refresh();
            return context;
        }
        #endregion
    }

    public static class ShopXmlContainer
    {
        #region host-start-xml
        public static IApplicationContext Start(IServiceProvider services)
        {
            // Before the first container.
            Spring.LogManager.LoggerFactory = services.GetRequiredService<ILoggerFactory>();

            var context = new GenericApplicationContext();
            context.ObjectFactory.RegisterSingleton("settings", services.GetRequiredService<IConfiguration>());
            new XmlObjectDefinitionReader(context).LoadObjectDefinitions("file://~/Container/host.xml");
            context.Refresh();
            return context;
        }
        #endregion
    }

    #region host-worker
    public class PriceWorker(IPricing pricing) : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Console.WriteLine(pricing.Price("book"));
            return Task.CompletedTask;
        }
    }
    #endregion

    public class Shared : IDisposable
    {
        public int Disposed { get; private set; }

        public void Dispose() => Disposed++;
    }
}

namespace Shop.Tests
{
    using Shop.Hosted;

    public class HostContainerTests
    {
        [TearDown]
        public void ResetLogging() => Spring.LogManager.LoggerFactory = null;

        [Test]
        public void Code() => Check(() =>
        {
            string[] args = ["--Currency=EUR"];
            #region host-program
            var builder = Host.CreateApplicationBuilder(args);

            // The container is a service of the host.
            builder.Services.AddSingleton(ShopContainer.Start);

            // An object of the container becomes a service, too.
            builder.Services.AddSingleton(services =>
                services.GetRequiredService<IApplicationContext>().GetObject<IPricing>());

            builder.Services.AddHostedService<PriceWorker>();

            using var host = builder.Build();
            #endregion
            Run(host);
        });

        [Test]
        public void Xml() => Check(() =>
        {
            var builder = Host.CreateApplicationBuilder(["--Currency=EUR"]);
            builder.Services.AddSingleton(ShopXmlContainer.Start);
            builder.Services.AddSingleton(services => services.GetRequiredService<IApplicationContext>().GetObject<IPricing>());
            builder.Services.AddHostedService<PriceWorker>();
            using var host = builder.Build();
            Run(host);
        });

        private static void Check(Action run)
        {
            Pricing.Disposed = 0;

            Assert.That(ConsoleOutput.Of(run), Has.Some.EqualTo("book: 42 EUR"));

            Assert.That(Pricing.Disposed, Is.EqualTo(2), "once by the host, once by the container");
        }

        private static void Run(IHost host)
        {
            host.Start();
            // The worker runs in the background: stopping at once can cancel it before it has started.
            host.Services.GetServices<IHostedService>().OfType<PriceWorker>().Single().ExecuteTask.GetAwaiter().GetResult();
            host.StopAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void TheContainerDisposesWhatItGotFromTheHost()
        {
            var shared = new Shared();
            var context = new GenericApplicationContext();
            context.ObjectFactory.RegisterSingleton("shared", shared);
            context.Refresh();

            context.Dispose();

            Assert.That(shared.Disposed, Is.EqualTo(1));
        }

        [Test]
        public void ALoggerFactoryThatTheHostDisposed()
        {
            var host = Host.CreateApplicationBuilder().Build();
            Spring.LogManager.LoggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
            host.Dispose();

            // Not a new container: a type initializer that fails stays broken for the whole process.
            Assert.That(() => Spring.LogManager.GetLogger("Shop"), Throws.TypeOf<ObjectDisposedException>());
        }
    }
}
