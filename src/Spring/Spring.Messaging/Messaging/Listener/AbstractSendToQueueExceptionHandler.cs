using System.Collections;
using Microsoft.Extensions.Logging;
using Spring.Context;
using Spring.Messaging.Core;
using Spring.Messaging.Support;
using Spring.Objects.Factory;

namespace Spring.Messaging.Listener;

/// <summary>
/// Provides common functionality to exception handlers that will send the exceptional message to
/// another queue.
/// </summary>
/// <remarks>Allows for setting of MaxRetry limit and contains an internal dictionary to keep track
/// of the Message Ids of messages.  The failures are counted in memory, for the 10,000 messages that
/// failed last.
/// </remarks>
/// <author>Mark Pollack</author>
public abstract class AbstractSendToQueueExceptionHandler : IInitializingObject, IApplicationContextAware
{
    // nothing tells a handler that a message has succeeded, so the number of counts is limited
    private const int MaxCountedMessages = 10_000;

    // the ids of the counted messages, the one that failed longest ago first
    private readonly LinkedList<string> _failedMessageIds = new LinkedList<string>();

    private int maxRetry = 5;

    private IMessageQueueFactory messageQueueFactory;
    private string messageQueueObjectName;
    private IApplicationContext applicationContext;

    /// <summary>
    /// Synchronization object for access to messageMap protected variable
    /// </summary>
    protected object messageMapMonitor = new object();

    /// <summary>
    /// In-memory storage to keep track of Message Ids that have been already processed.
    /// </summary>
    protected IDictionary messageMap = new Hashtable();

    /// <summary>
    /// Gets or sets the maximum retry count to reattempt processing of a message that has thrown
    /// an exception
    /// </summary>
    /// <value>The max retry count.</value>
    public int MaxRetry
    {
        get { return maxRetry; }
        set { maxRetry = value; }
    }

    /// <summary>
    /// Gets or sets the message queue factory.
    /// </summary>
    /// <value>The message queue factory.</value>
    public IMessageQueueFactory MessageQueueFactory
    {
        get { return messageQueueFactory; }
        set { messageQueueFactory = value; }
    }

    /// <summary>
    /// Gets or sets the name of the message queue object to send the message that cannot be
    /// processed successfully after MaxRetry delivery attempts.
    /// </summary>
    /// <value>The name of the message queue object.</value>
    public string MessageQueueObjectName
    {
        get { return messageQueueObjectName; }
        set { messageQueueObjectName = value; }
    }

    /// <summary>
    /// Gets or sets the <see cref="Spring.Context.IApplicationContext"/> that this
    /// object runs in.
    /// </summary>
    /// <remarks>
    /// <p>
    /// Normally this call will be used to initialize the object.
    /// </p>
    /// <p>
    /// Invoked after population of normal object properties but before an
    /// init callback such as
    /// <see cref="Spring.Objects.Factory.IInitializingObject"/>'s
    /// <see cref="Spring.Objects.Factory.IInitializingObject.AfterPropertiesSet"/>
    /// or a custom init-method. Invoked after the setting of any
    /// <see cref="Spring.Context.IResourceLoaderAware"/>'s
    /// <see cref="Spring.Context.IResourceLoaderAware.ResourceLoader"/>
    /// property.
    /// </p>
    /// </remarks>
    /// <exception cref="Spring.Context.ApplicationContextException">
    /// In the case of application context initialization errors.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If thrown by any application context methods.
    /// </exception>
    /// <exception cref="Spring.Objects.Factory.ObjectInitializationException"/>
    public IApplicationContext ApplicationContext
    {
        get { return applicationContext; }
        set { applicationContext = value; }
    }

    /// <summary>
    /// Counts a failure of the message.  Call it while holding <see cref="messageMapMonitor"/>.
    /// </summary>
    private protected MessageStats CountFailure(string messageId)
    {
        MessageStats stats = (MessageStats) messageMap[messageId];
        if (stats == null)
        {
            stats = new MessageStats();
            messageMap[messageId] = stats;
        }
        else if (stats.Node != null)
        {
            _failedMessageIds.Remove(stats.Node);
        }

        stats.Node = _failedMessageIds.AddLast(messageId);
        stats.Count++;

        if (_failedMessageIds.Count > MaxCountedMessages)
        {
            LinkedListNode<string> oldest = _failedMessageIds.First;
            _failedMessageIds.RemoveFirst();
            // a subclass may have removed the id from the map, and it may have been counted anew since
            if (messageMap[oldest.Value] is MessageStats current && current.Node == oldest)
            {
                messageMap.Remove(oldest.Value);
            }
        }

        return stats;
    }

    /// <summary>
    /// Forgets the failures of the message.  Call it while holding <see cref="messageMapMonitor"/>.
    /// </summary>
    private protected void ForgetFailures(string messageId)
    {
        if (messageMap[messageId] is MessageStats { Node: not null } stats)
        {
            _failedMessageIds.Remove(stats.Node);
        }

        messageMap.Remove(messageId);
    }

    /// <summary>
    /// MSMQ discards a message that is sent in a transaction to a queue that isn't transactional,
    /// without an exception.
    /// </summary>
    private protected bool DiscardsTransactionalMessages(MessageQueue queue, ILogger log)
    {
        // MSMQ can't always be asked about a queue on another computer.  RemoteQueueIsTransactional is false
        // unless it is set, so only its being set says something.
        string factoryName = ObjectFactoryUtils.FactoryObjectPrefix + messageQueueObjectName;
        if (applicationContext != null
            && applicationContext.ContainsObject(messageQueueObjectName)
            && applicationContext.IsTypeMatch(factoryName, typeof(MessageQueueFactoryObject))
            && applicationContext.GetObject(factoryName) is MessageQueueFactoryObject { RemoteQueue: true, RemoteQueueIsTransactional: true })
        {
            return false;
        }

        try
        {
            // a MessageQueue remembers the answer, so ask a new one: the queue may have been created again since
            using MessageQueue current = new MessageQueue(queue.Path);
            return !current.Transactional;
        }
        catch (Exception e)
        {
            log.LogWarning(e, "Could not find out whether queue [{Path}] is transactional.  If it is not, MSMQ discards a message that is sent to it, without an error.  For a transactional queue on another computer, set RemoteQueue and RemoteQueueIsTransactional on its MessageQueueFactoryObject", queue.Path);
            return false;
        }
    }

    /// <summary>
    /// Ensure that the MessageQueueObject name is set and creates a
    /// <see cref="DefaultMessageQueueFactory"/> if no <see cref="IMessageQueueFactory"/>
    /// is specified.
    /// </summary>
    /// <remarks>Will attempt to create an instance of the DefaultMessageQueue to detect early
    /// any configuraiton errors.</remarks>
    /// <exception cref="System.Exception">
    /// In the event of misconfiguration (such as the failure to set a
    /// required property) or if initialization fails.
    /// </exception>
    public virtual void AfterPropertiesSet()
    {
        if (MessageQueueObjectName == null)
        {
            throw new ArgumentException("The DefaultMessageQueueObjectName property has not been set.");
        }

        if (messageQueueFactory == null)
        {
            DefaultMessageQueueFactory mqf = new DefaultMessageQueueFactory();
            mqf.ApplicationContext = applicationContext;
            messageQueueFactory = mqf;
        }

        //Create an instance so we can 'fail-fast' if there isn't an DefaultMessageQueue unde
        MessageQueue mq = MessageQueueFactory.CreateMessageQueue(messageQueueObjectName);
    }
}
