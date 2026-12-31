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

using Apache.NMS;

namespace Spring.Messaging.Nms.Connections;

/// <summary>
/// MessageProducer decorator that adapts calls to a shared MessageProducer
/// instance underneath. It keeps its settings to itself and gives them to the
/// shared producer when it sends. Closing or disposing it does nothing: the
/// shared producer stays open until the session really closes.
/// </summary>
/// <author>Juergen Hoeller</author>
/// <author>Mark Pollack (.NET)</author>
public class CachedMessageProducer : IMessageProducer
{
    private readonly IMessageProducer target;

    private readonly TimeSpan originalTimeToLive;

    private MsgDeliveryMode msgDeliveryMode;

    private MsgPriority priority;

    private TimeSpan timeToLive;

    private TimeSpan requestTimeout;

    // Null if the target has no delivery delay of its own, as with ActiveMQ.
    private TimeSpan? deliveryDelay;

    private ProducerTransformerDelegate producerTransformer;

    private bool disableMessageID;

    private bool disableMessageTimestamp;

    // The session that handed this out, which is told of each send. Null for a producer that a caller made.
    private CachedSession session;

    /// <summary>
    /// Initializes a new instance of the <see cref="CachedMessageProducer"/> class,
    /// with the settings that the target has now.
    /// </summary>
    /// <param name="target">The target.</param>
    public CachedMessageProducer(IMessageProducer target)
    {
        this.target = target;
        msgDeliveryMode = target.DeliveryMode;
        priority = target.Priority;
        timeToLive = originalTimeToLive = target.TimeToLive;
        requestTimeout = target.RequestTimeout;
        producerTransformer = target.ProducerTransformer;
        disableMessageID = target.DisableMessageID;
        disableMessageTimestamp = target.DisableMessageTimestamp;
        try
        {
            deliveryDelay = target.DeliveryDelay;
        }
        catch (Exception ex) when (ex is NotImplementedException or NotSupportedException)
        {
            // The provider has none: DeliveryDelay stays with the target.
        }
    }

    // The session keeps a producer that it never hands out, so a copy of it has the settings that the shared producer
    // was created with.
    internal CachedMessageProducer Copy(CachedSession owner)
    {
        CachedMessageProducer copy = (CachedMessageProducer) MemberwiseClone();
        copy.session = owner;
        return copy;
    }

    /// <summary>
    /// Gets the target MessageProducer, the producer we are 'wrapping'
    /// </summary>
    /// <value>The target MessageProducer.</value>
    public IMessageProducer Target
    {
        get { return target; }
    }

    /// <summary>
    /// Sends the specified message.
    /// </summary>
    /// <param name="message">The message.</param>
    public void Send(IMessage message)
    {
        PrepareTarget();
        if (HasOwnTimeToLive)
        {
            target.Send(message, msgDeliveryMode, priority, timeToLive);
        }
        else
        {
            target.Send(message);
        }
    }

    /// <summary>
    /// Sends a message to the specified message.
    /// </summary>
    /// <param name="message">The message to send.</param>
    /// <param name="deliveryMode">The QOS to use for sending <see cref="msgDeliveryMode"/>.</param>
    /// <param name="priority">The message priority.</param>
    /// <param name="timeToLive">The time to live.</param>
    public void Send(IMessage message, MsgDeliveryMode deliveryMode, MsgPriority priority, TimeSpan timeToLive)
    {
        PrepareTarget();
        target.Send(message, deliveryMode, priority, timeToLive);
    }

    /// <summary>
    /// Sends a message to the specified destination.
    /// </summary>
    /// <param name="destination">The destination.</param>
    /// <param name="message">The message.</param>
    public void Send(IDestination destination, IMessage message)
    {
        PrepareTarget();
        if (HasOwnTimeToLive)
        {
            target.Send(destination, message, msgDeliveryMode, priority, timeToLive);
        }
        else
        {
            target.Send(destination, message);
        }
    }

