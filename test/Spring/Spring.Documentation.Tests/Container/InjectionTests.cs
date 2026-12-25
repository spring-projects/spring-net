using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory;

namespace Shop.Receipts;

public interface IClock
{
    string Now();
}

public class ShopClock : IClock
{
    public string Now() => "12:00";
}

#region injection-class
public class ReceiptPrinter(IClock clock, int width)
{
    public string Footer { get; set; } = "";

    public string Print(string text) => $"{clock.Now()} {text.PadRight(width)} {Footer}";
}
#endregion

#region injection-code
[Configuration]
public class ReceiptConfiguration
{
    [ObjectDef]
    public virtual IClock Clock() => new ShopClock();

    [ObjectDef]
    public virtual ReceiptPrinter Printer()
        => new ReceiptPrinter(Clock(), width: 8) { Footer = "Thank you" };
}
#endregion

public class Label
{
    private readonly string _text;

    public Label(int number) => _text = "number " + number;

    public Label(string text) => _text = "text " + text;

    public override string ToString() => _text;
}

public class Discount(int percent, int days = 7)
{
    public int Percent => percent;

    public int Days => days;
}

public class Customer
{
    public Invoice Invoice { get; set; }
}

public class Invoice
{
    public Customer Customer { get; set; }
}

public class Buyer(Seller seller)
{
    public Seller Seller => seller;
}

public class Seller(Buyer buyer)
{
    public Buyer Buyer => buyer;
}

public class InjectionTests
{
    [Test]
    public void Code()
    {
        using var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == typeof(ReceiptConfiguration));
        context.Refresh();

        Assert.That(context.GetObject<ReceiptPrinter>().Print("tea"), Is.EqualTo("12:00 tea      Thank you"));
    }

    [Test]
    public void Xml()
    {
        using var context = new XmlApplicationContext("file://~/Container/injection.xml");

        Assert.That(context.GetObject<ReceiptPrinter>().Print("tea"), Is.EqualTo("12:00 tea      Thank you"));
    }

    [Test]
    public void NameChoosesTheConstructor()
    {
        using var context = new XmlApplicationContext("file://~/Container/injection-constructors.xml");

        Assert.That(context.GetObject("unnamed").ToString(), Is.EqualTo("text 5"));
        Assert.That(context.GetObject("named").ToString(), Is.EqualTo("number 5"));
    }

    [Test]
    public void CircleOfProperties()
    {
        using var context = new XmlApplicationContext("file://~/Container/injection-constructors.xml");

        var customer = context.GetObject<Customer>();
        Assert.That(customer.Invoice.Customer, Is.SameAs(customer));
    }

    [Test]
    public void RequiredWithAPrivateSetterIsNotChecked()
    {
        using var context = new XmlApplicationContext("file://~/Container/injection-required-private.xml");

        Assert.That(context.GetObject<NeedsPrivateClock>().Clock, Is.Null);
    }

    [TestCase("circle", typeof(ObjectCurrentlyInCreationException), "currently in creation")]
    [TestCase("optional", typeof(UnsatisfiedDependencyException), "Ambiguous constructor argument types")]
    [TestCase("no-arguments", typeof(ObjectCreationException), "does not have a no-argument constructor")]
    [TestCase("missing", typeof(ObjectCreationException), "Can't resolve reference to object 'clok'")]
    [TestCase("dependency-check", typeof(UnsatisfiedDependencyException), "'Invoice'")]
    [TestCase("required", typeof(ObjectCreationException), "Property 'Clock' required")]
    public void Mistakes(string name, Type exception, string message)
    {
        Assert.That(() => new XmlApplicationContext($"file://~/Container/injection-{name}.xml"),
            Throws.TypeOf(exception).With.Message.Contains(message));
    }
}

public class NeedsPrivateClock
{
    [Spring.Objects.Factory.Attributes.Required]
    public IClock Clock { get; private set; }
}

public class NeedsClock
{
    [Spring.Objects.Factory.Attributes.Required]
    public IClock Clock { get; set; }
}
