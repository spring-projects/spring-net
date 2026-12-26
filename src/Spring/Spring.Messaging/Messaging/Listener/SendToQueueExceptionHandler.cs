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

using Microsoft.Extensions.Logging;

namespace Spring.Messaging.Listener;

/// <summary>
/// Keeps track of the Message's Id property in memory with a count of how many times an
/// exception has occurred. If that count is greater than the handler's MaxRetry count it
/// will be sent to another queue using the provided MessageQueueTransaction. The queue to
/// send the message to is specified via the property MessageQueueObjectName. That queue has to be
/// transactional. When it doesn't take the message, the message stays in the queue it came from and
/// the next failure tries to send it again.
/// </summary>
public class SendToQueueExceptionHandler : AbstractSendToQueueExceptionHandler, IMessageTransactionExceptionHandler
{
    private static readonly ILogger LOG = LogManager.GetLogger(typeof(SendToQueueExceptionHandler));

    // what MSMQ returns for a message without a correlation id
    private static readonly string s_noCorrelationId = Guid.Empty + @"\0";

    private string[] messageAlreadyProcessedExceptionNames;

    /// <summary>
    /// Gets or sets the exception anmes that indicate the message has already
    /// been processed.  If the exception thrown matches one of these names then
    /// the returned TransactionAction is Commit to remove it from the queue.
    /// </summary>
    /// <remarks>The name test is thrownException.GetType().Name.IndexOf(exceptionName) >= 0</remarks>
    /// <value>The message already processed exception types.</value>
    public string[] MessageAlreadyProcessedExceptionNames
    {
        set { messageAlreadyProcessedExceptionNames = value; }
        get { return messageAlreadyProcessedExceptionNames; }
    }

    /// <summary>
    /// Called when an exception is thrown during listener processing under the
    /// scope of a <see cref="MessageQueueTransaction"/>.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="message">The message.</param>
    /// <param name="messageQueueTransaction">The message queue transaction.</param>
    /// <returns>
    /// An action indicating if the caller should commit or rollback the
    /// <see cref="MessageQueueTransaction"/>
    /// </returns>
    public TransactionAction OnException(Exception exception, Message message,
        MessageQueueTransaction messageQueueTransaction)
    {
        if (IsMessageAlreadyProcessedException(exception))
        {
            return TransactionAction.Commit;
        }

        string messageId = message.Id;
        lock (messageMapMonitor)
        {
            MessageStats messageStats = CountFailure(messageId);
            LOG.LogWarning("Message Error Count = [{MessageErrorCount}] for message id = [{MessageId}]", messageStats.Count, messageId);

            if (messageStats.Count > MaxRetry)
            {
                LOG.LogInformation("Maximum number of redelivery attempts exceeded for message id = [{MessageId}]", messageId);
                TransactionAction action = SendMessageToQueue(message, messageQueueTransaction);
                if (action == TransactionAction.Commit)
                {
                    ForgetFailures(messageId);
                }

                return action;
            }
            else
            {
                LOG.LogWarning("Rolling back delivery of message id [{MessageId}]", messageId);
                return TransactionAction.Rollback;
            }
        }
    }

    /// <summary>
    /// Determines whether this exception was already processed.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>
    /// 	<c>true</c> if the exception was already processed; otherwise, <c>false</c>.
    /// </returns>
    protected virtual bool IsMessageAlreadyProcessedException(Exception exception)
    {
        if (MessageAlreadyProcessedExceptionNames != null)
        {
            foreach (string exceptionName in MessageAlreadyProcessedExceptionNames)
            {
                if (exception.GetType().Name.IndexOf(exceptionName) >= 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Sends the message to queue.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="messageQueueTransaction">The message queue transaction.</param>
    /// <returns>
    /// TransactionAction.Commit when the queue has taken the message; TransactionAction.Rollback, after
    /// logging why, when it hasn't.
    /// </returns>
    protected virtual TransactionAction SendMessageToQueue(Message message,
        MessageQueueTransaction messageQueueTransaction)
    {
        MessageQueue mq = MessageQueueFactory.CreateMessageQueue(MessageQueueObjectName);
        if (DiscardsTransactionalMessages(mq, LOG))
        {
            LOG.LogError("Could not send message with id = [{MessageId}] to queue [{Path}], which is not transactional.  The message stays in the queue it came from", message.Id, mq.Path);
            return TransactionAction.Rollback;
        }

        try
        {
            LOG.LogInformation("Sending message with id = [{MessageId}] to queue [{Path}].", message.Id, mq.Path);

            ProcessExceptionalMessage(message);
            mq.Send(message, messageQueueTransaction);
        }
        catch (Exception e)
        {
            LOG.LogError(e, "Could not send message with id = [{MessageId}] to queue [{Path}].  The message stays in the queue it came from", message.Id, mq.Path);
            return TransactionAction.Rollback;
        }

        return TransactionAction.Commit;
    }

    /// <summary>
    /// Template method called before the message that caused the exception is
    /// send to another queue.  The default behavior is to set the CorrelationId
    /// to the current message's Id value for tracking purposes, when the message
    /// has none or the read filter of its queue left it out.  Subclasses
    /// can use other means, perhaps using the AppSpecific field or modifying the
    /// body of the message to a known shared format that keeps track of
    /// the full 'lifecycle' of the message as it goes from queue-to-queue.
    /// </summary>
    /// <param name="message">The message.</param>
    protected virtual void ProcessExceptionalMessage(Message message)
    {
        string correlationId = null;
        try
        {
            correlationId = message.CorrelationId;
        }
        catch (InvalidOperationException)
        {
            // the read filter of the queue leaves it out
        }

        if (correlationId == null || correlationId == s_noCorrelationId)
        {
            message.CorrelationId = message.Id;
        }
    }
}

internal class MessageStats
{
    private int count;

    public LinkedListNode<string> Node { get; set; }

    public int Count
    {
        get { return count; }
        set { count = value; }
    }
}
