using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Spring.Data.Core;

namespace Spring.Transaction.Support;

/// <summary>
/// A transaction that ends when the work of an async method has ended, for
/// <see cref="Spring.Transaction.Interceptor.TransactionInterceptor"/> and <see cref="TransactionTemplate"/>.
/// </summary>
internal static class AsyncTransaction
{
    /// <summary>
    /// Why a transaction of <paramref name="manager"/> with <paramref name="definition"/> can't last as long as the work
    /// of a method with this return type, and what to do instead; or null if it can. To be asked on the calling thread,
    /// before the transaction begins.
    /// </summary>
    internal static string Obstacle(IPlatformTransactionManager manager, ITransactionDefinition definition, Type returnType)
    {
        if (manager is not AbstractPlatformTransactionManager { CanFollowAsyncMethod: true } following)
        {
            if (manager is TxScopeTransactionManager)
            {
                return "the TxScopeTransactionManager was created with an ITransactionScopeAdapter, which all its transactions " +
                       "share, so overlapping calls could end each other's transaction. Create it without one, or keep the work " +
                       "synchronous.";
            }

            return $"the transaction manager '{manager?.GetType().Name}' cannot follow an async method, so the transaction would " +
                   "end before the work is done. Use TxScopeTransactionManager, which can, keep the work synchronous, or take " +
                   "the transaction off and open a System.Transactions.TransactionScope inside the method.";
        }

        if (TaskLike.For(returnType) == null)
        {
            return $"Spring cannot wait for the end of a {returnType.Name}. Return Task, Task<T>, ValueTask or ValueTask<T>, " +
                   "or keep the work synchronous.";
        }

        if (definition.AsyncFlowOption == System.Transactions.TransactionScopeAsyncFlowOption.Suppress)
        {
            return "its AsyncFlowOption is Suppress, so the transaction would be gone after an await. Leave AsyncFlowOption " +
                   "at its default, Enabled.";
        }

        if (following.TransactionSynchronization != TransactionSynchronizationState.Never)
        {
            return "TransactionSynchronization of the transaction manager is not Never. Synchronization stays on one thread, " +
                   "which an async method leaves. Set TransactionSynchronization to Never, or keep the work synchronous.";
        }

        if (TransactionSynchronizationManager.SynchronizationActive || HasThreadBoundTransaction())
        {
            return "transaction synchronization, or a transaction of another transaction manager, is bound to this thread, " +
                   "which an async method leaves at its first await. Call the method outside of it, or keep the work synchronous.";
        }

        return null;
    }

    /// <summary>
    /// Whether to wait for a <see cref="TransactionPropagation.NotSupported"/> method, because it leaves a transaction that
    /// has to stay away until its work has ended. It is never refused: without a transaction around it, or where Spring
    /// cannot wait, it runs as a method without a transaction does.
    /// </summary>
    internal static bool WaitsOutside(IPlatformTransactionManager manager, ITransactionDefinition definition, Type returnType) =>
        definition.PropagationBehavior == TransactionPropagation.NotSupported
        // Before Current, which throws between Complete and Dispose of a TransactionScope, whoever the manager is.
        && manager is AbstractPlatformTransactionManager { CanFollowAsyncMethod: true }
        && System.Transactions.Transaction.Current != null
        && Obstacle(manager, definition, returnType) == null;

    /// <summary>
    /// A transaction manager that binds the resource of its transaction to the thread marks its holder, also without
    /// synchronization, as those for ADO.NET, Hibernate, NMS and MSMQ do.
    /// </summary>
    private static bool HasThreadBoundTransaction()
    {
        return TransactionSynchronizationManager.ResourceDictionary.Values.OfType<ResourceHolderSupport>()
            .Any(holder => holder.SynchronizedWithTransaction);
    }

    /// <summary>
    /// Begins a transaction, runs the work in it, and ends it when the task of the work has ended. All of that happens in
    /// this async method, so the caller gets back what was ambient before as soon as it has the task.
    /// </summary>
    /// <param name="begin">Gets the transaction.</param>
    /// <param name="work">Starts the work. It gives its task, or null if it has none.</param>
    /// <param name="commit">Ends the transaction after work that has succeeded.</param>
    /// <param name="fail">Ends the transaction after work that has failed or was cancelled.</param>
    /// <param name="thrownAtOnce">
    /// If given, an exception that <paramref name="work"/> throws before it has a task is put here for the caller to throw,
    /// and the result is null. Without it, the exception is that of the returned task.
    /// </param>
    /// <param name="wait">False to end the transaction as soon as there is a task, as without a transaction.</param>
    /// <returns>The task of the work, to be given to <see cref="TaskLike.ToReturnType(Task{Task})"/>.</returns>
    internal static async Task<Task> Run(
        Func<ITransactionStatus> begin,
        Func<ITransactionStatus, Task> work,
        Action<ITransactionStatus> commit,
        Action<ITransactionStatus, Exception> fail,
        StrongBox<ExceptionDispatchInfo> thrownAtOnce = null,
        bool wait = true)
    {
        ITransactionStatus status = begin();
        using System.Transactions.TransactionScope joined = wait ? FlowWithJoinedTransaction(status) : null;

        Task task;
        try
        {
            task = work(status);
        }
        catch (Exception ex)
        {
            fail(status, ex);
            joined?.Complete();
            if (thrownAtOnce == null)
            {
                throw;
            }

            thrownAtOnce.Value = ExceptionDispatchInfo.Capture(ex);
            return null;
        }

        Exception failure = wait && task != null ? await TaskLike.FailureOf(task).ConfigureAwait(false) : null;
        if (failure == null)
        {
            commit(status);
        }
        else
        {
            fail(status, failure);
        }

        // Whether the transaction commits is up to its status, so this scope completes also after a failure. It rolls the
        // transaction back only if it is still open when the transaction commits, as for a joined call that isn't awaited.
        joined?.Complete();
        return task;
    }

    /// <summary>
    /// A method that joins a transaction begins no TransactionScope, and the one around it may keep the transaction on its
    /// thread, as TransactionScope does by default. A scope of the same transaction that flows takes it along after an await.
    /// </summary>
    /// <exception cref="UnexpectedRollbackException">
    /// If the transaction has ended already. The work would run outside of it after its first await.
    /// </exception>
    private static System.Transactions.TransactionScope FlowWithJoinedTransaction(ITransactionStatus status)
    {
        if (status.IsNewTransaction || System.Transactions.Transaction.Current is not { } current)
        {
            return null;
        }

        try
        {
            return new System.Transactions.TransactionScope(current, System.Transactions.TransactionScopeAsyncFlowOption.Enabled);
        }
        catch (System.Transactions.TransactionException ex)
        {
            throw new UnexpectedRollbackException("The transaction that the async method would join has already ended.", ex);
        }
    }
}
