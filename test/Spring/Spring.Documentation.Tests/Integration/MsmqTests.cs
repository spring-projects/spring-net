using NUnit.Framework;
using Spring.Messaging.Support.Converters;

namespace Shop.Tests;

// What can be checked without MSMQ. Sending and receiving is in Spring.Messaging.Tests, which needs it.
public class MsmqTests
{
    [Test]
    public void XmlMessages() =>
        Assert.That(new XmlMessageConverter { TargetTypes = [typeof(string)] }.ToMessage("order 1").Body, Is.EqualTo("order 1"));

    [Test]
    public void BinaryMessagesFailOnModernDotNet()
    {
        var message = new Experimental.System.Messaging.Message();

        Assert.That(() => new Experimental.System.Messaging.BinaryMessageFormatter().Write(message, "order 1"),
            Throws.TypeOf<PlatformNotSupportedException>());
    }
}
