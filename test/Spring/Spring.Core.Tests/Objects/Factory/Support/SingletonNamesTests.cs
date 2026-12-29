using NUnit.Framework;

namespace Spring.Objects.Factory.Support;

[TestFixture]
public class SingletonNamesTests
{
    [Test]
    public void AreNoneWithoutSingletons()
    {
        var factory = new DefaultListableObjectFactory();

        Assert.That(factory.SingletonNames, Is.Empty);
    }

    [Test]
    public void KeepANameWithACommaWhole()
    {
        var factory = new DefaultListableObjectFactory();
        factory.RegisterSingleton("a,b", new object());

        Assert.That(factory.SingletonNames, Is.EqualTo(new[] { "a,b" }));
    }
}
