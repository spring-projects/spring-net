/*
 * Copyright © 2002-2013 the original author or authors.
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

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// Test suite for <see cref="CachedSession"/>.
/// </summary>
/// <author>Andreas Kluth</author>
[TestFixture]
public class CachedSessionTests
{
    /// <summary>
    /// Validates that events raised by the session cached are propagated to a registered consumer.
    /// </summary>
    [Test]
    public void EventsArePropagated()
    {
        TestSession targetSession = new TestSession();
        CachedSession session = CreateCachedSession(targetSession);

        bool committedWasRaised = false;
        bool rolledBackWasRaised = false;
        bool startedWasRaised = false;

        session.TransactionCommittedListener += _ => committedWasRaised = true;
        session.TransactionRolledBackListener += _ => rolledBackWasRaised = true;
        session.TransactionStartedListener += _ => startedWasRaised = true;

        targetSession.TransactionCommitted();
        targetSession.TransactionRolledBack();
        targetSession.TransactionStarted();

        Assert.That(committedWasRaised, Is.True);
        Assert.That(rolledBackWasRaised, Is.True);
        Assert.That(startedWasRaised, Is.True);
    }

    public enum Subscription
    {
        Durable,
        Shared,
        SharedDurable
    }

    [Test]
    public async Task ASubscriptionIsOfTheKindThatWasAskedFor([Values] Subscription kind, [Values] bool cacheConsumers, [Values] bool sync)
    {
        ITopic topic = A.Fake<ITopic>();
        Dictionary<Subscription, IMessageConsumer> targets = new Dictionary<Subscription, IMessageConsumer>
        {
            [Subscription.Durable] = A.Fake<IMessageConsumer>(),
            [Subscription.Shared] = A.Fake<IMessageConsumer>(),
            [Subscription.SharedDurable] = A.Fake<IMessageConsumer>()
        };
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateDurableConsumerAsync(topic, "name", A<string>._, A<bool>._)).Returns(targets[Subscription.Durable]);
        A.CallTo(() => target.CreateSharedConsumerAsync(topic, "name", A<string>._)).Returns(targets[Subscription.Shared]);
        A.CallTo(() => target.CreateSharedDurableConsumerAsync(topic, "name", A<string>._)).Returns(targets[Subscription.SharedDurable]);
        CachedSession session = new CachedSession(target, new List<ISession>(), new CachingConnectionFactory { CacheConsumers = cacheConsumers });

        foreach (IMessageConsumer consumer in await Subscribe(session, topic, kind, sync))
        {
            IMessageConsumer created = cacheConsumers ? ((CachedMessageConsumer) consumer).Target : consumer;
            Assert.That(targets.Single(entry => ReferenceEquals(entry.Value, created)).Key, Is.EqualTo(kind));
        }
    }

    [Test]
    public void SubscriptionsOfAnotherKindDoNotShareACachedConsumer()
    {
        ITopic topic = A.Fake<ITopic>();
        ISession target = A.Fake<ISession>();
        A.CallTo(() => target.CreateDurableConsumerAsync(topic, "name", "selector", false)).ReturnsLazily(() => A.Fake<IMessageConsumer>());
        A.CallTo(() => target.CreateSharedConsumerAsync(topic, "name", "selector")).ReturnsLazily(() => A.Fake<IMessageConsumer>());
        A.CallTo(() => target.CreateSharedDurableConsumerAsync(topic, "name", "selector")).ReturnsLazily(() => A.Fake<IMessageConsumer>());
        CachedSession session = CreateCachedSession(target);

        for (int i = 0; i < 2; i++)
        {
            session.CreateDurableConsumer(topic, "name", "selector");
            session.CreateSharedConsumer(topic, "name", "selector");
            session.CreateSharedDurableConsumer(topic, "name", "selector");
        }

        A.CallTo(() => target.CreateDurableConsumerAsync(topic, "name", "selector", false)).MustHaveHappenedOnceExactly();
        A.CallTo(() => target.CreateSharedConsumerAsync(topic, "name", "selector")).MustHaveHappenedOnceExactly();
        A.CallTo(() => target.CreateSharedDurableConsumerAsync(topic, "name", "selector")).MustHaveHappenedOnceExactly();
    }

    // With each overload.
    private static async Task<IMessageConsumer[]> Subscribe(ISession session, ITopic topic, Subscription kind, bool sync)
    {
        switch (kind)
        {
            case Subscription.Durable:
                return sync
                    ? new[]
                    {
                        session.CreateDurableConsumer(topic, "name"),
                        session.CreateDurableConsumer(topic, "name", "selector"),
                        session.CreateDurableConsumer(topic, "name", "selector", true)
                    }
                    : new[]
                    {
                        await session.CreateDurableConsumerAsync(topic, "name"),
                        await session.CreateDurableConsumerAsync(topic, "name", "selector"),
                        await session.CreateDurableConsumerAsync(topic, "name", "selector", true)
                    };
            case Subscription.Shared:
                return sync
                    ? new[] { session.CreateSharedConsumer(topic, "name"), session.CreateSharedConsumer(topic, "name", "selector") }
                    : new[] { await session.CreateSharedConsumerAsync(topic, "name"), await session.CreateSharedConsumerAsync(topic, "name", "selector") };
            default:
                return sync
                    ? new[] { session.CreateSharedDurableConsumer(topic, "name"), session.CreateSharedDurableConsumer(topic, "name", "selector") }
                    : new[] { await session.CreateSharedDurableConsumerAsync(topic, "name"), await session.CreateSharedDurableConsumerAsync(topic, "name", "selector") };
        }
    }

    private CachedSession CreateCachedSession(ISession targetSession)
    {
        return new CachedSession(targetSession, new List<ISession>(), new CachingConnectionFactory());
    }
}
