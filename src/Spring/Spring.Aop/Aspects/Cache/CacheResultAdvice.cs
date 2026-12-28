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

using System.Collections;
using System.Reflection;
using AopAlliance.Intercept;
using Spring.Caching;
using Spring.Util;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Spring.Aspects.Cache;

/// <summary>
/// Implementation of a result caching advice.
/// </summary>
/// <remarks>
/// <p>
/// This advice can be used to cache the return value of the method.
/// </p>
/// <p>
/// Parameters that determine where, how and for how long the return value
/// will be cached are retrieved from the <see cref="CacheResultAttribute"/> and/or
/// <see cref="CacheResultItemsAttribute"/> that are defined on the pointcut.
/// </p>
/// <p>
/// For a method that returns a <see cref="Task{TResult}"/> or a <see cref="ValueTask{TResult}"/>,
/// the result of the task is cached when the task has succeeded, so that a synchronous
/// method can share it. A task that fails or is cancelled leaves the cache as it was.
/// </p>
/// </remarks>
/// <seealso cref="CacheResultAttribute"/>
/// <seealso cref="CacheResultItemsAttribute"/>
/// <author>Aleksandar Seovic</author>
public class CacheResultAdvice : BaseCacheAdvice, IMethodInterceptor
{
    private sealed class CacheResultInfo(MethodInfo method, CacheResultAttribute resultInfo, CacheResultItemsAttribute[] itemInfoArray)
    {
        public readonly CacheResultAttribute ResultInfo = resultInfo;
        public readonly CacheResultItemsAttribute[] ItemInfoArray = itemInfoArray;

        /// <summary>Null if the method is synchronous.</summary>
        public readonly TaskLike TaskLike = TaskLike.For(method.ReturnType);

        /// <summary>What the method returns, or what its task gives.</summary>
        public Type ResultType => TaskLike?.ResultType ?? method.ReturnType;

        /// <summary>
        /// Another method can have stored a value under the same key, and an earlier version stored tasks.
        /// </summary>
        public bool CanReturn(object value)
        {
            return value == null
                ? ResultType == typeof(void) || !ResultType.IsValueType || Nullable.GetUnderlyingType(ResultType) != null
                : CanBeCached(value) && ResultType.IsInstanceOfType(value);
        }
    }

    private readonly ConcurrentDictionary<MethodInfo, CacheResultInfo> _cacheResultAttributeCache = new();

    private CacheResultInfo GetCacheResultInfo(MethodInfo method)
    {
        var cacheResultInfo = _cacheResultAttributeCache.GetOrAdd(method, _ =>
        {
            var resultInfo = (CacheResultAttribute) GetCustomAttribute(method, typeof(CacheResultAttribute));
            var itemInfoArray = (CacheResultItemsAttribute[]) GetCustomAttributes(method, typeof(CacheResultItemsAttribute));

            return new CacheResultInfo(method, resultInfo, itemInfoArray);
        });

        return cacheResultInfo;
    }

    /// <summary>
    /// Inner class to help cache null values.
    /// </summary>
    [Serializable]
    public sealed class NullValueMarkerType
    {
        /// <returns>true when other object is of same type.</returns>
        public override bool Equals(object obj)
        {
            return obj is NullValueMarkerType;
        }

        /// <returns>13</returns>
        public override int GetHashCode()
        {
            return 13;
        }
    }

    // NullValue
    private static readonly object NullValue = new NullValueMarkerType();

    /// <summary>
    /// Applies caching around a method invocation.
    /// </summary>
    /// <remarks>
    /// <p>
    /// This method tries to retrieve an object from the cache, using the supplied
    /// <paramref name="invocation"/> to generate a cache key. If an object is found
    /// in the cache, the cached value is returned and the method call does not
    /// proceed any further down the invocation chain.
    /// </p>
    /// <p>
    /// If object does not exist in the cache, the advised method is called (using
    /// <see cref="AopAlliance.Intercept.IJoinpoint.Proceed()"/>)
    /// and any return value is cached for the next method invocation.
    /// </p>
    /// </remarks>
    /// <param name="invocation">
    /// The method invocation that is being intercepted.
    /// </param>
    /// <returns>
    /// A cached object or the result of the
    /// <see cref="AopAlliance.Intercept.IJoinpoint.Proceed()"/> call.
    /// </returns>
    /// <exception cref="System.Exception">
    /// If any of the interceptors in the chain or the target object itself
    /// throws an exception.
    /// </exception>
    public object Invoke(IMethodInvocation invocation)
    {
        CacheResultInfo cacheResultInfo = GetCacheResultInfo(invocation.Method);
        CacheResultAttribute resultInfo = cacheResultInfo.ResultInfo;
        TaskLike taskLike = cacheResultInfo.TaskLike;

        // prepare variables for SpEL expressions
        IDictionary<string, object> vars = PrepareVariables(invocation.Method, invocation.Arguments);

        ICache cache = null;
        object resultKey = null;
        if (resultInfo != null)
        {
            AssertUtils.ArgumentNotNull(resultInfo.KeyExpression, "Key",
                "The cache attribute is missing the key definition.");

            resultKey = resultInfo.KeyExpression.GetValue(null, vars);
            cache = GetCache(resultInfo.CacheName);
            if (TryGetResult(cache, resultKey, cacheResultInfo, out object cachedValue))
            {
                return taskLike == null ? cachedValue : taskLike.ToReturnType(taskLike.FromValue(cachedValue));
            }
        }