    /// <summary>
    /// Sends a message the specified destination.
    /// </summary>
    /// <param name="destination">The destination.</param>
    /// <param name="message">The message to send.</param>
    /// <param name="deliveryMode">The QOS to use for sending <see cref="msgDeliveryMode"/>.</param>
    /// <param name="priority">The priority.</param>
    /// <param name="timeToLive">The time to live.</param>
    public void Send(IDestination destination, IMessage message, MsgDeliveryMode deliveryMode, MsgPriority priority, TimeSpan timeToLive)
    {
        PrepareTarget();
        target.Send(destination, message, deliveryMode, priority, timeToLive);
    }

    public TimeSpan DeliveryDelay
    {
        get { return deliveryDelay ?? target.DeliveryDelay; }
        set
        {
            // The provider checks the value here and not at each send: AMQP refuses one that the broker can't do.
            target.DeliveryDelay = value;
            if (deliveryDelay != null)
            {
                deliveryDelay = value;
            }
        }
    }

    public Task SendAsync(IMessage message)
    {
        PrepareTarget();
        return HasOwnTimeToLive
            ? target.SendAsync(message, msgDeliveryMode, priority, timeToLive)
            : target.SendAsync(message);
    }

    public Task SendAsync(IMessage message, MsgDeliveryMode deliveryMode, MsgPriority priority, TimeSpan timeToLive)
    {
        PrepareTarget();
        return target.SendAsync(message, deliveryMode, priority, timeToLive);
    }

    public Task SendAsync(IDestination destination, IMessage message)
    {
        PrepareTarget();
        return HasOwnTimeToLive
            ? target.SendAsync(destination, message, msgDeliveryMode, priority, timeToLive)
            : target.SendAsync(destination, message);
    }

    public Task SendAsync(IDestination destination, IMessage message, MsgDeliveryMode deliveryMode, MsgPriority priority, TimeSpan timeToLive)
    {
        PrepareTarget();
        return target.SendAsync(destination, message, deliveryMode, priority, timeToLive);
    }

    // ActiveMQ takes the time to live of a producer only when it is passed with the message, which then replaces the one
    // of the message. So it is passed only if it was changed.
    private bool HasOwnTimeToLive => timeToLive != originalTimeToLive;

    // Before a send: the target is shared, and may have the settings of another producer.
    private void PrepareTarget()
    {
        session?.MarkTransactionOpen();

        if (target.DeliveryMode != msgDeliveryMode)
        {
            target.DeliveryMode = msgDeliveryMode;
        }

        if (target.Priority != priority)
        {
            target.Priority = priority;
        }

        if (target.TimeToLive != timeToLive)
        {
            target.TimeToLive = timeToLive;
        }

        if (target.RequestTimeout != requestTimeout)
        {
            target.RequestTimeout = requestTimeout;
        }

        if (target.ProducerTransformer != producerTransformer)
        {
            target.ProducerTransformer = producerTransformer;
        }

        if (target.DisableMessageID != disableMessageID)
        {
            target.DisableMessageID = disableMessageID;
        }

        if (target.DisableMessageTimestamp != disableMessageTimestamp)
        {
            target.DisableMessageTimestamp = disableMessageTimestamp;
        }

        if (deliveryDelay != null && target.DeliveryDelay != deliveryDelay.Value)
        {
            target.DeliveryDelay = deliveryDelay.Value;
        }
    }

    /// <summary>
    /// Creates the message.
    /// </summary>
    /// <returns>A new message</returns>
    public IMessage CreateMessage()
    {
        return target.CreateMessage();
    }

    public Task<IMessage> CreateMessageAsync()
    {
        return target.CreateMessageAsync();
    }

    /// <summary>
    /// Creates the text message.
    /// </summary>
    /// <returns>A new text message.</returns>
    public ITextMessage CreateTextMessage()
    {
        return target.CreateTextMessage();
    }

    public Task<ITextMessage> CreateTextMessageAsync()
    {
        return target.CreateTextMessageAsync();
    }

    /// <summary>
    /// Creates the text message.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>A texst message with the given text.</returns>
    public ITextMessage CreateTextMessage(string text)
    {
        return target.CreateTextMessage(text);
    }

    public Task<ITextMessage> CreateTextMessageAsync(string text)
    {
        return target.CreateTextMessageAsync(text);
    }

    /// <summary>
    /// Creates the map message.
    /// </summary>
    /// <returns>a new map message.</returns>
    public IMapMessage CreateMapMessage()
    {
        return target.CreateMapMessage();
    }

