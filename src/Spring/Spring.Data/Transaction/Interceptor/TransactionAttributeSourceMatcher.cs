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
using Spring.Aop.Support;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// Decides for the transaction pointcuts whether a method has a transaction.
/// </summary>
internal static class TransactionAttributeSourceMatcher
{
    /// <summary>
    /// Whether the method has a transaction, or stands for the explicitly implemented methods of the type.
    /// </summary>
    /// <remarks>
    /// An auto proxy creator makes a proxy when the pointcut matches one of the <em>public</em> methods of
    /// a class. A method that implements an interface explicitly isn't among them, so a class with
    /// transactions on such methods only would get no proxy. <see cref="object.GetType"/> answers for them:
    /// every class has it, and it can't be intercepted, so that the answer adds no transaction to a call.
    /// </remarks>
    public static bool Matches(ITransactionAttributeSource source, MethodInfo method, Type targetType)
    {
        if (source.ReturnTransactionAttribute(method, targetType) != null)
        {
            return true;
        }

        return source is AbstractFallbackTransactionAttributeSource attributes
               && method.DeclaringType == typeof(object)
               && method.Name == nameof(GetType)
               && attributes.HasExplicitlyImplementedTransaction(targetType);
    }
}