        object returnValue = invocation.Proceed();
        if (taskLike == null)
        {
            CacheResult(returnValue, cache, resultKey, cacheResultInfo, vars);
            return returnValue;
        }

        return returnValue == null
            ? null
            : taskLike.ToReturnType(CacheResultLater(taskLike.ToTask(returnValue), cache, resultKey, cacheResultInfo, vars));
    }

    /// <summary>
    /// Looks for a result in the cache that the method can return.
    /// </summary>
    private bool TryGetResult(ICache cache, object resultKey, CacheResultInfo cacheResultInfo, out object result)
    {
        bool isLogDebugEnabled = logger.IsEnabled(LogLevel.Debug);
        string cacheName = cacheResultInfo.ResultInfo.CacheName;

        object cachedValue = cache.Get(resultKey);
        result = NullValue.Equals(cachedValue) ? null : cachedValue;

        if (cachedValue != null && cacheResultInfo.CanReturn(result))
        {
            if (isLogDebugEnabled)
            {
                logger.LogDebug("Object for key [{Key}] found in cache [{CacheName}]. Aborting invocation...", resultKey, cacheName);
            }

            return true;
        }

        if (isLogDebugEnabled)
        {
            if (cachedValue != null)
            {
                logger.LogDebug("Object for key [{Key}] was of type [{ReturnValueType}] which is not compatible with return type [{ReturnType}]. Proceeding...", resultKey, cachedValue.GetType(), cacheResultInfo.ResultType);
            }
            else
            {
                logger.LogDebug("Object for key [{Key}] was not found in cache [{CacheName}]. Proceeding...", resultKey, cacheName);
            }
        }

        return false;
    }

    /// <summary>
    /// Caches the result of an async method when its work has succeeded.
    /// </summary>
    /// <returns><paramref name="work"/>, which decides what the caller sees.</returns>
    private async Task<Task> CacheResultLater(Task work, ICache cache, object resultKey, CacheResultInfo cacheResultInfo, IDictionary<string, object> vars)
    {
        if (await TaskLike.FailureOf(work).ConfigureAwait(false) == null)
        {
            CacheResult(cacheResultInfo.TaskLike.ResultOf(work), cache, resultKey, cacheResultInfo, vars);
        }

        return work;
    }

    /// <summary>
    /// Caches a result as a whole, its items, or both, as the attributes of the method say.
    /// </summary>
    /// <param name="result">
    /// The result of the target method.
    /// </param>
    /// <param name="cache">
    /// The cache for the result as a whole. Can be <c>null</c>, in which case only the items are cached.
    /// </param>
    /// <param name="resultKey">
    /// The key of the result as a whole.
    /// </param>
    /// <param name="cacheResultInfo">
    /// The attributes of the method.
    /// </param>
    /// <param name="vars">
    /// Variables for expression evaluation.
    /// </param>
    private void CacheResult(object result, ICache cache, object resultKey, CacheResultInfo cacheResultInfo, IDictionary<string, object> vars)
    {
        CacheResultAttribute resultInfo = cacheResultInfo.ResultInfo;

        if (cache != null && CanBeCached(result) && EvalCondition(resultInfo.Condition, resultInfo.ConditionExpression, result, vars))
        {
            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug("Caching object for key [{Key}] into cache [{CacheName}].", resultKey, resultInfo.CacheName);
            }

            cache.Insert(resultKey, result ?? NullValue, resultInfo.TimeToLiveTimeSpan);
        }

        if (cacheResultInfo.ItemInfoArray.Length > 0 && result is IEnumerable items)
        {
            CacheResultItems(items, cacheResultInfo.ItemInfoArray, vars);
        }
    }

    /// <summary>
    /// A task or an async stream is work and not its result. A method can return one where its return type doesn't tell,
    /// such as <see cref="object"/>.
    /// </summary>
    private static bool CanBeCached(object value) => value == null || !TaskLike.Is(value.GetType());

    /// <summary>
    /// Caches each item from the collection returned by target method.
    /// </summary>
    /// <param name="items">
    /// A collection of items to cache.
    /// </param>
    /// <param name="itemInfoArray">
    /// Attributes specifying where and how to cache each item from the collection.
    /// </param>
    /// <param name="vars">
    /// Variables for expression evaluation.
    /// </param>
    private void CacheResultItems(IEnumerable items, CacheResultItemsAttribute[] itemInfoArray, IDictionary<string, object> vars)
    {
        foreach (CacheResultItemsAttribute itemInfo in itemInfoArray)
        {
            AssertUtils.ArgumentNotNull(itemInfo.KeyExpression, "Key",
                "The cache attribute is missing the key definition.");

            ICache cache = GetCache(itemInfo.CacheName);

            bool isDebugEnabled = logger.IsEnabled(LogLevel.Debug);

            foreach (object item in items)
            {
                if (CanBeCached(item) && EvalCondition(itemInfo.Condition, itemInfo.ConditionExpression, item, vars))
                {
                    object itemKey = itemInfo.KeyExpression.GetValue(item, vars);

                    if (isDebugEnabled)
                    {
                        logger.LogDebug("Caching collection item for key [{ItemKey}].", itemKey);
                    }

                    cache.Insert(itemKey, item ?? NullValue, itemInfo.TimeToLiveTimeSpan);
                }
            }
        }
    }
}
