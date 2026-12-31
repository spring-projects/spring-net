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

using Apache.NMS;
using NUnit.Framework;
using Spring.IntegrationTests;
using Spring.Messaging.Nms.Core;

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// Closing a shared connection waits for the message handlers, which may use it themselves.
/// </summary>
[TestFixture]
public class SharedConnectionResetTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [Test]
    public void AHandlerCanSendWhileTheSharedConnectionCloses([Values] bool caching)
    {
        Apache.NMS.ActiveMQ.ConnectionFactory plain =
            new Apache.NMS.ActiveMQ.ConnectionFactory(ActiveMqTestEnvironment.GetBrokerUri());
        SingleConnectionFactory shared = caching ? new CachingConnectionFactory(plain) : new SingleConnectionFactory(plain);
        string queue = "reset-" + Guid.NewGuid();
        string replies = queue + "-replies";
        using IConnection client = plain.CreateConnection();
        client.Start();
        using ISession clientSession = client.CreateSession();

        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Exception failure = null;
        NmsTemplate template = new NmsTemplate(shared);
        IConnection connection = shared.CreateConnection();
        ISession session = connection.CreateSession();
        IMessageConsumer consumer = session.CreateConsumer(session.GetQueue(queue));
        consumer.Listener += _ =>
        {
            entered.Set();
            release.Wait(s_timeout);
            try
            {
                template.ConvertAndSend(replies, "reply");
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        };
        connection.Start();
        using (IMessageProducer producer = clientSession.CreateProducer(clientSession.GetQueue(queue)))
        {
            producer.Send(clientSession.CreateTextMessage("1"));
        }

        Assert.That(entered.Wait(s_timeout), Is.True);

        // What hangs is left alone: disposing it again would hang the test run.
        Task disposing = Task.Run(shared.Dispose);
        Assert.That(disposing.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "didn't wait for the handler");
        release.Set();

        Assert.That(disposing.Wait(s_timeout), Is.True, "Dispose() and the handler wait for each other");
        Assert.That(failure, Is.Null);
        using IMessageConsumer replyConsumer = clientSession.CreateConsumer(clientSession.GetQueue(replies));
        Assert.That(((ITextMessage) replyConsumer.Receive(s_timeout))?.Text, Is.EqualTo("reply"));
    }

    // The broker takes a client id once, and the old connection has it until it is closed.
    [Test]
    public void AHandlerGetsNoConnectionWithTheSameClientIdWhileTheOldOneCloses()
    {
        Apache.NMS.ActiveMQ.ConnectionFactory plain =
            new Apache.NMS.ActiveMQ.ConnectionFactory(ActiveMqTestEnvironment.GetBrokerUri());
        SingleConnectionFactory shared = new SingleConnectionFactory(plain) { ClientId = "reset-" + Guid.NewGuid() };
        string queue = "reset-" + Guid.NewGuid();
        using IConnection client = plain.CreateConnection();
        client.Start();
        using ISession clientSession = client.CreateSession();

        using ManualResetEventSlim entered = new ManualResetEventSlim();
        using ManualResetEventSlim release = new ManualResetEventSlim();
        Exception failure = null;
        IConnection connection = shared.CreateConnection();
        ISession session = connection.CreateSession();
        IMessageConsumer consumer = session.CreateConsumer(session.GetQueue(queue));
        consumer.Listener += _ =>
        {
            entered.Set();
            release.Wait(s_timeout);
            try
            {
                shared.CreateConnection().CreateSession().Close();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        };
        connection.Start();
        using (IMessageProducer producer = clientSession.CreateProducer(clientSession.GetQueue(queue)))
        {
            producer.Send(clientSession.CreateTextMessage("1"));
        }

        Assert.That(entered.Wait(s_timeout), Is.True);

        Task disposing = Task.Run(shared.Dispose);
        Assert.That(disposing.Wait(TimeSpan.FromMilliseconds(500)), Is.False, "didn't wait for the handler");
        release.Set();

        Assert.That(disposing.Wait(s_timeout), Is.True, "Dispose() and the handler wait for each other");
        Assert.That(failure, Is.InstanceOf<InvalidClientIDException>());
    }
}
