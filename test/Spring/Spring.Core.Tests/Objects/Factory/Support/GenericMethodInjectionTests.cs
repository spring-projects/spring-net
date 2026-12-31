using System.Reflection;
using NUnit.Framework;
using Spring.Objects.Factory.Xml;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// &lt;replaced-method&gt; and &lt;lookup-method&gt; on generic methods.
/// </summary>
[TestFixture]
public class GenericMethodInjectionTests
{
    public class Vault
    {
        public virtual T Get<T>(T value) => value;
        public virtual string Name<T>() => "own";
        public virtual void Store<T>(string key)
        {
        }

        public virtual string Read<T>(in T value) => "own";
        public virtual int Count<T>(List<T> items) => -1;
        public virtual string Limit<T>(T value) where T : struct, IComparable => "own";
        public virtual string Size<T>() where T : unmanaged => "own";
    }

    public class Index<TKey>
    {
        public virtual string Find<T>(TKey key) => "own";
    }

    public abstract class Shop
    {
        public abstract T Create<T>() where T : class;
        public virtual T Own<T>() => default;
    }

    public record Product;

    // the constraints name the type parameter of the class, which the classes below it have a type for
    public class Factory<TBase>
    {
        public virtual TBase Create() => default;
        public virtual U Create<U>() where U : TBase => default;
        public virtual U Sub<U>() where U : TBase => default;
        public virtual U Same<U>() where U : IEquatable<TBase> => default;
        public virtual U Listed<U>() where U : IEnumerable<TBase[]> => default;
        public virtual U Pick<T, U>(T value) where T : IComparable<T> where U : T => default;
    }

    public class ProductFactory : Factory<Product>;

    public class NumberFactory : Factory<int>;

    public class AnyFactory : Factory<object>;

    public class Mill
    {
        public virtual string Create() => "own";
        public virtual T Create<T>() where T : new() => new T();
        public virtual T DoCreate<T>() where T : new() => new T();
    }

    public class Shelf
    {
        public virtual string Put<TItem>(TItem item) => "own";
    }

#if NET
    public class Frame
    {
        public virtual string Kind<T>() where T : allows ref struct => "own";
        public virtual T Pass<T>(T value) where T : allows ref struct => value;
    }
#endif

    public class Recorder : IMethodReplacer
    {
        public MethodInfo Method;
        public object[] Arguments;
        public object Result;

        public object Implement(object target, MethodInfo method, object[] arguments)
        {
            Method = method;
            Arguments = (object[]) arguments.Clone();
            return Result;
        }
    }

    [Test]
    public void ReplacesAGenericMethod([Values(5, "five")] object value)
    {
        var (vault, replacer) = Create<Vault>(Replaced("Get", "T"));
        replacer.Result = value;

        object result = typeof(Vault).GetMethod(nameof(Vault.Get))!.MakeGenericMethod(value.GetType()).Invoke(vault, [value]);

        Assert.That(result, Is.EqualTo(value));
        Assert.That(replacer.Arguments, Is.EqualTo(new[] { value }));
        Assert.That(replacer.Method.Name, Is.EqualTo("Get"));
        Assert.That(replacer.Method.GetGenericArguments(), Is.EqualTo(new[] { value.GetType() }));
    }

    [Test]
    public void ReplacesGenericMethodsWithOtherSignatures()
    {
        var (vault, replacer) = Create<Vault>(Replaced("Name"), Replaced("Store", "String"), Replaced("Read", "T"),
            Replaced("Count", "List"), Replaced("Limit", "T"), Replaced("Size"));

        replacer.Result = "replaced";
        Assert.That(vault.Name<int>(), Is.EqualTo("replaced"));
        Assert.That(replacer.Method.GetGenericArguments(), Is.EqualTo(new[] { typeof(int) }));

        replacer.Result = null;
        vault.Store<int>("key");
        Assert.That(replacer.Arguments, Is.EqualTo(new object[] { "key" }));

        replacer.Result = "replaced";
        int number = 3;
        Assert.That(vault.Read(in number), Is.EqualTo("replaced"));
        Assert.That(replacer.Arguments, Is.EqualTo(new object[] { 3 }));
        Assert.That(vault.Limit(4), Is.EqualTo("replaced"));

        replacer.Result = "replaced";
        Assert.That(vault.Size<int>(), Is.EqualTo("replaced"));

        replacer.Result = 2;
        List<string> items = ["a", "b"];
        Assert.That(vault.Count(items), Is.EqualTo(2));
        Assert.That(replacer.Arguments[0], Is.SameAs(items));
    }

    [Test]
    public void ReplacesAGenericMethodOfAGenericClass()
    {
        var (index, replacer) = Create<Index<int>>(Replaced("Find", "Int32"));
        replacer.Result = "replaced";

        Assert.That(index.Find<string>(1), Is.EqualTo("replaced"));
        Assert.That(replacer.Method.GetGenericArguments(), Is.EqualTo(new[] { typeof(string) }));
    }

