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
using Spring.Messaging.Nms.Connections;
using Spring.Transaction;
using Spring.Transaction.Support;

namespace Spring.Messaging.Nms.Core;

/// <summary>
/// An <see cref="NmsTemplate"/> in the transaction of another resource, such as a database: the messages follow it.
/// </summary>
[TestFixture]
public class SynchronizedTransactionTests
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

    private readonly OtherResourceTransactionManager _transactionManager = new OtherResourceTransactionManager
    {
        TransactionSynchronization = TransactionSynchronizationState.Always
    };

    private string _queue;

    // Another client, which sees what has left the transaction.
    private IConnection _client;
    private ISession _clientSession;
    private IMessageConsumer _consumer;

    [SetUp]
    public void SetUp()
    {
        _queue = "transaction-" + Guid.NewGuid();
        _client = NewPlainFactory().CreateConnection();
        _client.Start();
        _clientSession = _client.CreateSession();
        _consumer = _clientSession.CreateConsumer(_clientSession.GetQueue(_queue));
    }

    [TearDown]
    public void TearDown()
    {
        _consumer.Dispose();
        _clientSession.Dispose();
        _client.Dispose();
    }

    [Test]
    public void MessagesLeaveWithTheCommit([Values] Factory factory)
    {
        WithTemplate(factory, template =>
        {
            ITransactionStatus status = _transactionManager.GetTransaction(new DefaultTransactionDefinition());
            template.ConvertAndSend(_queue, "1");
            template.ConvertAndSend(_queue, "2");
            Assert.That(Receive(s_silence), Is.Null, "sent before the commit");

            _transactionManager.Commit(status);
            Assert.That(Receive(s_timeout), Is.EqualTo("1"));
            Assert.That(Receive(s_timeout), Is.EqualTo("2"));
            Assert.That(Receive(s_silence), Is.Null, "sent twice");
        });
    }

    // With a resource bound, as by the transaction manager of an ADO.NET connection, or with none, as by the one of a TransactionScope.
    [Test]
    public void NothingIsSentWhenTheTransactionRollsBack([Values] Factory factory, [Values] bool resourceBound)
    {
        WithTemplate(factory, template =>
        {
            ITransactionStatus status = _transactionManager.GetTransaction(new DefaultTransactionDefinition());
            if (resourceBound)
            {
                TransactionSynchronizationManager.BindResource("database", "connection");
            }

            template.ConvertAndSend(_queue, "1");
            _transactionManager.Rollback(status);
            if (resourceBound)
            {
                TransactionSynchronizationManager.UnbindResource("database");
            }
            Assert.That(Receive(s_silence), Is.Null);

            // The session is free again, for a transaction of its own.
            template.ConvertAndSend(_queue, "2");
            Assert.That(Receive(s_timeout), Is.EqualTo("2"));
        });
    }

    [Test]
    public void AnInnerTransactionHasItsOwnSession([Values] Factory factory)
    {
        WithTemplate(factory, template =>
        {
            ITransactionStatus outer = _transactionManager.GetTransaction(new DefaultTransactionDefinition());
            template.ConvertAndSend(_queue, "outer");

            ITransactionStatus inner = _transactionManager.GetTransaction(new DefaultTransactionDefinition(TransactionPropagation.RequiresNew));
            template.ConvertAndSend(_queue, "inner");
            _transactionManager.Commit(inner);
            Assert.That(Receive(s_timeout), Is.EqualTo("inner"));

            template.ConvertAndSend(_queue, "outer");
            _transactionManager.Rollback(outer);
            Assert.That(Receive(s_silence), Is.Null);
        });
    }

    [Test]
    public void AReceivedMessageGoesBackWhenTheTransactionRollsBack([Values(Factory.Plain, Factory.Single)] Factory factory)
    {
        string queue = _queue + "-in";
        WithTemplate(factory, template =>
        {
            template.ReceiveTimeout = (long) s_timeout.TotalMilliseconds;
            template.ConvertAndSend(queue, "1");

            ITransactionStatus status = _transactionManager.GetTransaction(new DefaultTransactionDefinition());
            Assert.That(template.ReceiveAndConvert(queue), Is.EqualTo("1"));
            _transactionManager.Rollback(status);

            status = _transactionManager.GetTransaction(new DefaultTransactionDefinition());
            Assert.That(template.ReceiveAndConvert(queue), Is.EqualTo("1"));
            _transactionManager.Commit(status);

            template.ReceiveTimeout = (long) s_silence.TotalMilliseconds;
            Assert.That(template.ReceiveAndConvert(queue), Is.Null);
        });
    }

    [Test]
    public void OwnCodeGetsTheSessionOfTheTemplate([Values] Factory factory)
    {
        WithTemplate(factory, template =>
        {
            ITransactionStatus status = _transactionManager.GetTransaction(new DefaultTransactionDefinition());
            ISession session = ConnectionFactoryUtils.GetTransactionalSession(template.ConnectionFactory, null, true);
            Assert.That(ConnectionFactoryUtils.IsSessionTransactional(session, template.ConnectionFactory), Is.True);
            Assert.That(template.Execute((ISession used) => used), Is.SameAs(session));
            using (IMessageProducer producer = session.CreateProducer(session.GetQueue(_queue)))
            {
                producer.Send(session.CreateTextMessage("1"));
            }

            Assert.That(Receive(s_silence), Is.Null);
            _transactionManager.Commit(status);
            Assert.That(Receive(s_timeout), Is.EqualTo("1"));
        });
    }

    private static Apache.NMS.ActiveMQ.ConnectionFactory NewPlainFactory() =>
        new Apache.NMS.ActiveMQ.ConnectionFactory(ActiveMqTestEnvironment.GetBrokerUri());

    private static void WithTemplate(Factory factory, Action<NmsTemplate> test)
    {
        IConnectionFactory connectionFactory = factory switch
        {
            Factory.Single => new SingleConnectionFactory(NewPlainFactory()),
            Factory.Caching => new CachingConnectionFactory(NewPlainFactory()),
            _ => NewPlainFactory()
        };
        try
        {
            test(new NmsTemplate(connectionFactory) { SessionTransacted = true });
        }
        finally
        {
            (connectionFactory as IDisposable)?.Dispose();
        }

        Assert.That(TransactionSynchronizationManager.ResourceDictionary, Is.Empty);
    }

    private string Receive(TimeSpan timeout) => ((ITextMessage) _consumer.Receive(timeout))?.Text;

    /// <summary>
    /// Stands for the transaction manager of another resource that binds nothing to the transaction, such as the
    /// TxScopeTransactionManager: what NMS binds is the first resource.
    /// </summary>
    private sealed class OtherResourceTransactionManager : AbstractPlatformTransactionManager
    {
        private object _current;

        protected override object DoGetTransaction() => _current ?? new object();

        protected override bool IsExistingTransaction(object transaction) => transaction == _current;

        protected override void DoBegin(object transaction, ITransactionDefinition definition) => _current = transaction;

        protected override object DoSuspend(object transaction)
        {
            _current = null;
            return transaction;
        }

        protected override void DoResume(object transaction, object suspendedResources) => _current = suspendedResources;

        protected override void DoCommit(DefaultTransactionStatus status)
        {
        }

        protected override void DoRollback(DefaultTransactionStatus status)
        {
        }

        protected override void DoCleanupAfterCompletion(object transaction) => _current = null;
    }
}
