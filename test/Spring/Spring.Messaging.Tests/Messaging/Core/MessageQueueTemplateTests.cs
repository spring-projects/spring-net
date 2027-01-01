/*
 * Copyright � 2002-2011 the original author or authors.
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

using System.Messaging;
using NUnit.Framework;
using Spring.Data.Core;
using Spring.Testing.NUnit;
using Spring.Transaction;
using Spring.Transaction.Support;

namespace Spring.Messaging.Core;

/// <summary>
/// This class contains tests for MessageQueueTemplate
/// </summary>
/// <author>Mark Pollack</author>
[TestFixture]
public class MessageQueueTemplateTests : AbstractDependencyInjectionSpringContextTests
{
    [SetUp]
    public override void SetUp()
    {
        MessageQueueUtils.RecreateMessageQueue(@".\Private$\testqueue", false);
        MessageQueueUtils.RecreateMessageQueue(@".\Private$\testtxqueue", true);
        base.SetUp();
    }

    [Test]
    public void MessageCreator()
    {
        MessageQueueTemplate mqt = applicationContext["txqueue"] as MessageQueueTemplate;
        Assert.That(mqt, Is.Not.Null);
        string path = @".\Private$\mlptestqueue";
        if (MessageQueue.Exists(path))
        {
            MessageQueue.Delete(path);
        }

        MessageQueue.Create(path, true);
        mqt.MessageQueueFactory.RegisterMessageQueue("newQueueDefinition", delegate
        {
            MessageQueue mq = new MessageQueue();
            mq.Path = path;
            // other properties
            return mq;
        });

        Assert.That(mqt.MessageQueueFactory.ContainsMessageQueue("newQueueDefinition"), Is.True);

        SendAndReceive("newQueueDefinition", mqt);

        SimpleCreator sc = new SimpleCreator();
        mqt.MessageQueueFactory.RegisterMessageQueue("fooQueueDefinition", sc.CreateQueue);
    }

    public class SimpleCreator
    {
        public MessageQueue CreateQueue()
        {
            return new MessageQueue();
        }
    }

    [Test]
    public void NoMessageQueueNameSpecified()
    {
        MessageQueueTemplate mqt = new MessageQueueTemplate();
        Assert.Throws<ArgumentNullException>(() => mqt.AfterPropertiesSet());
    }

    [Test, Ignore("obsolete test, defaultMessageQueueName is used to obtain a queue from MessageQueueFactory")]
    public void MessageQueueNameNotInContext()
    {
        MessageQueueTemplate q = new MessageQueueTemplate("noqueuename");
        q.ApplicationContext = applicationContext;
        Assert.Throws<ArgumentException>(() => q.AfterPropertiesSet(), "No object named noqueuename is defined in the Spring container");
    }

    [Test]
    public void MessageQueueCreatedinThreadLocalStorage()
    {
        MessageQueueTemplate q = applicationContext["queue"] as MessageQueueTemplate;
        Assert.That(q, Is.Not.Null);
        Assert.That(q.MessageQueueFactory.CreateMessageQueue(q.DefaultMessageQueueObjectName), Is.EqualTo(q.DefaultMessageQueue));
    }

    [Test]
    public void SendAndReceiveNonTransactional()
    {
        MessageQueueTemplate q = applicationContext["queue"] as MessageQueueTemplate;
        Assert.That(q, Is.Not.Null);
        q.ConvertAndSend("Hello World 1");
        ReceiveHelloWorld(null, q, 1);
    }

    [Test]
    public void SendAndReceiveNonTransactionalRemotePrivateQueue()
    {
        MessageQueueTemplate q = applicationContext["queueTemplate-remote"] as MessageQueueTemplate;
        Assert.That(q, Is.Not.Null);
        q.ConvertAndSend("Hello World 1");
        //ReceiveHelloWorld(null, q, 1);
    }

    private static void ReceiveHelloWorld(string messageQueueObjectName, MessageQueueTemplate q, int index)
    {
        object o = null;
        if (messageQueueObjectName == null)
        {
            o = q.ReceiveAndConvert();
        }
        else
        {
            o = q.ReceiveAndConvert(messageQueueObjectName);
        }

        Assert.That(o, Is.Not.Null);
        string data = o as string;
        Assert.That(data, Is.Not.Null);
        Assert.That(data, Is.EqualTo("Hello World " + index));
    }

    [Test]
    public void SendNonTxMessageQueueUsingMessageTx()
    {
        MessageQueueTemplate q = applicationContext["queue"] as MessageQueueTemplate;
        Assert.That(q, Is.Not.Null);
        SendAndReceive(q);
    }

    [Test]
    public void SendTxMessageQueueUsingMessageTx()
    {
        MessageQueueTemplate q = applicationContext["txqueue"] as MessageQueueTemplate;
        Assert.That(q, Is.Not.Null);
        SendAndReceive(q);
    }

    [Test]
    public void SendTxMessageQueueUsingTxScope()
    {
        MessageQueueTemplate q = applicationContext["txqueue"] as MessageQueueTemplate;
        Assert.That(q, Is.Not.Null);
        SendUsingMessageTxScope(q);
        Receive(null, q);
    }

    private static void SendAndReceive(MessageQueueTemplate q)
    {
        SendAndReceive(null, q);
    }

    private static void SendAndReceive(string messageQueueObjectName, MessageQueueTemplate q)
    {
        SendUsingMessageTx(messageQueueObjectName, q);
        Receive(messageQueueObjectName, q);
    }

    private static void Receive(string messageQueueObjectName, MessageQueueTemplate q)
    {
        ReceiveHelloWorld(messageQueueObjectName, q, 1);
        ReceiveHelloWorld(messageQueueObjectName, q, 2);
        ReceiveHelloWorld(messageQueueObjectName, q, 3);
    }

    private static void SendUsingMessageTx(string messageQueueObjectName, MessageQueueTemplate q)
    {
        IPlatformTransactionManager txManager = new MessageQueueTransactionManager();
        TransactionTemplate transactionTemplate = new TransactionTemplate(txManager);
        transactionTemplate.Execute(status =>
        {
            if (messageQueueObjectName == null)
            {
                q.ConvertAndSend("Hello World 1");
                q.ConvertAndSend("Hello World 2");
                q.ConvertAndSend("Hello World 3");
            }
            else
            {
                q.ConvertAndSend(messageQueueObjectName, "Hello World 1");
                q.ConvertAndSend(messageQueueObjectName, "Hello World 2");
                q.ConvertAndSend(messageQueueObjectName, "Hello World 3");
            }

            return null;
        });
    }

    private static void SendUsingMessageTxScope(MessageQueueTemplate q)
    {
        IPlatformTransactionManager txManager = new TxScopeTransactionManager();
        TransactionTemplate transactionTemplate = new TransactionTemplate(txManager);
        transactionTemplate.Execute(status =>
        {
            q.ConvertAndSend("Hello World 1");
            q.ConvertAndSend("Hello World 2");
            q.ConvertAndSend("Hello World 3");
            return null;
        });
    }

    protected override string[] ConfigLocations
    {
        get { return new string[] { "assembly://Spring.Messaging.Tests/Spring.Messaging.Core/MessageQueueTemplateTests.xml" }; }
    }

    public void SimpleRemoteConsumption()
    {
        //            string connectionWorking = @"FormatName:Direct=OS:MARKT60\Private$\testqueue";

        //TCP:IP doesn't work...
        MessageQueue rmQ = new MessageQueue(@"FormatName:Direct=TCP:192.168.1.105\Private$\testqueue");

        rmQ.Send("Hello Simple");

        rmQ.Formatter = new XmlMessageFormatter(new Type[] { typeof(string) });

        Message msg = rmQ.Receive();

        Assert.That(msg, Is.Not.Null);
    }

    public void GetAllFromQueue()
    {
        MessageQueueTemplate q = applicationContext["queue"] as MessageQueueTemplate;
        Assert.That(q, Is.Not.Null);
        for (int i = 0; i < 5; i++)
        {
            Console.WriteLine(q.ReceiveAndConvert());
        }
    }
}
