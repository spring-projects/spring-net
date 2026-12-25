using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Attributes;

namespace Shop.Hosting
{
    public interface IPricing
    {
        decimal Price(string item);
    }

    public class Pricing(ILogger logger) : IPricing
    {
        public decimal Price(string item)
        {
            logger.LogInformation("Pricing {Item}", item);
            return 42m;
        }
    }

    #region host-configuration
    [Configuration]
    public class PricingConfiguration
    {
        // A service of the host.
        [Autowired]
        public ILoggerFactory Loggers { get; set; }

        [ObjectDef]
        public virtual IPricing Pricing() => new Pricing(Loggers.CreateLogger("Pricing"));
    }
    #endregion

    public class PriceWorker(IPricing pricing, IHostApplicationLifetime lifetime) : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            Console.WriteLine($"price: {pricing.Price("book")}");
            lifetime.StopApplication();
            return Task.CompletedTask;
        }
    }
}

namespace Shop.Tests
{
    using Shop.Hosting;

    public class HostTests
    {
        // The host disposes its logger factory, and a container that is created later must not use it.
        [TearDown]
        public void ResetLogging() => Spring.LogManager.LoggerFactory = NullLoggerFactory.Instance;

        [Test]
        public void SpringInsideTheGenericHost()
        {
            IApplicationContext started = null;
            var output = ConsoleOutput.Of(() =>
            {
                var builder = Host.CreateApplicationBuilder();
                builder.Logging.ClearProviders();
                #region host-registration
                builder.Services.AddSingleton<IApplicationContext>(services =>
                {
                    var loggers = services.GetRequiredService<ILoggerFactory>();
                    Spring.LogManager.LoggerFactory = loggers;

                    var context = new CodeConfigApplicationContext();
                    // Services of the host become objects that Spring.NET can inject.
                    context.ObjectFactory.RegisterSingleton("loggerFactory", loggers);
                    context.ScanWithTypeFilter(type => type == typeof(PricingConfiguration));
                    context.Refresh();
                    return context;
                });
                // Objects of Spring.NET become services of the host.
                builder.Services.AddSingleton(services => services.GetRequiredService<IApplicationContext>().GetObject<IPricing>());
                #endregion
                builder.Services.AddHostedService<PriceWorker>();

                using var host = builder.Build();
                started = host.Services.GetRequiredService<IApplicationContext>();
                host.Run();
            });

            Assert.That(output, Is.EqualTo(new[] { "price: 42" }));
            Assert.That(() => started.GetObject<IPricing>(), Throws.Exception, "the host closes the container");
        }
    }
}
