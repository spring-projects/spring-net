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

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using AopAlliance.Intercept;
using Spring.Aop.Framework;
using Spring.Transaction.Support;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// An AOP Alliance <see cref="AopAlliance.Intercept.IMethodInterceptor"/> providing
/// declarative transaction management using the common Spring.NET transaction infrastructure.
/// </summary>
/// <remarks>
/// <p>
/// That class contains the necessary calls into Spring.NET's underlying
/// transaction API: subclasses such as this are responsible for calling
/// superclass methods such as
/// <see cref="Spring.Transaction.Interceptor.TransactionAspectSupport.CreateTransactionIfNecessary(MethodInfo, Type) "/>
/// in the correct order, in the event of normal invocation return or an exception.
/// </p>
/// <p>
/// <see cref="Spring.Transaction.Interceptor.TransactionInterceptor"/>s are thread-safe.
/// </p>
/// <p>
/// The transaction ends when the method returns, or, for a method that returns a <see cref="Task"/> or a
/// <see cref="ValueTask"/>, with or without a result, when that task has ended. Waiting for a task takes a
/// <see cref="Spring.Data.Core.TxScopeTransactionManager"/>: with another manager, a call to such a method throws a
/// <see cref="TransactionUsageException"/>, and so does a method that returns an <see cref="IAsyncEnumerable{T}"/>.
/// The propagations <see cref="TransactionPropagation.Never"/> and <see cref="TransactionPropagation.NotSupported"/>,
/// which run the method without a transaction, allow all of them with every manager. A <c>NotSupported</c> method that
/// leaves a transaction of a <see cref="Spring.Data.Core.TxScopeTransactionManager"/> is waited for where possible, so that
/// it stays outside until its task has ended.
/// </p>
/// </remarks>
/// <author>Rod Johnson</author>
/// <author>Juergen Hoeller</author>
/// <author>Griffin Caprio (.NET)</author>
/// <author>Mark Pollack (.NET)</author>
[Serializable]
public class TransactionInterceptor : TransactionAspectSupport, IMethodInterceptor
{
    /// <summary>
    /// AOP Alliance invoke call that handles all transaction plumbing.
    /// </summary>
    /// <param name="invocation">
    /// The method that is to execute in the context of a transaction.
    /// </param>
    /// <returns>The return value from the method invocation.</returns>
    /// <exception cref="TransactionUsageException">
    /// If the method is asynchronous and its transaction could not last until its work has ended. The method has not been
    /// called then.
    /// </exception>
    public object Invoke(IMethodInvocation invocation)
    {
        // Work out the target class: may be <code>null</code>.
        // The TransactionAttributeSource should be passed the target class
        // as well as the method, which may be from an interface.
        Type targetType = (invocation.This != null) ? invocation.This.GetType() : null;

        // If the transaction attribute is null, the method is non-transactional.
        ITransactionAttribute attribute = TransactionAttributeSource.ReturnTransactionAttribute(invocation.Method, targetType);
        if (attribute == null && AopUtils.IsInheritanceAopProxy(invocation.This))
        {
            // An inheritance proxy implements the interfaces again, so its type doesn't tell which of their methods
            // those of the class implement. The class does.
            attribute = TransactionAttributeSource.ReturnTransactionAttribute(invocation.Method, targetType.BaseType);
        }

        if (attribute != null
            && TaskLike.Is(invocation.Method.ReturnType)
            && (attribute.PropagationBehavior is not (TransactionPropagation.Never or TransactionPropagation.NotSupported)
                || AsyncTransaction.WaitsOutside(TransactionManager, attribute, invocation.Method.ReturnType)))
        {
            return InvokeAsync(invocation, attribute);
        }

        TransactionInfo txnInfo = CreateTransactionIfNecessary(attribute, MethodIdentification(invocation.Method));
        object returnValue = null;

        try
        {
            // This is an around advice.
            // Invoke the next interceptor in the chain.
            // This will normally result in a target object being invoked.
            returnValue = invocation.Proceed();
        }
        catch (Exception ex)
        {
            // target invocation exception
            CompleteTransactionAfterThrowing(txnInfo, ex);
            throw;
        }
        finally
        {
            CleanupTransactionInfo(txnInfo);
        }

        CommitTransactionAfterReturning(txnInfo);
        return returnValue;
    }

    /// <summary>
    /// Runs a method in a transaction, or for <c>NotSupported</c> outside one, that ends when its task has ended.
    /// </summary>
    private object InvokeAsync(IMethodInvocation invocation, ITransactionAttribute attribute)
    {
        Type returnType = invocation.Method.ReturnType;
        if (AsyncTransaction.Obstacle(TransactionManager, attribute, returnType) is { } obstacle)
        {
            Type type = (invocation.This != null ? AopUtils.GetTargetType(invocation.This) : null) ?? invocation.Method.DeclaringType;
            throw new TransactionUsageException(
                $"The async method '{type.FullName}.{invocation.Method.Name}' cannot have a transaction: {obstacle} " +
                $"See {TaskLike.DocumentationUrl}");
        }

        TaskLike taskLike = TaskLike.For(returnType);
        TransactionInfo info = null;
        var thrownAtOnce = new StrongBox<ExceptionDispatchInfo>();
        Task<Task> work = AsyncTransaction.Run(
            () =>
            {
                info = CreateTransactionForAsyncCall(attribute, MethodIdentification(invocation.Method));
                return info.TransactionStatus;
            },
            _ => invocation.Proceed() is { } returned ? taskLike.ToTask(returned) : null,
            _ => CommitTransactionAfterReturning(info),
            (_, exception) => CompleteTransactionAfterThrowing(info, exception),
            thrownAtOnce);

        // It is over already, and there is no task to give: the method has thrown or has returned null.
        if (work.Status == TaskStatus.RanToCompletion && work.Result == null)
        {
            thrownAtOnce.Value?.Throw();
            return null;
        }

        return taskLike.ToReturnType(work);
    }
}
