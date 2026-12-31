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

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// Closing a context waits for its message handlers, which may use it themselves.
/// </summary>
[TestFixture]
public class NmsContextCloseTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [Test]
    public void AHandlerCanCommitWhileItsContextCloses()
    {
        Apache.NMS.ActiveMQ.ConnectionFactory plain =
            new Apache.NMS.ActiveMQ.ConnectionFactory(ActiveMqTestEnvironment.GetBrokerUri());
        using SingleConnectionFactory shared = new SingleConnectionFactory(plain);
        string name = "context-" + Guid.NewGuid();
        using IConnection client = plain.CreateConnection();
        client.Start();
        using ISession clientSession = client.CreateSession();
        using IMessageProducer producer = clientSession.CreateProducer(clientSession.GetQueue(name));

        using ManualResetEventSlim entered = new ManualResetEventSlim();
        Exception failure = null;
        INMSContext context = shared.CreateContext(AcknowledgementMode.Transactional);
        INMSConsumer consumer = context.CreateConsumer(context.GetQueue(name));
        consumer.Listener += _ =>
        {
            entered.Set();
            try
            {
                if (!SpinWait.SpinUntil(() => IsClosing(context), s_timeout))
                {
                    throw new TimeoutException("Close() has not begun");
                }

                context.Commit();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        };
        producer.Send(clientSession.CreateTextMessage("1"));
        Assert.That(entered.Wait(s_timeout), Is.True);

        Task closing = Task.Run(context.Close);

        Assert.That(closing.Wait(s_timeout), Is.True, "Close() and the handler wait for each other");
        Assert.That(failure, Is.Null);
        // A message that was not committed would come before this one.
        producer.Send(clientSession.CreateTextMessage("2"));
        using IMessageConsumer left = clientSession.CreateConsumer(clientSession.GetQueue(name));
        Assert.That(((ITextMessage) left.Receive(s_timeout))?.Text, Is.EqualTo("2"));
    }

    // A context that is closing takes no new handler.
    private static bool IsClosing(INMSContext context)
    {
        ExceptionListener probe = _ => { };
        try
        {
            context.ExceptionListener += probe;
            context.ExceptionListener -= probe;
            return false;
        }
        catch (IllegalStateException)
        {
            return true;
        }
    }
}
