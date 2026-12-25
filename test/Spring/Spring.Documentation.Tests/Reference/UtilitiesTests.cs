using NUnit.Framework;
using Spring.Pool;
using Spring.Pool.Support;
using Spring.Threading;
using Spring.Util;

namespace Shop.Utilities
{
    public class Scanner
    {
        public bool Broken { get; set; }

        public bool Closed { get; set; }
    }

    #region utilities-pool
    public class ScannerFactory : IPoolableObjectFactory
    {
        public object MakeObject() => new Scanner();

        public void ActivateObject(object obj) { }

        // An object that isn't valid is replaced by a new one. The pool doesn't destroy it, so do it here.
        public bool ValidateObject(object obj)
        {
            if (!((Scanner) obj).Broken)
            {
                return true;
            }

            DestroyObject(obj);
            return false;
        }

        public void PassivateObject(object obj) { }

        public void DestroyObject(object obj) => ((Scanner) obj).Closed = true;
    }
    #endregion
}

namespace Shop.Tests
{
    using Shop.Utilities;

    public class UtilitiesTests
    {
        [Test]
        public void PathMatching()
        {
            #region utilities-path-matcher
            var matches = PathMatcher.Match("orders/**/*.xml", "orders/2026/03/1001.xml"); // true
            #endregion

            Assert.That(matches);
        }

        [TestCase("orders/*.xml", "orders/1.xml", true)]
        [TestCase("orders/*.xml", @"orders\1.xml", true)]
        [TestCase("orders/*.xml", "orders/2026/1.xml", false)]
        [TestCase("orders/**/*.xml", "orders/1.xml", true)]
        [TestCase("orders/?.xml", "orders/1.xml", true)]
        [TestCase("orders/?.xml", "orders/12.xml", false)]
        [TestCase("orders/*.xml", "Orders/1.xml", false)]
        [TestCase("orders/*.xml", "archive/orders/1.xml", true)]
        [TestCase("orders/*.xml", "myorders2.xml", true)]
        [TestCase("a.xml", "data.xml", true)]
        [TestCase("*", "a/b/c.txt", true)]
        [TestCase("a?c", "a.c", false)]
        [TestCase("report(1).xml", "report(1).xml", false)]
        public void Patterns(string pattern, string path, bool matches) =>
            Assert.That(PathMatcher.Match(pattern, path), Is.EqualTo(matches));

        [Test]
        public void IgnoreCase() => Assert.That(PathMatcher.Match("orders/*.xml", "Orders/1.XML", true));

        [Test]
        public void ValuesOfTheThread()
        {
            #region utilities-thread-context
            LogicalThreadContext.SetData("shop.user", "Ada");
            var user = (string) LogicalThreadContext.GetData("shop.user");
            LogicalThreadContext.FreeNamedDataSlot("shop.user");
            #endregion

            Assert.That(user, Is.EqualTo("Ada"));
            Assert.That(LogicalThreadContext.GetData("shop.user"), Is.Null);
        }

        [Test]
        public void OtherThreadsDoNotSeeThem()
        {
            LogicalThreadContext.SetData("shop.user", "Ada");
            object seen = "nothing yet";
            var thread = new Thread(() => seen = LogicalThreadContext.GetData("shop.user"));
            thread.Start();
            thread.Join();
            LogicalThreadContext.FreeNamedDataSlot("shop.user");

            Assert.That(seen, Is.Null);
        }

        [Test]
        public void Pool()
        {
            #region utilities-pool-use
            var pool = new SimplePool(new ScannerFactory(), 3);

            var scanner = (Scanner) pool.BorrowObject();
            try
            {
                // Use the scanner.
            }
            finally
            {
                pool.ReturnObject(scanner);
            }
            #endregion

            Assert.That(pool.NumIdle, Is.EqualTo(3));
            Assert.That(pool.NumActive, Is.Zero);
            Assert.That(pool.BorrowObject(), Is.SameAs(scanner));
            pool.ReturnObject(scanner);

            scanner.Broken = true;
            var other = (Scanner) pool.BorrowObject();
            Assert.That(other, Is.Not.SameAs(scanner));
            Assert.That(scanner.Closed);

            pool.Close();
            Assert.That(other.Closed);
            Assert.That(() => pool.BorrowObject(), Throws.TypeOf<PoolException>());
        }

        [Test]
        public void AnEmptyPoolWaits()
        {
            var pool = new SimplePool(new ScannerFactory(), 1);
            var scanner = pool.BorrowObject();

            var second = Task.Run(() => pool.BorrowObject());
            Assert.That(second.Wait(200), Is.False);

            pool.ReturnObject(scanner);
            Assert.That(second.Wait(10_000));
            Assert.That(second.Result, Is.SameAs(scanner));
        }

        private class FailingFactory : IPoolableObjectFactory
        {
            public bool Fail { get; set; }

            public object MakeObject() => Fail ? throw new InvalidOperationException("no scanner") : new Scanner();

            public void ActivateObject(object obj) { }

            public bool ValidateObject(object obj) => false;

            public void PassivateObject(object obj) { }

            public void DestroyObject(object obj) { }
        }

        [Test]
        public void AFailureTakesAPlaceOfThePool()
        {
            var factory = new FailingFactory();
            var pool = new SimplePool(factory, 1);

            factory.Fail = true;
            Assert.That(() => pool.BorrowObject(), Throws.InvalidOperationException);

            factory.Fail = false;
            var waiting = new Thread(() =>
            {
                try
                {
                    pool.BorrowObject();
                }
                catch (ThreadInterruptedException)
                {
                    // The end of the test.
                }
            });
            waiting.Start();
            Assert.That(waiting.Join(200), Is.False, "nothing is borrowed, but the only place is gone");

            waiting.Interrupt();
            waiting.Join();
        }
    }
}
