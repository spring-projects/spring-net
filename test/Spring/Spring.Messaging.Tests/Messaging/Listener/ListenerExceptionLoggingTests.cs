using System.Messaging;
using FakeItEasy;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Spring.Messaging.Listener;

/// <summary>
/// The exception of a message listener shows up in the log. These tests don't need MSMQ.
/// </summary>
[TestFixture]
public class ListenerExceptionLoggingTests
{
    [Test]
    public void NonTransactionalContainerWithoutExceptionHandlerLogsTheException()
    {
        var exception = new InvalidOperationException("listener failed");

        new NonTransactionalContainer().Handle(exception);

        AssertLoggedAsError(exception);
    }

    [Test]
    public void NonTransactionalContainerLogsTheExceptionWhenTheExceptionHandlerFails()
    {
        var exception = new InvalidOperationException("listener failed");
        var handlerException = new InvalidOperationException("handler failed");
        var exceptionHandler = A.Fake<IExceptionHandler>();
        A.CallTo(() => exceptionHandler.OnException(A<Exception>._, A<Message>._)).Throws(handlerException);
        var container = new NonTransactionalContainer { ExceptionHandler = exceptionHandler };

        Assert.That(() => container.Handle(exception), Throws.Exception.SameAs(handlerException));

        AssertLoggedAsError(exception);
    }

    [Test]
    public void TransactionalContainerLogsTheExceptionWhenTheExceptionHandlerFails()
    {
        var exception = new InvalidOperationException("listener failed");
        var exceptionHandler = A.Fake<IMessageTransactionExceptionHandler>();
        A.CallTo(() => exceptionHandler.OnException(A<Exception>._, A<Message>._, A<MessageQueueTransaction>._))
            .Throws(new InvalidOperationException("handler failed"));
        var container = new TransactionalContainer { MessageTransactionExceptionHandler = exceptionHandler };

        Assert.That(container.Handle(exception), Is.EqualTo(TransactionAction.Rollback));

        AssertLoggedAsError(exception);
    }

    [Test]
    public void DistributedTxContainerLogsTheExceptionWhenTheExceptionHandlerFails()
    {
        var exception = new InvalidOperationException("listener failed");
        var handlerException = new InvalidOperationException("handler failed");
        var exceptionHandler = A.Fake<IDistributedTransactionExceptionHandler>();
        A.CallTo(() => exceptionHandler.OnException(A<Exception>._, A<Message>._)).Throws(handlerException);
        var container = new DistributedTxContainer { DistributedTransactionExceptionHandler = exceptionHandler };

        Assert.That(() => container.Handle(exception), Throws.Exception.SameAs(handlerException));

        AssertLoggedAsError(exception);
    }

    private static void AssertLoggedAsError(Exception exception) =>
        Assert.That(RecordedLogs.Entries.Where(x => x.Exception == exception).Select(x => x.Level), Does.Contain(LogLevel.Error));

    private class NonTransactionalContainer : NonTransactionalMessageListenerContainer
    {
        public void Handle(Exception exception) => HandleListenerException(exception, new Message());
    }

    private class TransactionalContainer : TransactionalMessageListenerContainer
    {
        public TransactionAction Handle(Exception exception) => HandleTransactionalListenerException(exception, new Message(), null);
    }

    private class DistributedTxContainer : DistributedTxMessageListenerContainer
    {
        public void Handle(Exception exception) => HandleDistributedTransactionListenerException(exception, new Message());
    }
}
