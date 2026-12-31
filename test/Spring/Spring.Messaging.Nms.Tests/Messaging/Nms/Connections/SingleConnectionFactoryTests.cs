/*
 * Copyright © 2002-2011 the original author or authors.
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

using Apache.NMS;
using FakeItEasy;
using NUnit.Framework;
using Spring.Messaging.Nms.Core;

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// This class contains tests for the SingleConnectionFactory
/// </summary>
/// <author>Mark Pollack</author>
[TestFixture]
public class SingleConnectionFactoryTests
{
    // What can hang runs on a thread pool thread, which doesn't keep the test run alive, and what hangs is not disposed.
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    [Test]
    public void UsingConnection()
    {
        IConnection connection = A.Fake<IConnection>();

        SingleConnectionFactory scf = new SingleConnectionFactory(connection);
        IConnection con1 = scf.CreateConnection();
        con1.Start();
        con1.PurgeTempDestinations();
        con1.Stop(); // should be ignored
        con1.Close(); // should be ignored
        IConnection con2 = scf.CreateConnection();
        con2.Start();
        con1.PurgeTempDestinations();
        con2.Stop(); // should be ignored
        con2.Close(); // should be ignored.
        scf.Dispose();

        A.CallTo(() => connection.Start()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.PurgeTempDestinations()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void DisposingTheSharedConnectionLeavesItOpen()
    {
        IConnection connection = A.Fake<IConnection>();
        SingleConnectionFactory scf = new SingleConnectionFactory(connection);

        using (scf.CreateConnection())
        {
        }

        A.CallTo(() => connection.Dispose()).MustNotHaveHappened();
        A.CallTo(() => connection.Close()).MustNotHaveHappened();
        scf.Dispose();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void UsingConnectionFactory()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection).Once();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        IConnection con1 = scf.CreateConnection();
        con1.Start();
        con1.Close(); // should be ignored
        IConnection con2 = scf.CreateConnection();
        con2.Start();
        con2.Close(); //should be ignored
        scf.Dispose(); //should trigger actual close

        A.CallTo(() => connection.Start()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void UsingConnectionFactoryAndClientId()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection).Once();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.ClientId = "MyId";
        IConnection con1 = scf.CreateConnection();
        con1.Start();
        con1.Close(); // should be ignored
        IConnection con2 = scf.CreateConnection();
        con2.Start();
        con2.Close(); // should be ignored
        scf.Dispose(); // should trigger actual close

        A.CallToSet(() => connection.ClientId).WhenArgumentsMatch(x => x.Get<string>(0) == "MyId").MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Start()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void UsingConnectionFactoryAndExceptionListener()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();

        IExceptionListener listener = new ChainedExceptionListener();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection).Once();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.ExceptionListener = listener;
        IConnection con1 = scf.CreateConnection();

        //can't look at invocation list on event ...grrr.

        con1.Start();
        con1.Stop(); // should be ignored
        con1.Close(); // should be ignored
        IConnection con2 = scf.CreateConnection();
        con2.Start();
        con2.Stop();
        con2.Close();
        scf.Dispose();

        // TODO
        //connection.ExceptionListener += listener.OnException;
        // LastCall.On(connection).IgnoreArguments();

        A.CallTo(() => connection.Start()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void UsingConnectionFactoryAndReconnectOnException()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        TestConnection con = new TestConnection();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(con).Twice();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.ReconnectOnException = true;
        IConnection con1 = scf.CreateConnection();

        con1.Start();
        con.FireExcpetionEvent(new NMSException(""));
        IConnection con2 = scf.CreateConnection();
        con2.Start();
        scf.Dispose();

        Assert.That(con.StartCount, Is.EqualTo(2));
        Assert.That(con.CloseCount, Is.EqualTo(2));
    }

    [Test]
    public void UsingConnectionFactoryAndExceptionListenerAndReconnectOnException()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        TestConnection con = new TestConnection();
        TestExceptionListener listener = new TestExceptionListener();

        A.CallTo(() => connectionFactory.CreateConnection()).Returns(con).Twice();

        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.ExceptionListener = listener;
        scf.ReconnectOnException = true;
        IConnection con1 = scf.CreateConnection();
        //Assert.AreSame(listener, );
        con1.Start();
        con.FireExcpetionEvent(new NMSException(""));
        IConnection con2 = scf.CreateConnection();
        con2.Start();
        scf.Dispose();

        Assert.That(con.StartCount, Is.EqualTo(2));
        Assert.That(con.CloseCount, Is.EqualTo(2));
        Assert.That(listener.Count, Is.EqualTo(1));
    }

    [Test]
    public void InitConnectionReturns()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);

        Assert.That(Task.Run(() => scf.InitConnectionAsync()).Wait(s_timeout), Is.True, "InitConnectionAsync() hangs");
    }

    [Test]
    public void AConnectionCanBeAskedForWhileTheOldOneCloses([Values] bool init)
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection first = A.Fake<IConnection>();
        IConnection second = A.Fake<IConnection>();
        A.CallTo(() => connectionFactory.CreateConnection()).ReturnsNextFromSequence(first, second);
        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.CreateConnection();
        bool answered = false;
        // As with ActiveMQ, Close() waits for a message handler, and that one asks for a connection.
        A.CallTo(() => first.Close()).Invokes(() => answered = Task.Run(() => scf.CreateConnection()).Wait(s_timeout));

        Task closing = Task.Run(() => init ? scf.InitConnectionAsync() : Task.Run(scf.ResetConnection));

        Assert.That(closing.Wait(s_timeout + s_timeout), Is.True, "hangs");
        Assert.That(answered, Is.True, "Close() and the handler wait for each other");
        scf.CreateConnection();
        A.CallTo(() => connectionFactory.CreateConnection()).MustHaveHappenedTwiceExactly();
    }

    [Test]
    public void DisposeClosesTheConnectionThatAHandlerAskedForMeanwhile()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection first = A.Fake<IConnection>();
        IConnection second = A.Fake<IConnection>();
        A.CallTo(() => connectionFactory.CreateConnection()).ReturnsNextFromSequence(first, second);
        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.CreateConnection();
        bool answered = false;
        A.CallTo(() => first.Close()).Invokes(() => answered = Task.Run(() => scf.CreateConnection()).Wait(s_timeout));

        Assert.That(Task.Run(scf.Dispose).Wait(s_timeout + s_timeout), Is.True, "Dispose() hangs");

        Assert.That(answered, Is.True, "Close() and the handler wait for each other");
        A.CallTo(() => second.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void DisposeClosesAConnectionThatIsStillBeingCreated()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection first = A.Fake<IConnection>();
        IConnection second = A.Fake<IConnection>();
        using ManualResetEventSlim creating = new ManualResetEventSlim();
        using ManualResetEventSlim create = new ManualResetEventSlim();
        int connections = 0;
        A.CallTo(() => connectionFactory.CreateConnection()).ReturnsLazily(() =>
        {
            if (++connections == 1)
            {
                return first;
            }

            creating.Set();
            create.Wait(s_timeout);
            return second;
        });
        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory);
        scf.CreateConnection();
        Task asking = null;
        // A message handler asks while the first one closes, and its connection takes a while.
        A.CallTo(() => first.Close()).Invokes(() =>
        {
            asking = Task.Run(() => scf.CreateConnection());
            creating.Wait(s_timeout);
        });

        Task disposing = Task.Run(scf.Dispose);
        try
        {
            Assert.That(creating.Wait(s_timeout), Is.True);
            disposing.Wait(TimeSpan.FromMilliseconds(500));
        }
        finally
        {
            create.Set();
        }

        Assert.That(disposing.Wait(s_timeout), Is.True, "Dispose() hangs");
        Assert.That(asking.Wait(s_timeout), Is.True, "CreateConnection() hangs");
        A.CallTo(() => second.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void ALateErrorOfAClosedConnectionLeavesTheNewOne()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection first = A.Fake<IConnection>();
        IConnection second = A.Fake<IConnection>();
        A.CallTo(() => connectionFactory.CreateConnection()).ReturnsNextFromSequence(first, second);
        SingleConnectionFactory scf = new SingleConnectionFactory(connectionFactory) { ReconnectOnException = true };
        scf.CreateConnection();
        first.ExceptionListener += Raise.FreeForm<ExceptionListener>.With(new NMSException("1"));
        scf.CreateConnection();

        first.ExceptionListener += Raise.FreeForm<ExceptionListener>.With(new NMSException("2"));

        A.CallTo(() => first.Close()).MustHaveHappenedOnceExactly();
        A.CallTo(() => second.Close()).MustNotHaveHappened();
    }

    [Test]
    public void AnErrorOfTheConnectionCallsTheResetOfASubclass()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection);
        CountingConnectionFactory scf = new CountingConnectionFactory(connectionFactory) { ReconnectOnException = true };
        scf.CreateConnection();

        connection.ExceptionListener += Raise.FreeForm<ExceptionListener>.With(new NMSException("1"));

        Assert.That(scf.Resets, Is.EqualTo(1));
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void CachingConnectionFactory()
    {
        IConnectionFactory connectionFactory = A.Fake<IConnectionFactory>();
        IConnection connection = A.Fake<IConnection>();
        ISession txSession = A.Fake<ISession>();
        ISession nonTxSession = A.Fake<ISession>();
        A.CallTo(() => connectionFactory.CreateConnection()).Returns(connection).Once();
        A.CallTo(() => connectionFactory.CreateConnectionAsync()).Returns(connection).Once();

        A.CallTo(() => connection.CreateSession(AcknowledgementMode.Transactional)).Returns(txSession).Once();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.Transactional)).Returns(txSession).Once();

        A.CallTo(() => txSession.Transacted).Returns(true).Twice();

        A.CallTo(() => connection.CreateSession(AcknowledgementMode.ClientAcknowledge)).Returns(nonTxSession).Once();
        A.CallTo(() => connection.CreateSessionAsync(AcknowledgementMode.ClientAcknowledge)).Returns(nonTxSession).Once();

        CachingConnectionFactory scf = new CachingConnectionFactory(connectionFactory);
        scf.ReconnectOnException = false;

        IConnection con1 = scf.CreateConnection();
        ISession session1 = con1.CreateSession(AcknowledgementMode.Transactional);
        bool b = session1.Transacted;
        session1.Close(); // should be ignored
        session1 = con1.CreateSession(AcknowledgementMode.ClientAcknowledge);
        session1.Close(); // should be ignored
        con1.Start();
        con1.Close(); // should be ignored
        IConnection con2 = scf.CreateConnection();
        ISession session2 = con2.CreateSession(AcknowledgementMode.ClientAcknowledge);
        session2.Close(); // should be ignored
        session2 = con2.CreateSession(AcknowledgementMode.Transactional);
        session2.Commit();
        session2.Close(); // should be ignored
        con2.Start();
        con2.Close();
        scf.Dispose();

        A.CallTo(() => txSession.RollbackAsync()).MustHaveHappenedOnceExactly();
        A.CallTo(() => txSession.Commit()).MustHaveHappenedOnceExactly();
        A.CallTo(() => txSession.CloseAsync()).MustHaveHappenedOnceExactly();

        A.CallTo(() => nonTxSession.CloseAsync()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Start()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => connection.Stop()).MustHaveHappenedOnceExactly();
        A.CallTo(() => connection.Close()).MustHaveHappenedOnceExactly();
    }

    private sealed class CountingConnectionFactory : SingleConnectionFactory
    {
        public CountingConnectionFactory(IConnectionFactory targetConnectionFactory) : base(targetConnectionFactory)
        {
        }

        public int Resets { get; private set; }

        public override void ResetConnection()
        {
            Resets++;
            base.ResetConnection();
        }
    }
}
