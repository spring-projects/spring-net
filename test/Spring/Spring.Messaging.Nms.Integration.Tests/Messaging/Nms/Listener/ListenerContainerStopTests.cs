/*
 * Copyright 2002-2026 the original author or authors.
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

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using Apache.NMS;
using NUnit.Framework;
using Spring.IntegrationTests;
using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Core;
using Spring.Util;

namespace Spring.Messaging.Nms.Listener;

/// <summary>
/// What becomes of the messages when a listener container stops: none may get lost.
/// </summary>
[TestFixture]
public class ListenerContainerStopTests
{
    public enum Factory
    {
        Plain,
        Single,
        Caching
    }

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // How long to wait for a message that must not come.
    private static readonly TimeSpan s_silence = TimeSpan.FromMilliseconds(500);

    private readonly List<IDisposable> _disposables = new List<IDisposable>();
    private string _destination;

    // A client of its own, which sends and looks at what is left in the queue.
    private IConnection _client;
    private ISession _clientSession;

    [SetUp]
    public void SetUp()
    {
        _destination = "stop-" + Guid.NewGuid();
        _client = NewPlainFactory().CreateConnection();
        _client.Start();
        _clientSession = _client.CreateSession();
    }

    [TearDown]
    public void TearDown()
    {
        // One that hangs or fails doesn't keep the others from being disposed, and the run is told instead of waiting.
        List<string> failures = new List<string>();

        // The latest first: a container before the factory that it uses.
        for (int i = _disposables.Count - 1; i >= 0; i--)
        {
            Task disposing = Task.Run(_disposables[i].Dispose);
            if (Task.WaitAny(new[] { disposing }, s_timeout) < 0)
            {
                failures.Add($"Dispose() of {_disposables[i].GetType().Name} hangs");
            }
            else if (disposing.IsFaulted)
            {
                failures.Add($"Dispose() of {_disposables[i].GetType().Name} failed: {disposing.Exception}");
            }
        }

        _disposables.Clear();
        _clientSession.Dispose();
        _client.Dispose();
        Assert.That(failures, Is.Empty);
    }

    [Test]
    public void MessagesWaitUntilTheNextStart(
        [Values] Factory factory,
        [Values(AcknowledgementMode.AutoAcknowledge, AcknowledgementMode.ClientAcknowledge, AcknowledgementMode.Transactional)] AcknowledgementMode mode)
    {
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, mode);
        Send("1");
        handler.Expect("1");

        for (int i = 2; i < 8; i += 2)
        {
            container.Stop();
            Send(i.ToString(), (i + 1).ToString());
            handler.ExpectNothing();

            container.Start();
            handler.Expect(i.ToString(), (i + 1).ToString());
        }

        Assert.That(handler.Redelivered, Is.Empty, "a message counted as a failed delivery");
    }

    [Test]
    public void OthersGetTheMessagesOfAStoppedContainer([Values] Factory factory, [Values] bool dispose)
    {
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler);
        Send("1");
        handler.Expect("1");

        if (dispose)
        {
            container.Dispose();
        }
        else
        {
            container.Stop();
        }

        Send("2");
        Assert.That(Receive(s_timeout), Is.EqualTo("2"));
        handler.ExpectNothing();
    }

    [Test]
    public void EachMessageIsHandledOnceWhenTheContainerStopsUnderLoad(
        [Values] Factory factory,
        [Values(AcknowledgementMode.AutoAcknowledge, AcknowledgementMode.ClientAcknowledge, AcknowledgementMode.Transactional)] AcknowledgementMode mode)
    {
        const int count = 150;
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, mode, configure: c => c.ConcurrentConsumers = 2);

        Task sending = Task.Run(() => Send(Enumerable.Range(0, count).Select(i => i.ToString()).ToArray()));
        List<string> handled = new List<string>();
        while (handled.Count < count)
        {
            Assert.That(handler.Handled.TryTake(out string text, s_timeout), Is.True, $"only {handled.Count} of {count} messages came");
            handled.Add(text);
            if (handled.Count % 25 == 0)
            {
                container.Stop();
                container.Start();
            }
        }

        Assert.That(sending.Wait(s_timeout), Is.True);
        Assert.That(handled, Is.Unique);
        handler.ExpectNothing();
    }

    [Test]
    public void StopWaitsForTheHandlerAndItsMessageIsAcknowledged(
        [Values] Factory factory,
        [Values(AcknowledgementMode.AutoAcknowledge, AcknowledgementMode.ClientAcknowledge, AcknowledgementMode.Transactional)] AcknowledgementMode mode,
        [Values] bool dispose)
    {
        string replies = _destination + "-replies";
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Handler handler = new Handler((_, session) =>
        {
            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
            using IMessageProducer producer = session.CreateProducer(session.GetQueue(replies));
            producer.Send(session.CreateTextMessage("done"));
        });
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, mode);
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task stopping = Task.Run(() =>
        {
            if (dispose)
            {
                container.Dispose();
            }
            else
            {
                container.Stop();
            }
        });
        Assert.That(stopping.Wait(s_silence), Is.False, "didn't wait for the handler");
        release.Set();
        Assert.That(stopping.Wait(s_timeout), Is.True);

        handler.Expect("1");
        Assert.That(Receive(s_timeout, replies), Is.EqualTo("done"));
        Assert.That(Receive(s_silence), Is.Null, "the message was delivered again");
    }

    [Test]
    public void AHandlerCanStopItsContainer(
        [Values] Factory factory,
        [Values(AcknowledgementMode.AutoAcknowledge, AcknowledgementMode.ClientAcknowledge, AcknowledgementMode.Transactional)] AcknowledgementMode mode,
        [Values] bool onAnotherThread)
    {
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((text, _) =>
        {
            if (text == "1")
            {
                if (onAnotherThread)
                {
                    Assert.That(Task.Run(container.Stop).Wait(s_timeout), Is.True, "Stop() waits for the handler that waits for it");
                }
                else
                {
                    container.Stop();
                }
            }
        });
        container = Listen(NewFactory(factory), handler, mode, configure: c => c.AutoStartup = false);
        container.Start();

        Send("1");
        handler.Expect("1");
        WaitForConsumers(0);
        Send("2");
        handler.ExpectNothing();

        container.Start();
        handler.Expect("2");
        handler.ExpectNothing();
        Assert.That(handler.Redelivered, Is.Empty);
    }

    [Test]
    public void AContainerCanStartAgainAfterAShutdownIfItsConnectionIsShared([Values] Factory factory)
    {
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, configure: c => c.AutoStartup = false);
        container.Start();
        Send("1");
        handler.Expect("1");
        container.Shutdown();

        if (factory == Factory.Plain)
        {
            // Its own connection is closed for good.
            Assert.That(() => container.Start(), Throws.InstanceOf<NMSException>());
            return;
        }

        container.Start();
        Send("2");
        handler.Expect("2");
    }

    [Test]
    public void AHandlerCanDisposeItsContainerAndTheConnection([Values] Factory factory)
    {
        IConnectionFactory connectionFactory = NewFactory(factory);
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) =>
        {
            container.Dispose();
            (connectionFactory as IDisposable)?.Dispose();
        });
        container = Listen(connectionFactory, handler, configure: c => c.AutoStartup = false);
        container.Start();

        Send("1");
        handler.Expect("1");
        WaitForConsumers(0);
        Send("2");
        Assert.That(Receive(s_timeout), Is.EqualTo("2"));
    }

    [Test]
    public void OthersOnTheSharedConnectionGoOn([Values(Factory.Single, Factory.Caching)] Factory factory)
    {
        IConnectionFactory connectionFactory = NewFactory(factory);
        string other = _destination + "-other";
        Handler handler = new Handler();
        Handler otherHandler = new Handler();
        SimpleMessageListenerContainer container = Listen(connectionFactory, handler);
        Listen(connectionFactory, otherHandler, configure: c => c.DestinationName = other);
        NmsTemplate template = new NmsTemplate(connectionFactory);

        template.ConvertAndSend(other, "1");
        otherHandler.Expect("1");
        container.Stop();
        template.ConvertAndSend(other, "2");
        otherHandler.Expect("2");
        container.Dispose();
        template.ConvertAndSend(other, "3");
        otherHandler.Expect("3");
    }

    [Test]
    public void ConsumersComeAndGoWithTheContainer([Values] Factory factory)
    {
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), new Handler(), configure: c =>
        {
            c.ConcurrentConsumers = 3;
            c.AutoStartup = false;
        });
        WaitForConsumers(0);

        for (int i = 0; i < 5; i++)
        {
            container.Start();
            WaitForConsumers(3);
            container.Start();
            container.Stop();
            WaitForConsumers(0);
            container.Stop();
        }

        container.Start();
        WaitForConsumers(3);
        container.Dispose();
        WaitForConsumers(0);
    }

    [Test]
    public void MessagesWaitForTheFirstStart([Values] Factory factory)
    {
        IConnectionFactory connectionFactory = NewFactory(factory);
        // Another user of the connection has started it.
        connectionFactory.CreateConnection().Start();
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(connectionFactory, handler, configure: c => c.AutoStartup = false);

        Send("1");
        handler.ExpectNothing();

        container.Start();
        handler.Expect("1");
    }

    [Test]
    public void AFailedMessageWaitsForTheNextStart([Values] Factory factory)
    {
        int calls = 0;
        Handler handler = new Handler((_, _) =>
        {
            if (Interlocked.Increment(ref calls) <= 2)
            {
                throw new InvalidOperationException("Try again");
            }
        });
        IConnectionFactory connectionFactory = NewFactory(factory, plain =>
        {
            // Holds from the second redelivery on. The first one follows at once.
            plain.RedeliveryPolicy.InitialRedeliveryDelay = 2000;
            plain.RedeliveryPolicy.MaximumRedeliveries = 3;
        });
        SimpleMessageListenerContainer container = Listen(connectionFactory, handler, AcknowledgementMode.Transactional);

        Send("1");
        Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref calls) == 2, s_timeout), Is.True);
        container.Stop();
        handler.ExpectNothing();

        container.Start();
        handler.Expect("1");
        Assert.That(calls, Is.EqualTo(3));
    }

    [Test]
    public void ADurableSubscriptionKeepsWhatIsSentMeanwhile([Values] Factory factory)
    {
        IConnectionFactory connectionFactory = NewFactory(factory);
        SingleConnectionFactory shared = connectionFactory as SingleConnectionFactory;
        if (shared != null)
        {
            shared.ClientId = _destination;
        }

        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(connectionFactory, handler, configure: c =>
        {
            c.PubSubDomain = true;
            c.SubscriptionDurable = true;
            c.SubscriptionName = "stop";
            if (shared == null)
            {
                c.ClientId = _destination;
            }
        });
        SendToTopic("1");
        handler.Expect("1");

        container.Stop();
        SendToTopic("2");
        handler.ExpectNothing();
        container.Start();
        handler.Expect("2");
    }

    // The consumer is the subscription, so it stays if stopping the connection is enough to silence it.
    [TestCase(Factory.Plain, true)]
    [TestCase(Factory.Single, false)]
    [TestCase(Factory.Caching, false)]
    public void ATopicWithoutADurableSubscription(Factory factory, bool keepsWhatIsSentMeanwhile)
    {
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, configure: c => c.PubSubDomain = true);
        SendToTopic("1");
        handler.Expect("1");

        container.Stop();
        SendToTopic("2");
        handler.ExpectNothing();
        container.Start();
        SendToTopic("3");
        handler.Expect(keepsWhatIsSentMeanwhile ? new[] { "2", "3" } : new[] { "3" });
    }

    [Test]
    public void ATemporaryQueueStaysWithTheSharedConnection([Values(Factory.Single, Factory.Caching)] Factory factory)
    {
        IConnectionFactory connectionFactory = NewFactory(factory);
        using ISession session = connectionFactory.CreateConnection().CreateSession();
        ITemporaryQueue queue = session.CreateTemporaryQueue();
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(connectionFactory, handler, configure: c => c.Destination = queue);

        Send(queue, "1");
        handler.Expect("1");
        container.Stop();
        Send(queue, "2");
        handler.ExpectNothing();
        container.Start();
        handler.Expect("2");
    }

    [Test]
    public void ADurableSubscriptionStartsAgainWhileTheHandlerThatStoppedItIsStillAtWork(
        [Values(Factory.Plain, Factory.Single)] Factory factory,
        [Values] bool inHandler)
    {
        IConnectionFactory connectionFactory = NewFactory(factory);
        using ManualResetEventSlim stopped = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((text, _) =>
        {
            if (text != "1")
            {
                return;
            }

            container.Stop();
            stopped.Set();
            if (inHandler)
            {
                container.Start();
            }
            else
            {
                Assert.That(release.Wait(s_timeout), Is.True);
            }
        });
        container = ListenDurably(connectionFactory, handler);
        SendToTopic("1");
        Assert.That(stopped.Wait(s_timeout), Is.True);

        if (!inHandler)
        {
            Within(Task.Run(container.Start), "Start() waits for the handler");
            release.Set();
        }

        handler.Expect("1");
        SendToTopic("2");
        handler.Expect("2");
    }

    [Test]
    public void StartWaitsWhileStopWaitsForTheHandler([Values] Factory factory, [Values] bool durable)
    {
        IConnectionFactory connectionFactory = NewFactory(factory);
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Handler handler = new Handler((text, _) =>
        {
            if (text == "1")
            {
                entered.Set();
                Assert.That(release.Wait(s_timeout), Is.True);
            }
        });
        SimpleMessageListenerContainer container = durable ? ListenDurably(connectionFactory, handler) : Listen(connectionFactory, handler);
        Action<string> send = durable ? text => SendToTopic(text) : text => Send(text);
        send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task stopping = Task.Run(container.Stop);
        Assert.That(stopping.Wait(s_silence), Is.False);
        Task starting = Task.Run(container.Start);
        Assert.That(starting.Wait(s_silence), Is.False, "didn't wait for the session to close");
        send("2");
        handler.ExpectNothing();
        release.Set();

        Within(Task.WhenAll(stopping, starting), "Stop() and Start() hang");
        handler.Expect("1", "2");
        handler.ExpectNothing();
    }

    [Test]
    public void TwoHandlersCanStopTheirContainer([Values] Factory factory)
    {
        using CountdownEvent both = new CountdownEvent(2);
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) =>
        {
            both.Signal();
            Assert.That(both.Wait(s_timeout), Is.True);
            container.Stop();
        });
        container = Listen(NewFactory(factory), handler, configure: c =>
        {
            c.ConcurrentConsumers = 2;
            c.AutoStartup = false;
        });
        container.Start();

        Send("1", "2");
        Within(Task.Run(() =>
        {
            handler.Handled.Take();
            handler.Handled.Take();
        }), "the handlers hang");
        WaitForConsumers(0);
    }

    [Test]
    public void AHandlerCanStopWhileAnotherThreadStops([Values] Factory factory, [Values] bool dispose)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) =>
        {
            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
            container.Stop();
        });
        container = Listen(NewFactory(factory), handler, configure: c => c.AutoStartup = false);
        container.Start();
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task stopping = Task.Run(dispose ? new Action(container.Dispose) : container.Stop);
        Assert.That(stopping.Wait(s_silence), Is.False);
        release.Set();

        Within(stopping, "Stop() and the handler wait for each other");
        handler.Expect("1");
    }

    [Test]
    public void AHandlerCanStopItsTopicSubscriptionWhileAnotherThreadDisposes()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) =>
        {
            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
            container.Stop();
        });
        container = Listen(NewFactory(Factory.Plain), handler, configure: c => c.PubSubDomain = true);
        SendToTopic("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task disposing = Task.Run(container.Dispose);
        Assert.That(disposing.Wait(s_silence), Is.False);
        release.Set();

        Within(disposing, "Dispose() and the handler wait for each other");
        handler.Expect("1");
    }

    [Test]
    public void DisposeWaitsForTheHandlerWhileAnotherThreadStops(
        [Values] Factory factory,
        [Values(AcknowledgementMode.ClientAcknowledge, AcknowledgementMode.Transactional)] AcknowledgementMode mode)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Handler handler = new Handler((_, _) =>
        {
            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
        });
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, mode);
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task stopping = Task.Run(container.Stop);
        Assert.That(stopping.Wait(s_silence), Is.False);
        Task disposing = Task.Run(container.Dispose);
        Assert.That(disposing.Wait(s_silence), Is.False, "didn't wait for the handler");
        release.Set();

        Within(Task.WhenAll(stopping, disposing), "Stop() and Dispose() hang");
        handler.Expect("1");
        Assert.That(Receive(s_silence), Is.Null, "the message was delivered again");
    }

    [Test]
    public void TheMessageOfAHandlerThatDisposesItsContainerIsAcknowledged(
        [Values] Factory factory,
        [Values(AcknowledgementMode.ClientAcknowledge, AcknowledgementMode.Transactional)] AcknowledgementMode mode)
    {
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) => container.Dispose());
        container = Listen(NewFactory(factory), handler, mode, configure: c => c.AutoStartup = false);
        container.Start();

        Send("1");
        handler.Expect("1");
        WaitForConsumers(0);
        Assert.That(Receive(s_silence), Is.Null, "the message was delivered again");
    }

    [Test]
    public void TheOtherConsumersTakeNoMessageWhileStopWaits([Values] Factory factory)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Handler handler = new Handler((text, _) =>
        {
            if (text == "1")
            {
                entered.Set();
                Assert.That(release.Wait(s_timeout), Is.True);
            }
        });
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, configure: c => c.ConcurrentConsumers = 2);
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task stopping = Task.Run(container.Stop);
        WaitForConsumers(1);
        Send("2", "3", "4");
        handler.ExpectNothing();
        release.Set();

        Within(stopping, "Stop() hangs");
        handler.Expect("1");
    }

    [Test]
    public void AHandlerCanStopWhileStartFails([Values(Factory.Plain, Factory.Single)] Factory factory)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim failing = new ManualResetEventSlim();
        FailingListenerContainer container = new FailingListenerContainer();
        Handler handler = new Handler((_, _) =>
        {
            entered.Set();
            Assert.That(failing.Wait(s_timeout), Is.True);
            container.Stop();
        });
        Listen(NewFactory(factory), handler, configure: c =>
        {
            c.ConcurrentConsumers = 2;
            c.AutoStartup = false;
        }, container: container);
        container.BeforeSecondConsumer = () =>
        {
            Assert.That(entered.Wait(s_timeout), Is.True);
            failing.Set();
            // The handler is in Stop() when the start fails.
            Thread.Sleep(300);
        };
        Send("1");

        Task starting = Task.Run(() => Assert.That(() => container.Start(), Throws.TypeOf<NMSException>()));

        Within(starting, "Start() and the handler wait for each other");
        handler.Expect("1");
    }

    [Test]
    public void NoSessionStaysOnASharedConnectionThatReportsAnException([Values(Factory.Single, Factory.Caching)] Factory factory)
    {
        Handler handler = new Handler();
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler);
        Send("1");
        handler.Expect("1");

        container.OnException(new NMSException("The broker reports an error"));
        WaitForConsumers(1);
        container.Stop();
        WaitForConsumers(0);
        Send("2");
        handler.ExpectNothing();
        Assert.That(Receive(s_timeout), Is.EqualTo("2"));
    }

    [Test]
    public void AContainerThatLostItsConnectionWhileStoppedStartsAgain()
    {
        FailingListenerContainer container = new FailingListenerContainer();
        Handler handler = new Handler();
        Listen(NewFactory(Factory.Plain), handler, container: container);
        container.Stop();

        container.CloseConnection();
        container.OnException(new NMSException("The connection is lost"));
        container.Start();

        Send("1");
        handler.Expect("1");
    }

    [Test]
    public void AContainerGoesOnAfterAnExceptionOnTheDeliveringThread(
        [Values(Factory.Plain, Factory.Single)] Factory factory, [Values] bool durable)
    {
        Handler handler = new Handler();
        ListenThroughAFailingDelivery(factory, durable, handler);

        SendTo(durable, "1");
        // The failed message may come again, or not, before the next one.
        SendTo(durable, "2");

        Eventually(() => handler.Handled.Contains("2"), "silent after the exception");
    }

    [Test]
    public void AnExceptionListenerCanEndTheContainerForAnExceptionOnTheDeliveringThread(
        [Values(Factory.Plain, Factory.Single)] Factory factory, [Values] bool durable, [Values] bool dispose)
    {
        using ManualResetEventSlim ended = new ManualResetEventSlim();
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler();
        container = ListenThroughAFailingDelivery(factory, durable, handler, new ExceptionListener(() =>
        {
            if (dispose)
            {
                container.Dispose();
            }
            else
            {
                container.Stop();
            }

            ended.Set();
        }));

        SendTo(durable, "1");

        if (!ended.Wait(s_timeout))
        {
            _disposables.Clear();
            Assert.Fail("the exception listener waits for the thread that called it");
        }

        handler.ExpectNothing();
        if (!dispose)
        {
            Within(Task.Run(container.Start), "Start() hangs");
            SendTo(durable, "2");
            Eventually(() => handler.Handled.Contains("2"), "silent after the start");
        }
    }

    [Test]
    public void AContainerStoppedWhileItRecoversItsConnectionStartsAgain([Values(Factory.Plain, Factory.Caching)] Factory factory)
    {
        using BrokerProxy proxy = new BrokerProxy();
        Handler handler = new Handler();
        RecoveringListenerContainer container = new RecoveringListenerContainer();
        Listen(NewFactory(factory, uri: proxy.Uri), handler, container: container);
        Send("1", "2");
        // The second message is handled when the first one is acknowledged; the second one may come again.
        handler.Expect("1", "2");

        proxy.Cut();
        Assert.That(container.Retrying.Wait(s_timeout), Is.True, "no recovery");
        Within(Task.Run(container.Stop), "Stop() hangs");
        proxy.Restore();
        Send("3");

        Within(Task.Run(container.Start), "Start() hangs");
        Eventually(() => handler.Handled.Contains("3"), "silent after the start");
        Assert.That(handler.Handled, Has.None.EqualTo("1"));
    }

    [Test]
    public void AHandlerCanStartItsContainerAgainWhileAnotherThreadDisposes([Values] bool topic)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) =>
        {
            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
            container.Stop();
            container.Start();
        });
        container = Listen(NewFactory(Factory.Plain), handler, configure: c => c.PubSubDomain = topic);
        SendTo(topic, "1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task disposing = Task.Run(container.Dispose);
        Assert.That(disposing.Wait(s_silence), Is.False);
        release.Set();

        Within(disposing, "Dispose() and the handler wait for each other");
        handler.Expect("1");
    }

    [Test]
    public void AHandlerCanStartItsTopicSubscriptionAgainWhileAnotherThreadStops()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((text, _) =>
        {
            if (text == "1")
            {
                entered.Set();
                Assert.That(release.Wait(s_timeout), Is.True);
                container.Stop();
                container.Start();
            }
        });
        container = Listen(NewFactory(Factory.Plain), handler, configure: c => c.PubSubDomain = true);
        SendToTopic("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task stopping = Task.Run(container.Stop);
        Assert.That(stopping.Wait(s_silence), Is.False);
        release.Set();

        Within(stopping, "Stop() and the handler wait for each other");
        handler.Expect("1");
        SendToTopic("2");
        handler.Expect("2");
    }

    [Test]
    public void TheOtherConsumersTakeNoMessageWhileDisposeWaits([Values] Factory factory)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Handler handler = new Handler((text, _) =>
        {
            if (text == "1")
            {
                entered.Set();
                Assert.That(release.Wait(s_timeout), Is.True);
            }
        });
        SimpleMessageListenerContainer container = Listen(NewFactory(factory), handler, configure: c => c.ConcurrentConsumers = 2);
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task disposing = Task.Run(container.Dispose);
        WaitForConsumers(1);
        Send("2", "3", "4");
        handler.ExpectNothing();
        release.Set();

        Within(disposing, "Dispose() hangs");
        handler.Expect("1");
    }

    public enum Ender
    {
        HandlerStops,
        HandlerDisposes,
        OtherThreadDisposes,
        OtherThreadDisposesAndHandlerStops
    }

    // ActiveMQ acknowledges after the listener has returned. This widens the time in between.
    [Test]
    public void AHandledMessageIsAcknowledgedWhoeverEndsTheContainer([Values] Ender ender)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        SlowReturnListenerContainer container = new SlowReturnListenerContainer();
        Handler handler = new Handler((_, _) =>
        {
            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
            if (ender == Ender.HandlerDisposes)
            {
                container.Dispose();
            }
            else if (ender != Ender.OtherThreadDisposes)
            {
                container.Stop();
            }
        });
        Listen(NewFactory(Factory.Plain), handler, configure: c => c.AutoStartup = false, container: container);
        container.Start();
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        bool other = ender == Ender.OtherThreadDisposes || ender == Ender.OtherThreadDisposesAndHandlerStops;
        Task disposing = other ? Task.Run(container.Dispose) : Task.CompletedTask;
        Assert.That(disposing.Wait(s_silence), Is.EqualTo(!other));
        release.Set();

        handler.Expect("1");
        Within(disposing, "Dispose() hangs");
        WaitForConsumers(0);
        Assert.That(Receive(s_silence), Is.Null, "the message was delivered again");
    }

    [Test]
    public void AMessageWhoseHandlerIsAtWorkDuringARecoveryIsAcknowledged(
        [Values(AcknowledgementMode.ClientAcknowledge, AcknowledgementMode.Transactional)] AcknowledgementMode mode)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Handler handler = new Handler((_, _) =>
        {
            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
        });
        SimpleMessageListenerContainer container = Listen(NewFactory(Factory.Plain), handler, mode);
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        container.OnException(new NMSException("The broker reports an error"));
        Thread.Sleep(s_silence);
        release.Set();

        handler.Expect("1");
        Send("2");
        handler.Expect("2");
        handler.ExpectNothing();
        Assert.That(handler.Redelivered, Is.Empty);
    }

    // The container acknowledges a failed message, too, unless the exception gets past it to ActiveMQ.
    [Test]
    public void AMessageWhoseHandlerFailsDuringARecoveryComesAgain()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        int deliveries = 0;
        Handler handler = new Handler((_, _) =>
        {
            if (Interlocked.Increment(ref deliveries) == 1)
            {
                entered.Set();
                Assert.That(release.Wait(s_timeout), Is.True);
                throw new InvalidOperationException("Cannot handle the message");
            }
        });
        SimpleMessageListenerContainer container = Listen(NewFactory(Factory.Plain), handler,
            configure: c => c.ErrorHandler = new RethrowingErrorHandler());
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        container.OnException(new NMSException("The broker reports an error"));
        Thread.Sleep(s_silence);
        release.Set();

        handler.Expect("1");
    }

    [Test]
    public void AHandlerCanStartItsContainerAgainWhileItRecovers([Values(Factory.Plain, Factory.Caching)] Factory factory)
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        using ManualResetEventSlim returned = new ManualResetEventSlim();
        IConnectionFactory connectionFactory = NewFactory(factory);
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) =>
        {
            if (returned.IsSet)
            {
                return;
            }

            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
            container.Stop();
            container.Start();
            returned.Set();
        });
        container = Listen(connectionFactory, handler, AcknowledgementMode.Transactional);
        Send("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        // The listener of a caching connection factory comes first, and resets its connection.
        NMSException exception = new NMSException("The broker reports an error");
        Task reported = Task.Run(() =>
        {
            (connectionFactory as CachingConnectionFactory)?.OnException(exception);
            container.OnException(exception);
        });
        Thread.Sleep(s_silence);
        release.Set();

        Eventually(() => returned.IsSet, "Start() in the handler and the recovery wait for each other");
        Within(reported, "the report hangs");
        Send("2");
        Eventually(() => handler.Handled.Contains("2"), "silent after the recovery");
    }

    [Test]
    public void AHandlerCanStopItsTopicSubscriptionWhileItRecovers()
    {
        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        using ManualResetEventSlim returned = new ManualResetEventSlim();
        SimpleMessageListenerContainer container = null;
        Handler handler = new Handler((_, _) =>
        {
            if (returned.IsSet)
            {
                return;
            }

            entered.Set();
            Assert.That(release.Wait(s_timeout), Is.True);
            container.Stop();
            returned.Set();
        });
        container = Listen(NewFactory(Factory.Plain), handler, configure: c => c.PubSubDomain = true);
        SendToTopic("1");
        Assert.That(entered.Wait(s_timeout), Is.True);

        container.OnException(new NMSException("The broker reports an error"));
        Thread.Sleep(s_silence);
        release.Set();

        Eventually(() => returned.IsSet, "Stop() in the handler and the recovery wait for each other");
        handler.Expect("1");
        Within(Task.Run(container.Start), "Start() hangs");
        SendToTopic("2");
        handler.Expect("2");
    }

    private SimpleMessageListenerContainer ListenThroughAFailingDelivery(
        Factory factory, bool durable, Handler handler, IExceptionListener exceptionListener = null)
    {
        int deliveries = 0;
        IConnectionFactory connectionFactory = NewFactory(factory, plain => plain.ConsumerTransformer = (_, _, message) =>
            Interlocked.Increment(ref deliveries) == 1 ? throw new NMSException("Cannot read the message") : message);
        SimpleMessageListenerContainer container = new SimpleMessageListenerContainer { ExceptionListener = exceptionListener };
        return durable ? ListenDurably(connectionFactory, handler, container) : Listen(connectionFactory, handler, container: container);
    }

    private void SendTo(bool topic, string text)
    {
        if (topic)
        {
            SendToTopic(text);
        }
        else
        {
            Send(text);
        }
    }

    private SimpleMessageListenerContainer ListenDurably(
        IConnectionFactory connectionFactory, Handler handler, SimpleMessageListenerContainer container = null)
    {
        SingleConnectionFactory shared = connectionFactory as SingleConnectionFactory;
        if (shared != null)
        {
            shared.ClientId = _destination;
        }

        return Listen(connectionFactory, handler, configure: c =>
        {
            c.PubSubDomain = true;
            c.SubscriptionDurable = true;
            c.SubscriptionName = "stop";
            if (shared == null)
            {
                c.ClientId = _destination;
            }
        }, container: container);
    }

    // For what can hang: a container that does is left alone, because disposing it would hang the test run.
    private void Within(Task task, string failure)
    {
        if (Task.WaitAny(new[] { task }, s_timeout) < 0)
        {
            _disposables.Clear();
            Assert.Fail(failure);
        }

        task.GetAwaiter().GetResult();
    }

    private void Eventually(Func<bool> condition, string failure)
    {
        if (!SpinWait.SpinUntil(condition, s_timeout))
        {
            _disposables.Clear();
            Assert.Fail(failure);
        }
    }

    private sealed class FailingListenerContainer : SimpleMessageListenerContainer
    {
        private int _consumers;

        public Action BeforeSecondConsumer { get; set; }

        public void CloseConnection() => SharedConnection.Close();

        protected override IMessageConsumer CreateConsumer(ISession session, IDestination destination)
        {
            if (BeforeSecondConsumer != null && ++_consumers == 2)
            {
                BeforeSecondConsumer();
                throw new NMSException("No consumer");
            }

            return base.CreateConsumer(session, destination);
        }
    }

    private sealed class RecoveringListenerContainer : SimpleMessageListenerContainer
    {
        public ManualResetEventSlim Retrying { get; } = new ManualResetEventSlim();

        protected override void SleepInBetweenRecoveryAttempts()
        {
            Retrying.Set();
            Thread.Sleep(200);
        }
    }

    private sealed class SlowReturnListenerContainer : SimpleMessageListenerContainer
    {
        protected override IMessageConsumer CreateConsumer(ISession session, IDestination destination) =>
            new SlowReturnConsumer(base.CreateConsumer(session, destination));
    }

    private sealed class SlowReturnConsumer : CachedMessageConsumer, IMessageConsumer
    {
        public SlowReturnConsumer(IMessageConsumer target) : base(target)
        {
        }

        event MessageListener IMessageConsumer.Listener
        {
            add => Target.Listener += message =>
            {
                value(message);
                Thread.Sleep(300);
            };
            remove => throw new NotSupportedException();
        }
    }

    private sealed class RethrowingErrorHandler : IErrorHandler
    {
        public void HandleError(Exception exception) => ExceptionDispatchInfo.Capture(exception).Throw();
    }

    private sealed class ExceptionListener : IExceptionListener
    {
        private readonly Action _action;

        public ExceptionListener(Action action) => _action = action;

        public void OnException(Exception exception) => _action();
    }

    // Stands between a client and the broker, so that a connection can be lost.
    private sealed class BrokerProxy : IDisposable
    {
        private readonly Uri _broker = new Uri(ActiveMqTestEnvironment.GetBrokerUri());
        private readonly List<TcpClient> _sockets = new List<TcpClient>();
        private readonly int _port;
        private TcpListener _listener;

        public BrokerProxy()
        {
            _port = Listen(0);
        }

        public string Uri => "tcp://127.0.0.1:" + _port;

        public void Cut()
        {
            _listener.Stop();
            lock (_sockets)
            {
                _sockets.ForEach(socket => socket.Close());
                _sockets.Clear();
            }
        }

        public void Restore() => Listen(_port);

        public void Dispose() => Cut();

        private int Listen(int port)
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            _listener = listener;
            Start(() =>
            {
                while (true)
                {
                    TcpClient client = listener.AcceptTcpClient();
                    TcpClient broker = new TcpClient(_broker.Host, _broker.Port);
                    lock (_sockets)
                    {
                        _sockets.Add(client);
                        _sockets.Add(broker);
                    }

                    Start(() => client.GetStream().CopyTo(broker.GetStream()));
                    Start(() => broker.GetStream().CopyTo(client.GetStream()));
                }
            });
            return ((IPEndPoint) listener.LocalEndpoint).Port;
        }

        private static void Start(Action action)
        {
            new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex) when (ex is SocketException or IOException or ObjectDisposedException or InvalidOperationException)
                {
                    // The connection has been cut.
                }
            })
            {
                IsBackground = true
            }.Start();
        }
    }

    private static Apache.NMS.ActiveMQ.ConnectionFactory NewPlainFactory() =>
        new Apache.NMS.ActiveMQ.ConnectionFactory(ActiveMqTestEnvironment.GetBrokerUri());

    private IConnectionFactory NewFactory(
        Factory factory, Action<Apache.NMS.ActiveMQ.ConnectionFactory> configure = null, string uri = null)
    {
        Apache.NMS.ActiveMQ.ConnectionFactory plain =
            uri == null ? NewPlainFactory() : new Apache.NMS.ActiveMQ.ConnectionFactory(uri);
        configure?.Invoke(plain);
        if (factory == Factory.Plain)
        {
            return plain;
        }

        SingleConnectionFactory shared = factory == Factory.Single ? new SingleConnectionFactory(plain) : new CachingConnectionFactory(plain);
        _disposables.Add(shared);
        return shared;
    }

    private SimpleMessageListenerContainer Listen(
        IConnectionFactory connectionFactory,
        Handler handler,
        AcknowledgementMode mode = AcknowledgementMode.AutoAcknowledge,
        Action<SimpleMessageListenerContainer> configure = null,
        SimpleMessageListenerContainer container = null)
    {
        container ??= new SimpleMessageListenerContainer();
        container.ConnectionFactory = connectionFactory;
        container.DestinationName = _destination;
        container.SessionAcknowledgeMode = mode;
        container.MessageListener = handler;
        configure?.Invoke(container);
        _disposables.Add(container);
        container.AfterPropertiesSet();
        return container;
    }

    private void Send(params string[] texts) => Send(_clientSession.GetQueue(_destination), texts);

    private void SendToTopic(params string[] texts) => Send(_clientSession.GetTopic(_destination), texts);

    private void Send(IDestination destination, params string[] texts)
    {
        using IMessageProducer producer = _clientSession.CreateProducer(destination);
        foreach (string text in texts)
        {
            producer.Send(_clientSession.CreateTextMessage(text));
        }
    }

    private string Receive(TimeSpan timeout, string queue = null)
    {
        using IMessageConsumer consumer = _clientSession.CreateConsumer(_clientSession.GetQueue(queue ?? _destination));
        return ((ITextMessage) consumer.Receive(timeout))?.Text;
    }

    /// <summary>
    /// Waits until the broker has this many consumers for the queue. It tells the number to whoever starts to listen to
    /// its topic about them, and then with each one that comes or goes.
    /// </summary>
    private void WaitForConsumers(int expected)
    {
        string advisories = "ActiveMQ.Advisory.Consumer.Queue." + _destination;
        DateTime deadline = DateTime.UtcNow + s_timeout;
        int count;
        do
        {
            // The broker replays one message for each consumer that is there.
            count = 0;
            using IMessageConsumer consumer = _clientSession.CreateConsumer(_clientSession.GetTopic(advisories));
            while (consumer.Receive(TimeSpan.FromMilliseconds(200)) != null)
            {
                count++;
            }
        }
        while (count != expected && DateTime.UtcNow < deadline);

        Assert.That(count, Is.EqualTo(expected), "consumers of the queue");
    }

    private sealed class Handler : ISessionAwareMessageListener
    {
        private readonly Action<string, ISession> _action;

        public Handler(Action<string, ISession> action = null)
        {
            _action = action;
        }

        public BlockingCollection<string> Handled { get; } = new BlockingCollection<string>();

        public ConcurrentQueue<string> Redelivered { get; } = new ConcurrentQueue<string>();

        public void OnMessage(IMessage message, ISession session)
        {
            string text = ((ITextMessage) message).Text;
            if (message.NMSRedelivered)
            {
                Redelivered.Enqueue(text);
            }

            _action?.Invoke(text, session);
            Handled.Add(text);
        }

        public void Expect(params string[] texts)
        {
            foreach (string text in texts)
            {
                Assert.That(Handled.TryTake(out string handled, s_timeout), Is.True, $"message {text} is lost");
                Assert.That(handled, Is.EqualTo(text));
            }
        }

        public void ExpectNothing()
        {
            Assert.That(Handled.TryTake(out string handled, s_silence), Is.False, $"unexpected message {handled}");
        }
    }
}
