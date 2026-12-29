using System.Runtime.CompilerServices;
using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Objects.Factory.Support;

namespace Spring.Proxy;

/// <summary>
/// Proxies of methods that return by reference return the reference of the target.
/// </summary>
[TestFixture]
public class RefReturnProxyTypeBuilderTests
{
    public interface IStore<T>
    {
        ref readonly T Item();
    }

    public interface ICell : IStore<string>
    {
        [IndexerName("Number")]
        ref int this[int index] { get; }
        ref readonly T Peek<T>(T[] items);
        ref int Value();
        ref string Name { get; }
        ref readonly int Price { get; }
        ref readonly int Fixed(in int offset);
        ref T First<T>(T[] items);
        int Read();
    }

    public class Cell : ICell
    {
        private int _value = 1;
        private string _name = "new";
        private readonly string _item = "none";

        [IndexerName("Number")]
        public virtual ref int this[int index] => ref _value;
        public virtual ref readonly string Item() => ref _item;
        public virtual ref readonly T Peek<T>(T[] items) => ref items[0];
        public virtual ref int Value() => ref _value;
        public virtual ref string Name => ref _name;
        public virtual ref readonly int Price => ref _value;
        public virtual ref readonly int Fixed(in int offset) => ref _value;
        public virtual ref T First<T>(T[] items) => ref items[0];
        public virtual int Read() => _value;
    }

    public class FinalCell : ICell
    {
        private int _value = 1;
        private string _name = "new";
        private readonly string _item = "none";

        [IndexerName("Number")]
        public ref int this[int index] => ref _value;
        public ref readonly string Item() => ref _item;
        public ref readonly T Peek<T>(T[] items) => ref items[0];
        public ref int Value() => ref _value;
        public ref string Name => ref _name;
        public ref readonly int Price => ref _value;
        public ref readonly int Fixed(in int offset) => ref _value;
        public ref T First<T>(T[] items) => ref items[0];
        public int Read() => _value;
    }

    public class ExplicitCell : ICell
    {
        private int _value = 1;
        private string _name = "new";
        private readonly string _item = "none";

        ref int ICell.this[int index] => ref _value;
        ref readonly string IStore<string>.Item() => ref _item;
        ref readonly T ICell.Peek<T>(T[] items) => ref items[0];
        ref int ICell.Value() => ref _value;
        ref string ICell.Name => ref _name;
        ref readonly int ICell.Price => ref _value;
        ref readonly int ICell.Fixed(in int offset) => ref _value;
        ref T ICell.First<T>(T[] items) => ref items[0];
        int ICell.Read() => _value;
    }

    public class Shelf<T>
    {
        public virtual ref readonly T Item(T[] items) => ref items[0];
        public virtual ref readonly TItem Peek<TItem>(TItem[] items) => ref items[0];
    }

    public class NumberShelf : Shelf<int>;

    // .NET Framework can't call a generic method, or a method of a generic type, that returns 'ref readonly'
    // through an interface. A proxy that derives from the class leaves such a method as it is.
#if NETFRAMEWORK
    private const bool CallsModifiedGenerics = false;
#else
    private const bool CallsModifiedGenerics = true;
#endif

    [Test]
    public void CompositionProxy([Values(typeof(Cell), typeof(FinalCell), typeof(ExplicitCell))] Type targetType, [Values] bool explicitImplementation)
    {
        CompositionProxyTypeBuilder builder = new() { TargetType = targetType, ExplicitInterfaceImplementation = explicitImplementation };

        AssertReturnsReferences((ICell) Activator.CreateInstance(builder.BuildProxyType()),
            callsPeek: CallsModifiedGenerics, callsItem: CallsModifiedGenerics);
    }

    [Test]
    public void InheritanceProxy([Values(typeof(Cell), typeof(FinalCell))] Type targetType)
    {
        InheritanceProxyTypeBuilder builder = new() { TargetType = targetType };

        // The compiler implements a non-virtual method with an in parameter by a private method, which an
        // inheritance proxy can't call: the same as for every explicit implementation of an interface.
        AssertReturnsReferences((ICell) Activator.CreateInstance(builder.BuildProxyType()), targetType == typeof(Cell),
            callsPeek: targetType == typeof(Cell) || CallsModifiedGenerics);
    }

    [Test]
    public void ConfigurationClass()
    {
        Type type = new ConfigurationClassEnhancer(new DefaultListableObjectFactory()).Enhance(typeof(Cell));

        AssertReturnsReferences((ICell) Activator.CreateInstance(type));
    }

    [Test]
    public void AGenericBaseClass([Values] bool configurationClass)
    {
        Type type = configurationClass
            ? new ConfigurationClassEnhancer(new DefaultListableObjectFactory()).Enhance(typeof(NumberShelf))
            : new InheritanceProxyTypeBuilder { TargetType = typeof(NumberShelf) }.BuildProxyType();
        NumberShelf proxy = (NumberShelf) Activator.CreateInstance(type);
        int[] numbers = [1];

        ref readonly int item = ref proxy.Item(numbers);
        ref readonly int peeked = ref proxy.Peek(numbers);
        numbers[0] = 3;

        Assert.That(item, Is.EqualTo(3));
        Assert.That(peeked, Is.EqualTo(3));
    }

    private static void AssertReturnsReferences(ICell proxy, bool withInParameter = true,
        bool callsPeek = true, bool callsItem = true)
    {
        ref int value = ref proxy.Value();
        value = 5;
        Assert.That(proxy.Read(), Is.EqualTo(5));
        Assert.That(proxy.Price, Is.EqualTo(5));

        if (withInParameter)
        {
            ref readonly int fixedValue = ref proxy.Fixed(0);
            value = 6;
            Assert.That(fixedValue, Is.EqualTo(6));
        }

        ref string name = ref proxy.Name;
        name = "other";
        Assert.That(proxy.Name, Is.EqualTo("other"));

        int[] numbers = [1];
        proxy.First(numbers) = 2;
        Assert.That(numbers[0], Is.EqualTo(2));

        proxy[0] = 7;
        Assert.That(proxy.Read(), Is.EqualTo(7));

        if (callsPeek)
        {
            ref readonly int peeked = ref proxy.Peek(numbers);
            numbers[0] = 3;
            Assert.That(peeked, Is.EqualTo(3));
        }
        else
        {
            Assert.That(() => { proxy.Peek(numbers); }, Throws.TypeOf<MissingMethodException>());
        }

        if (callsItem)
        {
            Assert.That(proxy.Item(), Is.EqualTo("none"));
        }
        else
        {
            Assert.That(() => { proxy.Item(); }, Throws.TypeOf<MissingMethodException>());
        }
    }
}