    public Task<IMapMessage> CreateMapMessageAsync()
    {
        return target.CreateMapMessageAsync();
    }

    /// <summary>
    /// Creates the object message.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>A new object message with the given body.</returns>
    public IObjectMessage CreateObjectMessage(object body)
    {
        return target.CreateObjectMessage(body);
    }

    public Task<IObjectMessage> CreateObjectMessageAsync(object body)
    {
        return target.CreateObjectMessageAsync(body);
    }

    /// <summary>
    /// Creates the bytes message.
    /// </summary>
    /// <returns>A new bytes message.</returns>
    public IBytesMessage CreateBytesMessage()
    {
        return target.CreateBytesMessage();
    }

    public Task<IBytesMessage> CreateBytesMessageAsync()
    {
        return target.CreateBytesMessageAsync();
    }

    /// <summary>
    /// Creates the bytes message.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <returns>A new bytes message with the given body.</returns>
    public IBytesMessage CreateBytesMessage(byte[] body)
    {
        return target.CreateBytesMessage(body);
    }

    public Task<IBytesMessage> CreateBytesMessageAsync(byte[] body)
    {
        return target.CreateBytesMessageAsync(body);
    }

    /// <summary>
    /// Creates the stream message.
    /// </summary>
    /// <returns>A new stream message.</returns>
    public IStreamMessage CreateStreamMessage()
    {
        return target.CreateStreamMessage();
    }

    public Task<IStreamMessage> CreateStreamMessageAsync()
    {
        return target.CreateStreamMessageAsync();
    }

    /// <summary>
    /// A delegate that is called each time a Message is sent from this Producer which allows
    /// the application to perform any needed transformations on the Message before it is sent.
    /// The Session instance sets the delegate on each Producer it creates.
    /// </summary>
    /// <value></value>
    public ProducerTransformerDelegate ProducerTransformer
    {
        get { return producerTransformer; }
        set { producerTransformer = value; }
    }

    /// <summary>
    /// Gets or sets a value indicating what DeliveryMode this <see cref="CachedMessageProducer"/>
    /// should use, for example a persistent QOS
    /// </summary>
    /// <value><see cref="MsgDeliveryMode"/></value>
    public MsgDeliveryMode DeliveryMode
    {
        get { return msgDeliveryMode; }
        set { msgDeliveryMode = value; }
    }

    /// <summary>
    /// Gets or sets the time to live value for messages sent with this producer.
    /// </summary>
    /// <value>The time to live.</value>
    public TimeSpan TimeToLive
    {
        get { return timeToLive; }
        set { timeToLive = value; }
    }

    /// <summary>
    /// Gets or sets the request timeout for the message producer.
    /// </summary>
    /// <value>The request timeout.</value>
    public TimeSpan RequestTimeout
    {
        get { return requestTimeout; }
        set { requestTimeout = value; }
    }

    /// <summary>
    /// Gets or sets the priority of messages sent with this producer.
    /// </summary>
    /// <value>The priority.</value>
    public MsgPriority Priority
    {
        get { return priority; }
        set { priority = value; }
    }

    /// <summary>
    /// Gets or sets a value indicating whether disable setting of the message ID property.
    /// </summary>
    /// <value><c>true</c> if disable message ID setting; otherwise, <c>false</c>.</value>
    public bool DisableMessageID
    {
        get { return disableMessageID; }
        set { disableMessageID = value; }
    }

    /// <summary>
    /// Gets or sets a value indicating whether disable setting the message timestamp property.
    /// </summary>
    /// <value>
    /// 	<c>true</c> if disable message timestamp; otherwise, <c>false</c>.
    /// </value>
    public bool DisableMessageTimestamp
    {
        get { return disableMessageTimestamp; }
        set { disableMessageTimestamp = value; }
    }

    /// <summary>
    /// Does nothing: the shared producer stays open until the session really closes.
    /// </summary>
    public void Close()
    {
    }

    public Task CloseAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Does nothing, like <see cref="Close"/>.
    /// </summary>
    public void Dispose()
    {
    }

    /// <summary>
    /// Returns string indicated this is a wrapped MessageProducer
    /// </summary>
    /// <returns></returns>
    public override string ToString()
    {
        return "Cached NMS MessageProducer: " + this.target;
    }
}
