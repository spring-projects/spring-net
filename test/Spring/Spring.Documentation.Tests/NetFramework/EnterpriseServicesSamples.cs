using NUnit.Framework;
using Spring.Context.Support;
using Spring.Data.Core;

namespace Shop.Tests
{
    // Transactions of Enterprise Services are distributed ones, so this checks only the configuration.
    public class EnterpriseServicesSamples
    {
        [Test]
        public void ConfigurationIsValid()
        {
            using var context = new XmlApplicationContext("NetFramework/enterprise-services.xml");

            Assert.That(context.GetObject<ServiceDomainPlatformTransactionManager>().TrackingAppName, Is.EqualTo("Shop"));
        }
    }
}
