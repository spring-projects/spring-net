/*
 * Copyright © 2002-2027 the original author or authors.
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
using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Core;

namespace Spring.Messaging.Nms.Listener;

/// <summary>
/// A shared connection that fails to start. ActiveMQ can't use it any more: it loops for ever when it is asked for a
/// session.
/// </summary>
[TestFixture]
public class SharedConnectionStartTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    private readonly NMSException _failure = new NMSException("lost while starting");

    [Test]
    public void AConnectionThatFailsToStartIsClosedAndTheFailureThrown()
    {
        IConnection lost = Lost();
        IConnectionFactory factory = A.Fake<IConnectionFactory>();
        A.CallTo(() => factory.CreateConnection()).Returns(lost);
        using SimpleMessageListenerContainer container = NewContainer(factory);

        Assert.That(() => container.AfterPropertiesSet(), Throws.Exception.SameAs(_failure));

        A.CallTo(() => lost.Close()).MustHaveHappened();
        A.CallTo(() => lost.CreateSession(A<AcknowledgementMode>._)).MustNotHaveHappened();
    }

    [Test]
    public void AConnectionThatSaysItIsStartedIsUsed()
    {
        IConnection started = Lost();
        A.CallTo(() => started.IsStarted).Returns(true);
        IConnectionFactory factory = A.Fake<IConnectionFactory>();
        A.CallTo(() => factory.CreateConnection()).Returns(started);
        using SimpleMessageListenerContainer container = NewContainer(factory);

        container.AfterPropertiesSet();

        A.CallTo(() => started.CreateSession(A<AcknowledgementMode>._)).MustHaveHappened();
    }

    [Test]
    public void ASharedConnectionFactoryMakesANewConnectionForTheNextStart([Values] bool caching)
    {
        IConnection lost = Lost();
        IConnection sound = A.Fake<IConnection>();
        IConnectionFactory target = A.Fake<IConnectionFactory>();
        A.CallTo(() => target.CreateConnection()).ReturnsNextFromSequence(lost, sound);
        using SingleConnectionFactory factory = caching ? new CachingConnectionFactory(target) : new SingleConnectionFactory(target);
        using SimpleMessageListenerContainer container = NewContainer(factory);
        Assert.That(() => container.AfterPropertiesSet(), Throws.Exception.SameAs(_failure));

        container.Start();

        A.CallTo(() => lost.Close()).MustHaveHappened();
        A.CallTo(() => sound.Start()).MustHaveHappened();
    }

    [Test]
    public void AConnectionThatWasGivenToTheFactoryIsNotStartedASecondTime()
    {
        IConnection lost = Lost();
        using SingleConnectionFactory factory = new SingleConnectionFactory(lost);
        using SimpleMessageListenerContainer container = NewContainer(factory);
        Assert.That(() => container.AfterPropertiesSet(), Throws.Exception.SameAs(_failure));

        Assert.That(() => container.Start(), Throws.InstanceOf<NMSException>());

        A.CallTo(() => lost.Start()).MustHaveHappenedOnceExactly();
        A.CallTo(() => lost.Close()).MustNotHaveHappened();
        A.CallTo(() => lost.CreateSession(A<AcknowledgementMode>._)).MustNotHaveHappened();
    }

    [Test]
    public void ARecoveryTakesANewConnectionWhenOneFailsToStart()
    {
        using ManualResetEventSlim recovered = new ManualResetEventSlim();
        IConnection first = A.Fake<IConnection>();
        IConnection lost = Lost();
        IConnection sound = A.Fake<IConnection>();
        A.CallTo(() => sound.Start()).Invokes(recovered.Set);
        IConnectionFactory target = A.Fake<IConnectionFactory>();
        A.CallTo(() => target.CreateConnection()).ReturnsNextFromSequence(first, lost, sound);
        using SingleConnectionFactory factory = new SingleConnectionFactory(target);
        using SimpleMessageListenerContainer container = NewContainer(factory);
        container.RecoveryInterval = TimeSpan.FromMilliseconds(10);
        container.AfterPropertiesSet();

        factory.ResetConnection();
        container.OnException(new NMSException("the connection is lost"));

        Assert.That(recovered.Wait(s_timeout), Is.True);
        A.CallTo(() => lost.Start()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AContainerWhoseStartupFailedDoesNotRecover()
    {
        using ManualResetEventSlim startupOver = new ManualResetEventSlim();
        using ManualResetEventSlim connectedAgain = new ManualResetEventSlim();
        IConnection lost = A.Fake<IConnection>();
        IConnectionFactory factory = A.Fake<IConnectionFactory>();
        int connections = 0;
        A.CallTo(() => factory.CreateConnection()).ReturnsLazily(() =>
        {
            if (++connections == 1)
            {
                return lost;
            }

            connectedAgain.Set();
            return A.Fake<IConnection>();
        });
        using SimpleMessageListenerContainer container = NewContainer(factory);
        // ActiveMQ can report a connection that is lost while it starts to the listener too.
        A.CallTo(() => lost.Start()).Invokes(() =>
        {
            container.OnException(_failure);
            throw _failure;
        });
        // Holds the recovery back until the startup has failed.
        IExceptionListener exceptionListener = A.Fake<IExceptionListener>();
        A.CallTo(() => exceptionListener.OnException(A<Exception>._)).Invokes(() => startupOver.Wait(s_timeout));
        container.ExceptionListener = exceptionListener;
        Assert.That(() => container.AfterPropertiesSet(), Throws.Exception.SameAs(_failure));

        startupOver.Set();

        Assert.That(connectedAgain.Wait(TimeSpan.FromMilliseconds(500)), Is.False);
        Assert.That(container.IsRunning, Is.False);
    }

    [Test]
    public void TheFailureOfTheStartIsThrownAlsoWhenTheShutdownFailsToo()
    {
        IConnectionFactory factory = A.Fake<IConnectionFactory>();
        IConnection lost = Lost();
        A.CallTo(() => factory.CreateConnection()).Returns(lost);
        // Not disposed, because the shutdown fails.
        FailingShutdownContainer container = Configure(new FailingShutdownContainer(), factory);

        Assert.That(() => container.AfterPropertiesSet(), Throws.Exception.SameAs(_failure));
    }

    // A topic without a durable subscription: Stop() keeps the consumer on a connection of the container's own.
    [Test]
    public void AFailedStartDoesNotKeepTheConsumersOfTheLostConnection()
    {
        IConnection lost = A.Fake<IConnection>();
        IConnection sound = A.Fake<IConnection>();
        int starts = 0;
        A.CallTo(() => lost.Start()).Invokes(() =>
        {
            if (++starts > 1)
            {
                throw _failure;
            }
        });
        IConnectionFactory factory = A.Fake<IConnectionFactory>();
        A.CallTo(() => factory.CreateConnection()).ReturnsNextFromSequence(lost, sound);
        using SimpleMessageListenerContainer container = NewContainer(factory);
        container.PubSubDomain = true;
        container.AfterPropertiesSet();
        container.Stop();
        Assert.That(() => container.Start(), Throws.Exception.SameAs(_failure));

        container.Start();

        A.CallTo(() => sound.CreateSession(A<AcknowledgementMode>._)).MustHaveHappened();
    }

    [Test]
    public void ARecoveryTriesAgainWhenTheConnectionThatReplacesAStoppedOneFailsToStart()
    {
        using ManualResetEventSlim recovered = new ManualResetEventSlim();
        IConnection first = A.Fake<IConnection>();
        IConnection lost = Lost();
        IConnection sound = A.Fake<IConnection>();
        A.CallTo(() => sound.Start()).Invokes(recovered.Set);
        IConnectionFactory factory = A.Fake<IConnectionFactory>();
        A.CallTo(() => factory.CreateConnection()).ReturnsNextFromSequence(first, lost, sound);
        using StoppableContainer container = Configure(new StoppableContainer(), factory);
        container.RecoveryInterval = TimeSpan.FromMilliseconds(10);
        container.AfterPropertiesSet();
        // The container runs, its connection doesn't: the new one is then not started while it is made.
        container.StopConnection();

        container.OnException(new NMSException("the connection is lost"));

        Assert.That(recovered.Wait(s_timeout), Is.True);
        A.CallTo(() => lost.Start()).MustHaveHappenedOnceExactly();
    }

    [Test]
    public void AConnectionThatWasGivenToTheFactoryIsStartedAgainAfterItsClientIdWasRefused()
    {
        // ActiveMQ keeps such a connection usable for another attempt.
        IConnection refused = A.Fake<IConnection>();
        A.CallTo(() => refused.Start()).Throws(new InvalidClientIDException("in use")).Once();
        using SingleConnectionFactory factory = new SingleConnectionFactory(refused);
        using SimpleMessageListenerContainer container = NewContainer(factory);
        Assert.That(() => container.AfterPropertiesSet(), Throws.TypeOf<InvalidClientIDException>());

        container.Start();

        A.CallTo(() => refused.Start()).MustHaveHappenedTwiceExactly();
        A.CallTo(() => refused.CreateSession(A<AcknowledgementMode>._)).MustHaveHappened();
    }

    [Test]
    public void AConnectionThatWasGivenToTheFactoryIsUsedOnceItSaysItIsStarted()
    {
        IConnection lost = Lost();
        using SingleConnectionFactory factory = new SingleConnectionFactory(lost);
        using SimpleMessageListenerContainer container = NewContainer(factory);
        Assert.That(() => container.AfterPropertiesSet(), Throws.Exception.SameAs(_failure));
        // Somebody else has started it since.
        A.CallTo(() => lost.IsStarted).Returns(true);

        container.Start();

        A.CallTo(() => lost.CreateSession(A<AcknowledgementMode>._)).MustHaveHappened();
    }

    [Test]
    public void AConnectionThatWasGivenToTheFactoryAndHasBeenUsedSinceCanBeStartedAgain()
    {
        IConnection connection = A.Fake<IConnection>();
        A.CallTo(() => connection.Start()).Throws(_failure).Once();
        using SingleConnectionFactory factory = new SingleConnectionFactory(connection);
        using SimpleMessageListenerContainer container = NewContainer(factory);
        Assert.That(() => container.AfterPropertiesSet(), Throws.Exception.SameAs(_failure));
        // Somebody else starts it, the container uses it, and its owner stops it later.
        A.CallTo(() => connection.IsStarted).Returns(true);
        container.Start();
        A.CallTo(() => connection.IsStarted).Returns(false);
        container.Stop();

        Assert.That(() => container.Start(), Throws.Nothing);
    }

    // As ActiveMQ leaves a connection that is lost while it starts.
    private IConnection Lost()
    {
        IConnection connection = A.Fake<IConnection>();
        A.CallTo(() => connection.Start()).Throws(_failure);
        return connection;
    }

    private static SimpleMessageListenerContainer NewContainer(IConnectionFactory factory) =>
        Configure(new SimpleMessageListenerContainer(), factory);

    private static T Configure<T>(T container, IConnectionFactory factory) where T : SimpleMessageListenerContainer
    {
        container.ConnectionFactory = factory;
        container.DestinationName = "queue";
        container.MessageListener = A.Fake<IMessageListener>();
        return container;
    }

    private sealed class FailingShutdownContainer : SimpleMessageListenerContainer
    {
        protected override void DoShutdown() => throw new InvalidOperationException("broken");
    }

    private sealed class StoppableContainer : SimpleMessageListenerContainer
    {
        public void StopConnection() => StopSharedConnection();
    }
}
