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
using Microsoft.Extensions.Logging;
using Spring.Aop.Framework;
using Spring.Core;
using Spring.Proxy;
using Spring.Util;

namespace Spring.Transaction.Interceptor;

/// <summary>
/// Abstract implementation of
/// <see cref="Spring.Transaction.Interceptor.ITransactionAttributeSource"/>
/// that caches attributes for methods, and implements a default fallback policy.
/// </summary>
/// <remarks>
/// <p>
/// The default fallback policy applied by this class is:
/// <list type="numbered">
/// <item>
/// <description>most specific method</description>
/// </item>
/// <item>
/// <description>target class attribute</description>
/// </item>
/// <item>
/// <description>declaring method: the method of the interface that the method implements</description>
/// </item>
/// <item>
/// <description>declaring class: the interface that declares that method</description>
/// </item>
/// </list>
/// </p>
/// <p>
/// Defaults to using class's transaction attribute if none is associated
/// with the target method. Any transaction attribute associated with the
/// target method completely overrides a class transaction attribute.
/// An attribute on the class or its method in turn overrides those of its interfaces.
/// </p>
/// <p>
/// A method that isn't public also takes the attribute of a public method with the same name and parameters,
/// and of the class that declares that one, before that of its own class.
/// </p>
/// <p>
/// An attribute on a class or on an interface applies to the methods that this type
/// declares itself, not to the ones that it inherits.
/// </p>
/// <p>
/// The attributes of an interface that a proxy can't implement, because it is not visible to it,
/// are ignored with a warning.
/// </p>
/// <p>
/// This implementation caches attributes by method after they are first used.
/// If it's ever desirable to allow dynamic changing of transaction attributes
/// (unlikely) caching could be made configurable. Caching is desirable because
/// of the cost of evaluating rollback rules.
/// </p>
/// </remarks>
/// <author>Rod Johnson</author>
/// <author>Griffin Caprio (.NET)</author>
/// <author>Mark Pollack (.NET)</author>
public abstract class AbstractFallbackTransactionAttributeSource : ITransactionAttributeSource
{
    /// <summary>
    /// Cache of <see cref="ITransactionAttribute"/>s, keyed by method and target class.
    /// The value is null for a method without a transaction, so that we don't need to look again.
    /// </summary>
    private readonly Dictionary<(MethodInfo Method, Type TargetType), ITransactionAttribute> _transactionAttributeCache = new();

    /// <summary>
    /// Whether an interface, or one of its methods, has a transaction attribute.
    /// Most have none, and then the methods that implement them need not be looked up.
    /// Guarded by the lock on <see cref="_transactionAttributeCache"/>.
    /// </summary>
    private readonly Dictionary<Type, bool> _transactionalInterfaces = new();

    /// <summary>
    /// Creates a new instance of the
    /// <see cref="Spring.Transaction.Interceptor.AbstractFallbackTransactionAttributeSource"/>
    /// class.
    /// </summary>
    /// <remarks>
    /// <p>
    /// This is an <see langword="abstract"/> class, and as such exposes no public constructors.
    /// </p>
    /// </remarks>
    protected AbstractFallbackTransactionAttributeSource()
    {
    }

    /// <summary>
    /// Subclasses should implement this to return all attributes for this method.
    /// May return null.
    /// </summary>
    /// <remarks>
    /// We need all because of the need to analyze rollback rules.
    /// </remarks>
    /// <param name="method">The method to retrieve attributes for.</param>
    /// <returns>The transactional attributes associated with the method.</returns>
    protected abstract Attribute[] FindAllAttributes(MethodInfo method);

    /// <summary>
    /// Subclasses should implement this to return all attributes for this class.
    /// May return null.
    /// </summary>
    /// <param name="targetType">
    /// The <see cref="System.Type"/> to retrieve attributes for.
    /// </param>
    /// <returns>
    /// All attributes associated with the supplied <paramref name="targetType"/>.
    /// </returns>
    protected abstract Attribute[] FindAllAttributes(Type targetType);

