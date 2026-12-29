using System.Reflection;
using NUnit.Framework;
using Spring.Pool.Support;

namespace Spring.Pool;

/// <summary>
/// What a <see cref="SimplePool"/> does when its factory fails or rejects an object.
/// </summary>
[TestFixture]
public sealed class SimplePoolFailureTests
{
    [Test]
    public void KeepsThePlaceWhenMakeObjectThrows()
    {
        var factory = new Factory();
        var pool = new SimplePool(factory, 1);
        factory.Valid = o => false;
        factory.MakeFails = true;

        Assert.That(() => pool.BorrowObject(), Throws.InvalidOperationException.With.Message.EqualTo("make"));

        factory.MakeFails = false;
        Assert.That(Borrow(pool), Is.Not.Null);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DestroysTheObjectsItMadeWhenItCannotMakeThemAll(bool destroyFails)
    {
        var factory = new Factory { DestroyFails = destroyFails, Limit = 2 };

        Assert.That(() => new SimplePool(factory, 3), Throws.InvalidOperationException.With.Message.EqualTo("make"));

        Assert.That(factory.Made, Has.Count.EqualTo(2));
        Assert.That(factory.Destroyed, Is.EquivalentTo(factory.Made));
    }

    [Test]
    public void DestroysARejectedObjectOnce()
    {
        var factory = new Factory();
        var pool = new SimplePool(factory, 1);
        var first = factory.Made[0];
        factory.Valid = o => o != first;

        var borrowed = Borrow(pool);

        Assert.That(borrowed, Is.Not.SameAs(first));
        Assert.That(factory.Destroyed, Is.EqualTo(new[] { first }));
        Assert.That(pool.NumActive, Is.EqualTo(1));
        Assert.That(pool.NumIdle, Is.Zero);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void DestroysAnObjectThatCannotBeChecked(bool activationFails)
    {
        var factory = new Factory();
        var pool = new SimplePool(factory, 1);
        var first = factory.Made[0];
        Action<object> fail = o => throw new InvalidOperationException("check");
        if (activationFails)
        {
            factory.Activate = fail;
        }
        else
        {
            factory.Valid = o => throw new InvalidOperationException("check");
        }

        Assert.That(() => pool.BorrowObject(), Throws.InvalidOperationException.With.Message.EqualTo("check"));

        Assert.That(factory.Destroyed, Is.EqualTo(new[] { first }));
        Assert.That(pool.NumActive, Is.Zero);
        Assert.That(pool.NumIdle, Is.Zero);
        Assert.That(Borrow(pool), Is.Not.SameAs(first));
    }

    [Test]
    public void ReplacesARejectedObjectAlsoWhenItCannotBeDestroyed()
    {
        var factory = new Factory { DestroyFails = true };
        var pool = new SimplePool(factory, 1);
        var first = factory.Made[0];
        factory.Valid = o => o != first;

        Assert.That(Borrow(pool), Is.Not.SameAs(first));
        Assert.That(factory.Destroyed, Is.EqualTo(new[] { first }));
    }

    [Test]
    public void ReportsTheFirstErrorWhenTheObjectCannotBeDestroyedEither()
    {
        var factory = new Factory { DestroyFails = true };
        var pool = new SimplePool(factory, 1);
        factory.Activate = o => throw new InvalidOperationException("activate");

        Assert.That(() => pool.BorrowObject(), Throws.InvalidOperationException.With.Message.EqualTo("activate"));

        Assert.That(Borrow(pool), Is.Not.Null);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DestroysAnObjectThatCannotBeReturned(bool destroyFails)
    {
        var factory = new Factory { DestroyFails = destroyFails };
        var pool = new SimplePool(factory, 1);
        var borrowed = Borrow(pool);
        factory.Passivate = o => throw new InvalidOperationException("passivate");

        Assert.That(() => pool.ReturnObject(borrowed), Throws.InvalidOperationException.With.Message.EqualTo("passivate"));

        Assert.That(factory.Destroyed, Is.EqualTo(new[] { borrowed }));
        Assert.That(pool.NumActive, Is.Zero);
        Assert.That(pool.NumIdle, Is.Zero);
        Assert.That(FreePlaces(pool), Is.EqualTo(1));
        Assert.That(Borrow(pool), Is.Not.SameAs(borrowed));
    }

    [Test]
    public void AClosedPoolKeepsRefusingToLend()
    {
        var pool = new SimplePool(new Factory(), 1);
        pool.Close();

        Assert.That(() => Borrow(pool), Throws.TypeOf<PoolException>());
        Assert.That(() => Borrow(pool), Throws.TypeOf<PoolException>());
    }

    private static long FreePlaces(SimplePool pool) =>
        ((Spring.Threading.Semaphore) typeof(SimplePool).GetField("available", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pool)!).Permits;

    // BorrowObject waits without limit when the pool has lost a place
    private static object Borrow(SimplePool pool)
    {
        var borrowing = Task.Run(() => pool.BorrowObject());
        Assert.That(Task.WaitAny([borrowing], TimeSpan.FromSeconds(10)), Is.Zero, "the pool has no place left");
        return borrowing.GetAwaiter().GetResult();
    }

    private sealed class Factory : IPoolableObjectFactory
    {
        public List<object> Made { get; } = [];

        public List<object> Destroyed { get; } = [];

        public bool MakeFails { get; set; }

        public bool DestroyFails { get; set; }

        public int Limit { get; set; } = int.MaxValue;

        public Action<object> Activate { get; set; } = o => { };

        public Func<object, bool> Valid { get; set; } = o => true;

        public Action<object> Passivate { get; set; } = o => { };

        public object MakeObject()
        {
            if (MakeFails || Made.Count >= Limit)
            {
                throw new InvalidOperationException("make");
            }

            var made = new object();
            Made.Add(made);
            return made;
        }

        public void DestroyObject(object obj)
        {
            Destroyed.Add(obj);
            if (DestroyFails)
            {
                throw new NotSupportedException("destroy");
            }
        }

        public bool ValidateObject(object obj) => Valid(obj);

        public void ActivateObject(object obj) => Activate(obj);

        public void PassivateObject(object obj) => Passivate(obj);

    }
}
