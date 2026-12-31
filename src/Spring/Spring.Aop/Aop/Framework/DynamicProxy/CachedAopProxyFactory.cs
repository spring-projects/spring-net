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

using System.Text;
using System.Collections;
using Microsoft.Extensions.Logging;
using Spring.Proxy;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Implementation of the <see cref="Spring.Aop.Framework.IAopProxyFactory"/>
/// interface that caches the AOP proxy <see cref="System.Type"/> instance.
/// </summary>
/// <remarks>
/// <p>
/// Caches against a key based on :
/// - the base type
/// - the target type
/// - the interfaces to proxy, and which introduction, if any, answers each of them
/// - whether the target's attributes are copied
/// - whether the proxy can be serialized
/// </p>
/// </remarks>
/// <author>Bruno Baia</author>
/// <author>Erich Eichinger</author>
/// <seealso cref="Spring.Aop.Framework.DynamicProxy.DefaultAopProxyFactory"/>
/// <seealso cref="Spring.Aop.Framework.IAopProxyFactory"/>
[Serializable]
public class CachedAopProxyFactory : DefaultAopProxyFactory
{
    /// <summary>
    /// The shared <see cref="ILogger"/> instance for this class.
    /// </summary>
    private static readonly ILogger<CachedAopProxyFactory> logger = LogManager.GetLogger<CachedAopProxyFactory>();

    private static readonly Hashtable typeCache = new Hashtable();

    /// <summary>
    /// Returns the number of proxy types in the cache
    /// </summary>
    public static int CountCachedTypes
    {
        get { return typeCache.Count; }
    }

    /// <summary>
    /// Clears the type cache
    /// </summary>
    public static void ClearCache()
    {
        lock (typeCache)
        {
            typeCache.Clear();
        }
    }

    /// <summary>
    /// Creates a new instance
    /// </summary>
    public CachedAopProxyFactory()
    {
    }

    /// <summary>
    /// Generates the proxy type and caches the <see cref="System.Type"/>
    /// instance against the base type and the interfaces to proxy.
    /// </summary>
    /// <param name="typeBuilder">
    /// The <see cref="Spring.Proxy.IProxyTypeBuilder"/> to use
    /// </param>
    /// <returns>The generated or cached proxy class.</returns>
    protected override Type BuildProxyType(IProxyTypeBuilder typeBuilder)
    {
        ProxyTypeCacheKey cacheKey = new ProxyTypeCacheKey(typeBuilder);
        Type proxyType = null;
        lock (typeCache)
        {
            proxyType = typeCache[cacheKey] as Type;
            if (proxyType == null)
            {
                proxyType = typeBuilder.BuildProxyType();
                typeCache[cacheKey] = proxyType;
            }
            else
            {
                logger.LogDebug("AOP proxy type found in cache for {CacheKey}", cacheKey);
            }
        }

        return proxyType;
    }

    /// <summary>
    /// Uniquely identifies a proxytype in the cache
    /// </summary>
    private sealed class ProxyTypeCacheKey
    {
        private sealed class HashCodeComparer : IComparer<Type>
        {
            public int Compare(Type x, Type y)
            {
                return x.GetHashCode().CompareTo(y.GetHashCode());
            }
        }

        private static HashCodeComparer interfaceComparer = new HashCodeComparer();

        private Type baseType;
        private Type targetType;
        private List<Type> interfaceTypes;
        private bool proxyTargetAttributes;
        private int[] introductions = [];
        private bool serializable;

        public ProxyTypeCacheKey(IProxyTypeBuilder typeBuilder)
        {
            baseType = typeBuilder.BaseType;
            targetType = typeBuilder.TargetType;
            interfaceTypes = new List<Type>(typeBuilder.Interfaces);
            interfaceTypes.Sort(interfaceComparer); // sort by GetHashcode()? to have a defined order
            proxyTargetAttributes = typeBuilder.ProxyTargetAttributes;

            IAdvised advised = (typeBuilder as AbstractAopProxyTypeBuilder)?.Advised;
            if (advised != null)
            {
                IDictionary<Type, object> interfaceMap = advised.InterfaceMap;
                introductions = interfaceTypes
                    .Select(intf => AbstractAopProxyTypeBuilder.IntroductionOf(advised, interfaceMap, intf))
                    .ToArray();
                serializable = advised.IsSerializable;
            }
        }

        public override bool Equals(object obj)
        {
            if (this == obj)
            {
                return true;
            }

            ProxyTypeCacheKey proxyTypeCacheKey = obj as ProxyTypeCacheKey;
            if (proxyTypeCacheKey == null)
            {
                return false;
            }

            if (!Equals(targetType, proxyTypeCacheKey.targetType))
            {
                return false;
            }

            if (!Equals(baseType, proxyTypeCacheKey.baseType))
            {
                return false;
            }

            return interfaceTypes.SequenceEqual(proxyTypeCacheKey.interfaceTypes)
                   && introductions.SequenceEqual(proxyTypeCacheKey.introductions)
                   && proxyTargetAttributes == proxyTypeCacheKey.proxyTargetAttributes
                   && serializable == proxyTypeCacheKey.serializable;
        }

        public override int GetHashCode()
        {
            int result = baseType.GetHashCode();
            result = 29 * result + targetType.GetHashCode();
            for (int i = 0; i < interfaceTypes.Count; i++)
            {
                result = 29 * result + interfaceTypes[i].GetHashCode();
            }

            foreach (int introduction in introductions)
            {
                result = 29 * result + introduction;
            }

            result = 29 * result + proxyTargetAttributes.GetHashCode();
            result = 29 * result + serializable.GetHashCode();
            return result;
        }

        public override string ToString()
        {
            StringBuilder buffer = new StringBuilder();
            buffer.Append("baseType=" + baseType + "; ");
            buffer.Append("targetType=" + targetType + "; ");
            buffer.Append("interfaceTypes=[");
            foreach (Type intf in interfaceTypes)
            {
                buffer.Append(intf + ";");
            }

            buffer.Append("]; ");
            buffer.Append("introductions=[" + string.Join(";", introductions) + "]; ");
            buffer.Append("proxyTargetAttributes=" + proxyTargetAttributes + "; ");
            buffer.Append("serializable=" + serializable + "; ");
            return buffer.ToString();
        }
    }
}