    /// <summary>
    /// Return the transaction attribute for this method invocation.
    /// </summary>
    /// <remarks>
    /// Defaults to the class's transaction attribute if no method
    /// attribute is found
    /// </remarks>
    /// <param name="method">method for the current invocation. Can't be null</param>
    /// <param name="targetType">target class for this invocation. May be null.</param>
    /// <returns><see cref="ITransactionAttribute"/> for this method, or null if the method is non-transactional</returns>
    public ITransactionAttribute ReturnTransactionAttribute(MethodInfo method, Type targetType)
    {
        lock (_transactionAttributeCache)
        {
            if (!_transactionAttributeCache.TryGetValue((method, targetType), out ITransactionAttribute transactionAttribute))
            {
                transactionAttribute = ComputeTransactionAttribute(method, targetType);
                _transactionAttributeCache.Add((method, targetType), transactionAttribute);
            }

            return transactionAttribute;
        }
    }

    /// <summary>
    /// Whether the type implements a method of an interface explicitly, and that method has a transaction.
    /// </summary>
    internal bool HasExplicitlyImplementedTransaction(Type targetType)
    {
        // A proxy copies the attributes of the methods that it implements. It must not get a proxy of its own for them.
        if (!CanMapInterfaces(targetType) || AopUtils.IsAopProxyType(targetType))
        {
            return false;
        }

        foreach (Type implemented in targetType.GetInterfaces())
        {
            foreach (MethodInfo method in targetType.GetInterfaceMap(implemented).TargetMethods)
            {
                // Looked up for an interface that the proxy can't implement, too: that logs the warning.
                if (method is { IsPublic: false, IsStatic: false }
                    && ReturnTransactionAttribute(method, targetType) != null
                    && IsVisibleToProxy(implemented))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Return the transaction attribute, given this set of attributes
    /// attached to a method or class. Return null if it's not transactional.
    /// </summary>
    /// <remarks>
    /// Protected rather than private as subclasses may want to customize
    /// how this is done: for example, returning a
    /// <see cref="Spring.Transaction.Interceptor.ITransactionAttribute"/>
    /// affected by the values of other attributes.
    /// This implementation takes into account
    /// <see cref="Spring.Transaction.Interceptor.RollbackRuleAttribute"/>s, if
    /// the TransactionAttribute is a RuleBasedTransactionAttribute.
    /// </remarks>
    /// <param name="attributes">
    /// Attributes attached to a method or class. May be null, in which case a null
    /// <see cref="Spring.Transaction.Interceptor.ITransactionAttribute"/> will be returned.
    /// </param>
    /// <returns>
    /// The <see cref="ITransactionAttribute"/> configured transaction attribute, or null
    /// if none was found.
    /// </returns>
    protected virtual ITransactionAttribute FindTransactionAttribute(Attribute[] attributes)
    {
        if (null == attributes)
        {
            return null;
        }

        ITransactionAttribute transactionAttribute = null;
        foreach (Attribute currentAttribute in attributes)
        {
            transactionAttribute = currentAttribute as ITransactionAttribute;
            if (null != transactionAttribute)
            {
                break;
            }
        }

        if (transactionAttribute is RuleBasedTransactionAttribute ruleBasedTransactionAttribute)
        {
            var rollbackRules = new List<RollbackRuleAttribute>();
            foreach (Attribute currentAttribute in attributes)
            {
                if (currentAttribute is RollbackRuleAttribute rollbackRuleAttribute)
                {
                    rollbackRules.Add(rollbackRuleAttribute);
                }
            }

            ruleBasedTransactionAttribute.RollbackRules = rollbackRules;
            return ruleBasedTransactionAttribute;
        }

        return transactionAttribute;
    }

    private ITransactionAttribute ComputeTransactionAttribute(MethodInfo method, Type targetType)
    {
        MethodInfo specificMethod = GetSpecificMethod(method, targetType);
        ITransactionAttribute transactionAttribute = GetTransactionAttribute(specificMethod);
        if (transactionAttribute == null && !specificMethod.IsPublic)
        {
            transactionAttribute = GetAttributeOfPublicMethod(method, specificMethod, targetType);
        }

        transactionAttribute ??= GetTransactionAttribute(specificMethod.DeclaringType);
        if (transactionAttribute != null)
        {
            return transactionAttribute;
        }

        List<MethodInfo> interfaceMethods = GetInterfaceMethods(specificMethod, targetType);
        if (method.DeclaringType.IsInterface && !interfaceMethods.Contains(method))
        {
            interfaceMethods.Add(method);
        }

        interfaceMethods.RemoveAll(interfaceMethod => !CanBeProxied(interfaceMethod));

        foreach (MethodInfo interfaceMethod in interfaceMethods)
        {
            transactionAttribute = GetTransactionAttribute(interfaceMethod);
            if (transactionAttribute != null)
            {
                return transactionAttribute;
            }
        }

        foreach (MethodInfo interfaceMethod in interfaceMethods)
        {
            transactionAttribute = GetTransactionAttribute(interfaceMethod.DeclaringType);
            if (transactionAttribute != null)
            {
                return transactionAttribute;
            }
        }

        return null;
    }

    /// <summary>
    /// The method of the target type that a call to the method runs, or the method itself when there is none.
    /// </summary>
    private static MethodInfo GetSpecificMethod(MethodInfo method, Type targetType)
    {
        if (targetType == null)
        {
            return method;
        }

        if (method.DeclaringType.IsInterface
            && CanMapInterfaces(targetType)
            && Array.IndexOf(targetType.GetInterfaces(), method.DeclaringType) >= 0)
        {
            // The name isn't enough: the implementation may be explicit, beside a public method of the same name.
            InterfaceMapping map = targetType.GetInterfaceMap(method.DeclaringType);
            int index = Array.FindIndex(map.InterfaceMethods, m => IsSameMethod(m, method));
            return (index < 0 ? null : map.TargetMethods[index]) ?? method;
        }

        return FindPublicMethod(method, targetType) ?? method;
    }

    /// <summary>
    /// The public method of the target type with the name and the parameters of the method, or null if there is none.
    /// </summary>
    private static MethodInfo FindPublicMethod(MethodInfo method, Type targetType)
    {
        ParameterInfo[] parameters = method.GetParameters();

        ComposedCriteria searchCriteria = new ComposedCriteria();
        searchCriteria.Add(new MethodNameMatchCriteria(method.Name));
        searchCriteria.Add(new MethodParametersCountCriteria(parameters.Length));
        searchCriteria.Add(new MethodGenericArgumentsCountCriteria(method.GetGenericArguments().Length));
        searchCriteria.Add(new MethodParametersCriteria(ReflectionUtils.GetParameterTypes(parameters)));

        MemberInfo[] matchingMethods = targetType.FindMembers(
            MemberTypes.Method,
            BindingFlags.Instance | BindingFlags.Public,
            new MemberFilter(new CriteriaMemberFilter().FilterMemberByCriteria),
            searchCriteria);

        return matchingMethods.Length == 1 ? (MethodInfo) matchingMethods[0] : null;
    }

    /// <summary>
    /// The attribute of the public method that stands for one that isn't public: it has the name and the parameters
    /// of the implemented method of the interface. The method that the compiler adds, to implement an interface with
    /// a method of a base class in another assembly, gets the attribute of that method this way.
    /// </summary>
    private ITransactionAttribute GetAttributeOfPublicMethod(MethodInfo method, MethodInfo specificMethod, Type targetType)
    {
        if (!CanMapInterfaces(targetType))
        {
            return null;
        }

        // A proxy asks about the implementing method, not about the one of the interface.
        IEnumerable<MethodInfo> interfaceMethods = method.DeclaringType.IsInterface
            ? [method]
            : GetImplementedMethods(specificMethod, targetType, targetType.GetInterfaces());
        foreach (MethodInfo interfaceMethod in interfaceMethods)
        {
            if (FindPublicMethod(interfaceMethod, targetType) is { } publicMethod
                && (GetTransactionAttribute(publicMethod) ?? GetTransactionAttribute(publicMethod.DeclaringType)) is { } attribute)
            {
                return attribute;
            }
        }

        return null;
    }

    private static bool IsVisibleToProxy(Type type)
    {
        return ReflectionUtils.IsTypeVisible(type, DynamicProxyManager.ASSEMBLY_NAME);
    }

    /// <summary>
    /// Whether a proxy can implement the interface of the method. Warns about an attribute that is ignored because not.
    /// </summary>
    private bool CanBeProxied(MethodInfo interfaceMethod)
    {
        Type declaringType = interfaceMethod.DeclaringType;
        if (IsVisibleToProxy(declaringType))
        {
            return true;
        }

        if (GetTransactionAttribute(interfaceMethod) != null || GetTransactionAttribute(declaringType) != null)
        {
            LogManager.GetLogger(typeof(AbstractFallbackTransactionAttributeSource)).LogWarning(
                "The transaction attribute for {InterfaceName}.{MethodName} is ignored, because a proxy can't implement " +
                "an interface that is not visible to it. Put the attribute on the class or its method, or make the interface public",
                declaringType.FullName, interfaceMethod.Name);
        }

        return false;
    }

    /// <summary>
    /// The methods that the method implements for the target type, of the interfaces with a transaction
    /// attribute. An interface comes before the ones that it extends.
    /// </summary>
    private List<MethodInfo> GetInterfaceMethods(MethodInfo method, Type targetType)
    {
        if (!CanMapInterfaces(targetType))
        {
            return new List<MethodInfo>();
        }

        IEnumerable<Type> interfaces = targetType.GetInterfaces()
            .Where(IsTransactionalInterface)
            .OrderByDescending(type => type.GetInterfaces().Length)
            .ThenBy(type => type.FullName, StringComparer.Ordinal);
        return GetImplementedMethods(method, targetType, interfaces).ToList();
    }

    /// <summary>
    /// The methods of the interfaces that the method implements for the target type.
    /// </summary>
    private static IEnumerable<MethodInfo> GetImplementedMethods(MethodInfo method, Type targetType, IEnumerable<Type> interfaces)
    {
        foreach (Type implemented in interfaces)
        {
            InterfaceMapping map = targetType.GetInterfaceMap(implemented);
            for (int i = 0; i < map.TargetMethods.Length; i++)
            {
                MethodInfo target = map.TargetMethods[i];
                if (target != null && IsSameMethod(target, method))
                {
                    yield return map.InterfaceMethods[i];
                }
            }
        }
    }

    private bool IsTransactionalInterface(Type type)
    {
        // The attributes are the same for every construction of a generic interface.
        Type definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        if (!_transactionalInterfaces.TryGetValue(definition, out bool transactional))
        {
            transactional = GetTransactionAttribute(definition) != null
                            || definition.GetMethods().Any(method => GetTransactionAttribute(method) != null);
            _transactionalInterfaces.Add(definition, transactional);
        }

        return transactional;
    }

    /// <summary>
    /// Whether <see cref="Type.GetInterfaceMap"/> works: it throws for an interface, for the generic
    /// interfaces of an array and for an open generic type.
    /// </summary>
    private static bool CanMapInterfaces(Type targetType)
    {
        return targetType is { IsInterface: false, IsArray: false, ContainsGenericParameters: false };
    }

    /// <summary>
    /// Whether two methods are the same one, or override the same one. The type they were asked from and
    /// the type arguments of a generic method, which make them unequal, don't count.
    /// </summary>
    private static bool IsSameMethod(MethodInfo first, MethodInfo second)
    {
        first = GetBaseDefinition(first);
        second = GetBaseDefinition(second);
        return first.MetadataToken == second.MetadataToken
               && first.Module == second.Module
               && first.DeclaringType == second.DeclaringType;
    }

    private static MethodInfo GetBaseDefinition(MethodInfo method)
    {
        return (method.IsGenericMethod ? method.GetGenericMethodDefinition() : method).GetBaseDefinition();
    }

    private ITransactionAttribute GetTransactionAttribute(MethodInfo method)
    {
        return FindTransactionAttribute(FindAllAttributes(method));
    }

    private ITransactionAttribute GetTransactionAttribute(Type type)
    {
        return FindTransactionAttribute(FindAllAttributes(type));
    }
}