    [Test]
    public void ThrowsIfAReplacerReturnsNoValueForAValueType()
    {
        var (vault, _) = Create<Vault>(Replaced("Get", "T"));

        Assert.That(() => vault.Get(1), Throws.InvalidOperationException.With.Message.Contains("returned null"));
        Assert.That(vault.Get("kept"), Is.Null);
    }

    [Test]
    public void LooksUpTheObjectForAGenericMethod()
    {
        DefaultListableObjectFactory factory = new();
        RootObjectDefinition definition = new(typeof(Shop));
        definition.MethodOverrides.Add(new LookupMethodOverride("Create", "goods"));
        definition.MethodOverrides.Add(new LookupMethodOverride("Own", "goods"));
        factory.RegisterObjectDefinition("shop", definition);
        factory.RegisterSingleton("goods", "goods");

        Shop shop = (Shop) factory.GetObject("shop");

        Assert.That(shop.Create<string>(), Is.EqualTo("goods"));
        Assert.That(shop.Own<object>(), Is.EqualTo("goods"));
        Assert.That(() => shop.Create<Version>(), Throws.TypeOf<InvalidCastException>());
    }

    [Test]
    public void ReplacesGenericMethodsConstrainedByTheTypeArgumentOfTheBaseClass()
    {
        var (factory, replacer) = Create<ProductFactory>(Replaced("Sub"), Replaced("Same"), Replaced("Listed"), Replaced("Pick", "T"));
        Product product = new();
        List<Product[]> list = [];

        replacer.Result = product;
        Assert.That(factory.Sub<Product>(), Is.SameAs(product));
        Assert.That(factory.Same<Product>(), Is.SameAs(product));

        replacer.Result = list;
        Assert.That(factory.Listed<List<Product[]>>(), Is.SameAs(list));

        replacer.Result = "picked";
        Assert.That(factory.Pick<string, string>("a"), Is.EqualTo("picked"));
    }

    [Test]
    public void ReplacesGenericMethodsConstrainedByAValueTypeOrObject()
    {
        var (numbers, five) = Create<NumberFactory>(Replaced("Sub"));
        five.Result = 5;
        Assert.That(numbers.Sub<int>(), Is.EqualTo(5));

        var (any, text) = Create<AnyFactory>(Replaced("Sub"));
        text.Result = "text";
        Assert.That(any.Sub<string>(), Is.EqualTo("text"));
    }

    [Test]
    public void LooksUpTheObjectBesideAGenericMethodConstrainedByTheTypeArgumentOfTheBaseClass()
    {
        Product product = new();
        ProductFactory factory = LookUp<ProductFactory>(product);

        Assert.That(factory.Create(), Is.SameAs(product));
    }

    [Test]
    public void ALookupForAMethodThatIsNotGenericLeavesTheGenericOnesAsTheyAre()
    {
        Mill mill = LookUp<Mill>("looked up");

        Assert.That(mill.Create(), Is.EqualTo("looked up"));
        Assert.That(mill.Create<List<int>>(), Is.Empty);
        Assert.That(mill.DoCreate<List<int>>(), Is.Empty);
    }

    [Test]
    public void AReplacerForAMethodThatIsNotGenericLeavesTheGenericOnesAsTheyAre()
    {
        var (mill, replacer) = Create<Mill>(Replaced("Create"));
        replacer.Result = "replaced";

        Assert.That(mill.Create(), Is.EqualTo("replaced"));
        Assert.That(mill.Create<List<int>>(), Is.Empty);
        Assert.That(mill.DoCreate<List<int>>(), Is.Empty);
    }

    [Test]
    public void ATypeParameterIsMatchedByItsExactNameOnly([Values] bool exact)
    {
        var (shelf, replacer) = Create<Shelf>(Replaced("Put", exact ? "TItem" : "Item"));
        replacer.Result = "replaced";

        Assert.That(shelf.Put(1), Is.EqualTo(exact ? "replaced" : "own"));
    }

    [Test]
    public void TheOverrideOfAGenericMethodIsSearchedForOnce()
    {
        CountingOverride counting = new("Get");
        RootObjectDefinition definition = new(typeof(Vault));
        definition.MethodOverrides.Add(counting);
        MethodInfo get = typeof(Vault).GetMethod(nameof(Vault.Get))!;

        Assert.That(new Finder(definition).Find(get.MakeGenericMethod(typeof(int))), Is.SameAs(counting));
        int matched = counting.Matched;

        // another instance of the object and other type arguments ask about the same method
        Assert.That(new Finder(definition).Find(get.MakeGenericMethod(typeof(string))), Is.SameAs(counting));
        Assert.That(counting.Matched, Is.EqualTo(matched));
    }

