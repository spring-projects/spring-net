using NUnit.Framework;

namespace Spring.Expressions;

/// <summary>
/// Indexers of objects that are neither arrays, lists nor dictionaries.
/// </summary>
[TestFixture]
public sealed class IndexerNodeTests
{
    [Test]
    public void UsesTheIndexerOfTheContextOfEachCall()
    {
        var expression = Expression.Parse("[1]");

        Assert.That(expression.GetValue(new Words()), Is.EqualTo("word 1"));
        Assert.That(expression.GetValue(new Numbers()), Is.EqualTo("number 1"));
        Assert.That(expression.GetValue(new Words()), Is.EqualTo("word 1"));
    }

    [Test]
    public void ChoosesTheIndexerByTheTypeOfTheIndexOfEachCall()
    {
        var expression = Expression.Parse("[#key]");
        var target = new Overloaded();

        foreach (var (key, expected) in new (object, string)[] { (1, "int 1"), ("a", "string a"), (2, "int 2") })
        {
            Assert.That(expression.GetValue(target, new Dictionary<string, object> { ["key"] = key }), Is.EqualTo(expected));
        }
    }

    [Test]
    public void SetsThroughTheIndexerOfEachCall()
    {
        var expression = Expression.Parse("[#key]");
        var target = new Overloaded();

        expression.SetValue(target, new Dictionary<string, object> { ["key"] = 1 }, "one");
        Assert.That(target.Written, Is.EqualTo("int 1 = one"));

        expression.SetValue(target, new Dictionary<string, object> { ["key"] = "a" }, "two");
        Assert.That(target.Written, Is.EqualTo("string a = two"));
    }

    [Test]
    public void PassesNullToTheIndexerOfTheCallBefore()
    {
        var expression = Expression.Parse("[#key]");
        var target = new Overloaded();

        foreach (var (key, expected) in new (object, string)[] { ("a", "string a"), (null, "string "), ("b", "string b") })
        {
            Assert.That(expression.GetValue(target, new Dictionary<string, object> { ["key"] = key }), Is.EqualTo(expected));
        }
    }

    [Test]
    public void ThreadsThatShareAnExpressionUseTheIndexerOfTheirOwnContext()
    {
        var expression = Expression.Parse("[1]");
        var wrong = 0;

        Parallel.For(0, 100_000, i =>
        {
            var (context, expected) = i % 2 == 0 ? ((object) new Words(), "word 1") : (new Numbers(), "number 1");
            if (!expected.Equals(expression.GetValue(context)))
            {
                Interlocked.Increment(ref wrong);
            }
        });

        Assert.That(wrong, Is.Zero);
    }

    [Test]
    public void ConvertsForTheIndexerOfTheCallBefore()
    {
        var expression = Expression.Parse("[#key]");
        var words = new Words();

        foreach (var key in new object[] { 1, 3L })
        {
            Assert.That(expression.GetValue(words, new Dictionary<string, object> { ["key"] = key }), Is.EqualTo("word " + key));
        }
    }

    // reflection doesn't find a private member of a base type
    [Test]
    public void KeepsThePrivateIndexerOfABaseTypeForADerivedObject()
    {
        var expression = Expression.Parse("[1]");

        Assert.That(expression.GetValue(new Hidden()), Is.EqualTo("hidden 1"));
        Assert.That(expression.GetValue(new DerivedFromHidden()), Is.EqualTo("hidden 1"));
    }

    [Test]
    public void ReportsAnIndexThatNoIndexerCanTake()
    {
        var expression = Expression.Parse("[#key]");
        var words = new Words();
        expression.GetValue(words, new Dictionary<string, object> { ["key"] = 1 });

        Assert.That(
            () => expression.GetValue(words, new Dictionary<string, object> { ["key"] = "a" }),
            Throws.TypeOf<Core.InvalidPropertyException>());
    }

    private class Hidden
    {
        private string this[int index] => "hidden " + index;
    }

    private sealed class DerivedFromHidden : Hidden
    {
    }

    private sealed class Words
    {
        public string this[int index] => "word " + index;
    }

    private sealed class Numbers
    {
        public string this[int index] => "number " + index;
    }

    private sealed class Overloaded
    {
        public string Written { get; private set; }

        public string this[int index]
        {
            get => "int " + index;
            set => Written = $"int {index} = {value}";
        }

        public string this[string key]
        {
            get => "string " + key;
            set => Written = $"string {key} = {value}";
        }
    }
}
