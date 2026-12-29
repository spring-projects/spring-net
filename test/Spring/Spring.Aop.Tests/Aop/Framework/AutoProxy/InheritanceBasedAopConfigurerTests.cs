using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Aspects.Exceptions;
using Spring.Objects.Factory.Support;

namespace Spring.Aop.Framework.AutoProxy;

[TestFixture]
public class InheritanceBasedAopConfigurerTests
{
    [Test]
    public void ProxyInterfacesWarnsThatItHasNoEffect([Values] bool proxyInterfaces)
    {
        ILoggerFactory original = LogManager.LoggerFactory;
        using ExceptionHandlerAspectIntegrationTests.CapturingLoggerFactory log = new();
        LogManager.LoggerFactory = log;
        try
        {
            InheritanceBasedAopConfigurer configurer = new() { ProxyInterfaces = proxyInterfaces };

            configurer.PostProcessObjectFactory(new DefaultListableObjectFactory());
        }
        finally
        {
            LogManager.LoggerFactory = original;
        }

        string[] warnings = log.LoggerEvents
            .Where(e => e.Level == LogLevel.Warning && e.Category.EndsWith(nameof(InheritanceBasedAopConfigurer)))
            .Select(e => e.Message)
            .ToArray();
        Assert.That(warnings, Has.Length.EqualTo(proxyInterfaces ? 1 : 0));
    }
}