    [Test]
    public void AnOverrideThatIsAddedAfterASearchIsFound()
    {
        RootObjectDefinition definition = new(typeof(Vault));
        definition.MethodOverrides.Add(Replaced("Name"));
        Finder finder = new(definition);
        MethodInfo get = typeof(Vault).GetMethod(nameof(Vault.Get))!.MakeGenericMethod(typeof(int));
        Assert.That(finder.Find(get), Is.Null);

        ReplacedMethodOverride added = Replaced("Get", "T");
        definition.MethodOverrides.Add(added);

        Assert.That(finder.Find(get), Is.SameAs(added));
    }

#if NET
    [Test]
    public void ReplacesGenericMethodsThatAllowARefStruct()
    {
        var (frame, replacer) = Create<Frame>(Replaced("Kind"), Replaced("Pass", "T"));

        replacer.Result = "replaced";
        Assert.That(frame.Kind<int>(), Is.EqualTo("replaced"));
        Assert.That(frame.Pass("passed"), Is.EqualTo("replaced"));
        replacer.Result = 2;
        Assert.That(frame.Pass(1), Is.EqualTo(2));
    }
#endif

    private sealed class CountingOverride(string methodName) : MethodOverride(methodName)
    {
        public int Matched;

        public override bool Matches(MethodInfo method)
        {
            Matched++;
            return method.Name == MethodName;
        }
    }

    // gives the test what the replacers of an object ask
    private sealed class Finder(IConfigurableObjectDefinition definition)
        : AbstractMethodReplacer(definition, new DefaultListableObjectFactory())
    {
        public MethodOverride Find(MethodInfo method) => GetOverride(method);

        public override object Implement(object target, MethodInfo method, object[] arguments) => null;
    }

    private static ReplacedMethodOverride Replaced(string name, params string[] argumentTypes)
    {
        ReplacedMethodOverride replaced = new(name, "replacer");
        foreach (string argumentType in argumentTypes)
        {
            replaced.AddTypeIdentifier(argumentType);
        }

        return replaced;
    }

    private static T LookUp<T>(object goods)
    {
        DefaultListableObjectFactory factory = new();
        RootObjectDefinition definition = new(typeof(T));
        definition.MethodOverrides.Add(new LookupMethodOverride("Create", "goods"));
        factory.RegisterObjectDefinition("target", definition);
        factory.RegisterSingleton("goods", goods);
        return (T) factory.GetObject("target");
    }

    internal static (T Object, Recorder Replacer) Create<T>(params MethodOverride[] overrides)
    {
        DefaultListableObjectFactory factory = new();
        RootObjectDefinition definition = new(typeof(T));
        foreach (MethodOverride methodOverride in overrides)
        {
            definition.MethodOverrides.Add(methodOverride);
        }

        Recorder replacer = new();
        factory.RegisterObjectDefinition("target", definition);
        factory.RegisterSingleton("replacer", replacer);
        return ((T) factory.GetObject("target"), replacer);
    }
}

/// <summary>
/// &lt;replaced-method&gt; on methods with <c>ref</c> and <c>out</c> parameters.
/// </summary>
[TestFixture]
public class ByRefMethodReplacementTests
{
    public class Scale
    {
        public virtual void Swap(ref string left, ref int right, out long total) => total = -1;
        public virtual void Exchange<T>(ref T left, ref T right)
        {
        }
    }

    private class Swapper : IMethodReplacer
    {
        public object Implement(object target, MethodInfo method, object[] arguments)
        {
            if (method.Name == "Swap")
            {
                arguments[0] = (string) arguments[0] + "!";
                arguments[1] = (int) arguments[1] + 1;
                arguments[2] = 40L;
            }
            else
            {
                (arguments[0], arguments[1]) = (arguments[1], arguments[0]);
            }

            return null;
        }
    }

    [Test]
    public void TheCallerGetsWhatTheReplacerLeavesInTheArguments()
    {
        Scale scale = Create("Swap", "String", "Int32", "Int64");
        string left = "a";
        int right = 1;

        scale.Swap(ref left, ref right, out long total);

        Assert.That(left, Is.EqualTo("a!"));
        Assert.That(right, Is.EqualTo(2));
        Assert.That(total, Is.EqualTo(40L));
    }

    [Test]
    public void TheCallerOfAGenericMethodGetsWhatTheReplacerLeavesInTheArguments()
    {
        Scale scale = Create("Exchange", "T", "T");
        int one = 1;
        int two = 2;
        string first = "x";
        string second = "y";

        scale.Exchange(ref one, ref two);
        scale.Exchange(ref first, ref second);

        Assert.That(new[] { one, two }, Is.EqualTo(new[] { 2, 1 }));
        Assert.That(new[] { first, second }, Is.EqualTo(new[] { "y", "x" }));
    }

    private static Scale Create(string method, params string[] argumentTypes)
    {
        ReplacedMethodOverride replaced = new(method, "replacer");
        foreach (string argumentType in argumentTypes)
        {
            replaced.AddTypeIdentifier(argumentType);
        }

        DefaultListableObjectFactory factory = new();
        RootObjectDefinition definition = new(typeof(Scale));
        definition.MethodOverrides.Add(replaced);
        factory.RegisterObjectDefinition("scale", definition);
        factory.RegisterSingleton("replacer", new Swapper());
        return (Scale) factory.GetObject("scale");
    }
}
