using System.Collections.Specialized;
using System.Globalization;
using NUnit.Framework;
using Spring.Context.Support;
using Spring.Objects.Factory;

namespace Shop.Values;

public interface ICheck;

public class WeightCheck : ICheck;

public class AddressCheck : ICheck;

public enum Speed
{
    Normal,
    Express
}

#region collections-and-values-class
public class Shipping
{
    public IReadOnlyList<string> Carriers { get; set; }
    public IDictionary<string, decimal> Prices { get; set; }
    public IList<ICheck> Checks { get; set; }
    public TimeSpan Timeout { get; set; }
}
#endregion

public class Everything
{
    public string[] Array { get; set; }
    public List<int> List { get; set; }
    public IEnumerable<int> Enumerable { get; set; }
    public ICollection<int> Collection { get; set; }
    public Dictionary<string, int> Dictionary { get; set; }
    public IReadOnlyDictionary<string, int> ReadOnlyDictionary { get; set; }
    public NameValueCollection Names { get; set; }
    public HashSet<string> Countries { get; set; }
    public List<int> GetOnly { get; } = [1];
    public string Nothing { get; set; } = "something";
    public string Empty { get; set; } = "something";
    public Speed Speed { get; set; }
    public Speed[] Speeds { get; set; }
    public decimal Price { get; set; }
    public DateTime Day { get; set; }
    public TimeSpan Days { get; set; }
    public Type Type { get; set; }
    public Uri Address { get; set; }
    public int Calculated { get; set; }
}

public class CollectionsAndValuesTests
{
    [Test]
    public void Collections()
    {
        using var context = new XmlApplicationContext("file://~/Container/collections-and-values.xml");

        var shipping = context.GetObject<Shipping>();
        Assert.That(shipping.Carriers, Is.EqualTo(new[] { "Post", "Courier" }));
        Assert.That(shipping.Prices["SE"], Is.EqualTo(7.5m));
        Assert.That(shipping.Checks[0], Is.SameAs(context.GetObject("weightCheck")));
        Assert.That(shipping.Checks[1], Is.InstanceOf<AddressCheck>());
        Assert.That(shipping.Timeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
        // The nested object belongs to its owner alone.
        Assert.That(context.GetObjects<ICheck>().Keys, Is.EqualTo(new[] { "weightCheck" }));
    }

    [TestCase("")]
    [TestCase("de-DE")]
    public void EverythingElse(string culture)
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try
        {
            using var context = new XmlApplicationContext("file://~/Container/collections-and-values-more.xml");

            var x = context.GetObject<Everything>("everything");
            Assert.That(x.Array, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(x.List, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(x.Enumerable, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(x.Collection, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(x.Dictionary, Has.Count.EqualTo(1));
            Assert.That(x.ReadOnlyDictionary, Has.Count.EqualTo(1));
            Assert.That(x.Names["theme"], Is.EqualTo("dark"));
            Assert.That(x.Countries, Is.EquivalentTo(new[] { "FI", "SE" }));
            Assert.That(x.GetOnly, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(x.Nothing, Is.Null);
            Assert.That(x.Empty, Is.Empty);
            Assert.That(x.Speed, Is.EqualTo(Speed.Express));
            Assert.That(x.Speeds, Is.EqualTo(new[] { Speed.Normal, Speed.Express }));
            Assert.That(x.Price, Is.EqualTo(4.9m));
            Assert.That(x.Day, Is.EqualTo(new DateTime(2026, 12, 25)));
            Assert.That(x.Days, Is.EqualTo(TimeSpan.FromDays(30)));
            Assert.That(x.Type, Is.EqualTo(typeof(WeightCheck)));
            Assert.That(x.Address, Is.EqualTo(new Uri("https://example.com")));
            Assert.That(x.Calculated, Is.EqualTo(42));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [TestCase("set")]
    [TestCase("read-only-dictionary")]
    [TestCase("get-only")]
    public void WhatFails(string name)
    {
        Assert.That(() => new XmlApplicationContext($"file://~/Container/collections-and-values-{name}.xml"), Throws.TypeOf<ObjectCreationException>());
    }
}
