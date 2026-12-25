using System.Dynamic;
using NUnit.Framework;
using Spring.Expressions;

namespace Shop.Tests;

public class ExpressionTests
{
    [Test]
    public void ReadValues()
    {
        var order = new { Customer = "Ada", Lines = new[] { 10, 20, 30 } };

        Assert.That(ExpressionEvaluator.GetValue(order, "Customer.ToUpper() + ': ' + Lines.sum()"), Is.EqualTo("ADA: 60"));
        Assert.That(ExpressionEvaluator.GetValue(order, "Lines.?{#this > 10}.count()"), Is.EqualTo(2));
    }

    [Test]
    public void ExtensionMethodsAndProperties()
    {
        var variables = new Dictionary<string, object>();
        Expression.RegisterExtensionMethod<string>("Shout", "{|self, mark| $self.ToUpper() + $mark}", variables);
        Expression.RegisterExtensionProperty("Half", (int self) => self / 2, variables);

        Assert.That(ExpressionEvaluator.GetValue("hello", "Shout('!')", variables), Is.EqualTo("HELLO!"));
        Assert.That(ExpressionEvaluator.GetValue(42, "Half", variables), Is.EqualTo(21));
    }

    [Test]
    public void SuffixedIntegers() => Assert.That(ExpressionEvaluator.GetValue(null, "5L"), Is.EqualTo(5L).And.TypeOf<long>());

    [Test]
    public void SyntaxErrors() => Assert.That(() => ExpressionEvaluator.GetValue(null, "1 +"), Throws.TypeOf<SyntaxErrorException>());

    [Test]
    public void DynamicObjects()
    {
        dynamic bag = new ExpandoObject();
        bag.Color = "blue";

        Assert.That((object) ExpressionEvaluator.GetValue(bag, "Color"), Is.EqualTo("blue"));
    }
}
