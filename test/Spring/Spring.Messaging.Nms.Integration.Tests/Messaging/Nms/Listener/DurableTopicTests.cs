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
using Apache.NMS.ActiveMQ;
using NUnit.Framework;
using Spring.Core.IO;
using Spring.Messaging.Nms.Core;
using Spring.Objects.Factory.Support;
using Spring.Objects.Factory.Xml;

namespace Spring.Messaging.Nms.Listener;

[TestFixture]
public class DurableTopicTests
{
    private readonly ConnectionFactory _connectionFactory = new ConnectionFactory(Environment.GetEnvironmentVariable("SPRING_TEST_ACTIVEMQ_BROKER_URI"));
    private readonly string _name = "prices-" + Guid.NewGuid();

    [Test]
    public void ListenerGetsWhatWasSentWhileItWasAway()
    {
        PriceHandler handler = new PriceHandler();
        using (Listen(handler))
        {
            // The broker knows the subscription from now on.
        }

        NmsTemplate template = new NmsTemplate(_connectionFactory) { PubSubDomain = true };
        template.ConvertAndSend(_name, "12.5");
        Assert.That(handler.Prices, Is.Empty);

        using (Listen(handler))
        {
            Assert.That(handler.Prices.TryTake(out string price, TimeSpan.FromSeconds(30)), Is.True, "no message");
            Assert.That(price, Is.EqualTo("12.5"));
        }
    }

    private DefaultListableObjectFactory Listen(PriceHandler handler)
    {
        DefaultListableObjectFactory factory = new DefaultListableObjectFactory();
        factory.RegisterSingleton("ConnectionFactory", _connectionFactory);
        factory.RegisterSingleton("handler", handler);
        new XmlObjectDefinitionReader(factory).LoadObjectDefinitions(new StringResource(
            $"""
             <objects xmlns="http://www.springframework.net" xmlns:nms="http://www.springframework.net/nms">
               <nms:listener-container destination-type="durableTopic" client-id="{_name}">
                 <nms:listener ref="handler" destination="{_name}" subscription="price-list" />
               </nms:listener-container>
             </objects>
             """));
        factory.PreInstantiateSingletons();
        return factory;
    }

    public class PriceHandler
    {
        public BlockingCollection<string> Prices { get; } = new BlockingCollection<string>();

        public void HandleMessage(string price) => Prices.Add(price);
    }
}
