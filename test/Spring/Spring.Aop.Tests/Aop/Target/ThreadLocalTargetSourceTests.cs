/*
 * Copyright 2002-2010 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System.Reflection;
using System.Collections;
using System.Collections.Concurrent;
using FakeItEasy;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Spring.Objects;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Xml;

namespace Spring.Aop.Target;

/// <author>Rod Johnson</author>
/// <author>Federico Spinazzi</author>
[TestFixture]
public class ThreadLocalTargetSourceTests
{
    /// <summary>Initial count value set in Object factory XML </summary>
    private const int INITIAL_COUNT = 10;

    private XmlObjectFactory ObjectFactory;

    private ILog log;

    [SetUp]
    public void SetUp()
    {
        this.ObjectFactory = new XmlObjectFactory(
            new ReadOnlyXmlTestResource("threadLocalTests.xml", GetType()));
        log = LogManager.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
    }

    /// <summary> We must simulate container shutdown, which should clear threads.</summary>
    [TearDown]
    public void TearDown()
    {
        this.ObjectFactory.Dispose();
    }

    /// <summary> Check we can use two different ThreadLocalTargetSources
    /// managing objects of different types without them interfering
    /// with one another.
    /// </summary>
    [Test]
    public virtual void UseDifferentManagedInstancesInSameThread()
    {
        ISideEffectObject apartment = (ISideEffectObject) ObjectFactory.GetObject("apartment");
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT));
        apartment.doWork();
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT + 1));

        ITestObject test = (ITestObject) ObjectFactory.GetObject("threadLocal2");
        Assert.That(test.Name, Is.EqualTo("Rod"));
        Assert.That(test.Spouse.Name, Is.EqualTo("Kerry"));
    }

    [Test]
    public virtual void ReuseInSameThread()
    {
        ISideEffectObject apartment = (ISideEffectObject) ObjectFactory.GetObject("apartment");
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT));
        apartment.doWork();
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT + 1));

        apartment = (ISideEffectObject) ObjectFactory.GetObject("apartment");
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT + 1));
    }

    /// <summary> Relies on introduction
    ///
    /// </summary>
    [Test]
    public virtual void CanGetStatsViaMixinIfThereIsAnInterceptorTakingCareOfThem()
    {
        IThreadLocalTargetSourceStats stats = (IThreadLocalTargetSourceStats) ObjectFactory.GetObject("apartment");
        Assert.That(stats.Invocations, Is.EqualTo(0));
        ISideEffectObject apartment = (ISideEffectObject) ObjectFactory.GetObject("apartment");
        apartment.doWork();
        Assert.That(stats.Invocations, Is.EqualTo(1));
        Assert.That(stats.Hits, Is.EqualTo(0));
        apartment.doWork();
        Assert.That(stats.Invocations, Is.EqualTo(2));
        Assert.That(stats.Hits, Is.EqualTo(1));
        // Only one thread so only one object can have been bound
        Assert.That(stats.Objects, Is.EqualTo(1));
    }

    public class Runner
    {
        private ILog log = LogManager.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);
        private ThreadLocalTargetSourceTests factory;
        public ISideEffectObject mine;

        public Runner(ThreadLocalTargetSourceTests enclosingInstance)
        {
            this.factory = enclosingInstance;
        }

        public virtual void Run()
        {
            log.LogDebug("getting object");
            this.mine = (ISideEffectObject) factory.ObjectFactory.GetObject("apartment");
            log.LogDebug("got object; hash code: {HashCode}", this.mine.GetHashCode());
            Assert.That(mine.Count, Is.EqualTo(ThreadLocalTargetSourceTests.INITIAL_COUNT));
            mine.doWork();
            Assert.That(mine.Count, Is.EqualTo(ThreadLocalTargetSourceTests.INITIAL_COUNT + 1));
        }
    }

    [Test]
    public virtual void NewThreadHasOwnInstance()
    {
        ISideEffectObject apartment = (ISideEffectObject) ObjectFactory.GetObject("apartment");
        log.LogDebug("got object; hash code: {HashCode}", apartment.GetHashCode());
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT));
        apartment.doWork();
        apartment.doWork();
        apartment.doWork();
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT + 3));

        Runner r = new Runner(this);
        Thread t = new Thread(new ThreadStart(r.Run));
        t.Start();
        t.Join();

        Assert.That(r, Is.Not.Null);

        // Check it didn't affect the other thread's copy
        Assert.That(apartment.Count, Is.EqualTo(INITIAL_COUNT + 3));

        // When we use other thread's copy in this thread
        // it should behave like ours
        Assert.That(r.mine.Count, Is.EqualTo(INITIAL_COUNT + 3));

        // Bound to two threads
        Assert.That(((IThreadLocalTargetSourceStats) apartment).Objects, Is.EqualTo(2));
    }

    private static bool multiThreadedTestFailed = false;

    [Test]
    public virtual void MultiThreadedTest()
    {
        multiThreadedTestFailed = false;

        this.ObjectFactory = new XmlObjectFactory(
            new ReadOnlyXmlTestResource("threadLocalTests.xml", GetType()));
        log = LogManager.GetLogger(MethodBase.GetCurrentMethod().DeclaringType);

        // Initialize property.
        IMultiThreadInterface mtObject = (IMultiThreadInterface) ObjectFactory.GetObject("mtTest");

        // Start threads.
        ArrayList threads = new ArrayList();
        for (int i = 0; i < 100; i++)
        {
            Thread thread = new Thread(new ParameterizedThreadStart(CheckName));
            threads.Add(thread);
            thread.Start(mtObject);
        }

        // Wait for threads to end.
        foreach (Thread thread in threads)
        {
            thread.Join();
        }

        Assert.That(multiThreadedTestFailed, Is.False);
    }

    private void CheckName(object mtObject)
    {
        string name = ((IMultiThreadInterface) mtObject).GenerateAndSetName(100);

        // Returned name should be equal to property.
        if (!name.Equals(((IMultiThreadInterface) mtObject).Name))
        {
            multiThreadedTestFailed = true;
        }
        //Console.WriteLine(String.Format("Expected: {0}; Actual: {1}",
        //    name, ((IMultiThreadInterface)mtObject).Name));
    }

    private sealed class Tracked(bool alike = false) : IDisposable
    {
        private int _disposals;

        public int Disposals => _disposals;

        public void Dispose() => Interlocked.Increment(ref _disposals);

        public override bool Equals(object obj) => alike ? obj is Tracked : ReferenceEquals(this, obj);

        public override int GetHashCode() => alike ? 0 : base.GetHashCode();
    }

    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(60);

    private static ThreadLocalTargetSource SourceOf(Func<object> create)
    {
        IObjectFactory objects = A.Fake<IObjectFactory>();
        A.CallTo(() => objects.IsPrototype("target")).Returns(true);
        A.CallTo(() => objects.GetObject("target")).ReturnsLazily(create);
        return new ThreadLocalTargetSource { TargetObjectName = "target", ObjectFactory = objects };
    }

    private static Task OnAThreadOfItsOwn(Action action) =>
        Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    [Test]
    public void KeepsAndCountsWhatThreadsDoAtTheSameTime()
    {
        const int threads = 8;
        const int calls = 10_000;

        // the threads have to collide, which doesn't happen in every round
        for (int round = 0; round < 50; round++)
        {
            var created = new ConcurrentQueue<Tracked>();
            using var creation = new Barrier(threads);
            ThreadLocalTargetSource source = SourceOf(() =>
            {
                var target = new Tracked();
                created.Enqueue(target);
                creation.SignalAndWait(s_patience);
                return target;
            });

            Task[] callers = Enumerable.Range(0, threads).Select(_ => OnAThreadOfItsOwn(() =>
            {
                for (int i = 0; i < calls; i++)
                {
                    source.GetTarget();
                }
            })).ToArray();

            Assert.That(Task.WaitAll(callers, s_patience), Is.True);
            Assert.That(source.Objects, Is.EqualTo(threads));
            Assert.That(source.Invocations, Is.EqualTo(threads * calls));
            Assert.That(source.Hits, Is.EqualTo(threads * (calls - 1)));

            source.Dispose();
            Assert.That(created.Select(target => target.Disposals), Is.All.EqualTo(1));
        }
    }

    [Test]
    public void DisposesTargetsThatAreEqualToEachOther()
    {
        var created = new ConcurrentQueue<Tracked>();
        ThreadLocalTargetSource source = SourceOf(() =>
        {
            var target = new Tracked(alike: true);
            created.Enqueue(target);
            return target;
        });

        source.GetTarget();
        Assert.That(OnAThreadOfItsOwn(() => source.GetTarget()).Wait(s_patience), Is.True);
        Assert.That(source.Objects, Is.EqualTo(2));

        source.Dispose();
        Assert.That(created.Select(target => target.Disposals), Is.EqualTo(new[] { 1, 1 }));
    }

    [Test]
    public void DisposesATargetThatIsCreatedWhileItIsDisposed()
    {
        using var creating = new ManualResetEventSlim();
        using var disposed = new ManualResetEventSlim();
        var target = new Tracked();
        ThreadLocalTargetSource source = SourceOf(() =>
        {
            creating.Set();
            disposed.Wait(s_patience);
            return target;
        });

        Task first = OnAThreadOfItsOwn(() => source.GetTarget());
        Assert.That(creating.Wait(s_patience), Is.True);
        source.Dispose();
        disposed.Set();

        Assert.That(() => first.GetAwaiter().GetResult(), Throws.TypeOf<ObjectDisposedException>());
        Assert.That(target.Disposals, Is.EqualTo(1));
        Assert.That(() => source.GetTarget(), Throws.TypeOf<ObjectDisposedException>());
    }

    public interface IMultiThreadInterface
    {
        string Name { get; }
        string GenerateAndSetName(int sleep);
    }

    public class MultiThreadClass : IMultiThreadInterface
    {
        private string _name;

        public string Name
        {
            get { return _name; }
        }

        public string GenerateAndSetName(int sleep)
        {
            string generated = "Thread_" + Thread.CurrentThread.ManagedThreadId;
            _name = generated;

            Thread.Sleep(sleep);
            return generated;
        }
    }
}
