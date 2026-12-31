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

using System.Reflection;
using System.Runtime.CompilerServices;
using Spring.Proxy;
using Spring.Util;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Default implementation of the
/// <see cref="Spring.Aop.Framework.IAopProxyFactory"/> interface,
/// either creating a decorator-based dynamic proxy or
/// a composition-based dynamic proxy.
/// </summary>
/// <remarks>
/// <p>
/// Creates a decorator-base proxy if one the following is true :
/// - the "ProxyTargetType" property is set
/// - no interfaces have been specified
/// - a composition-based proxy could implement none of the interfaces, but a subclass of the target can,
///   because they have static abstract or internal members that the target class implements
/// </p>
/// <p>
/// In general, specify "ProxyTargetType" to enforce a decorator-based proxy,
/// or specify one or more interfaces to use a composition-based proxy.
/// </p>
/// </remarks>
/// <author>Rod Johnson</author>
/// <author>Aleksandar Seovic (.NET)</author>
/// <author>Bruno Baia (.NET)</author>
/// <author>Erich Eichinger (.NET)</author>
/// <seealso cref="Spring.Aop.Framework.IAopProxyFactory"/>
[Serializable]
public class DefaultAopProxyFactory : AbstractAopProxyFactory
{
    // for each proxy type that derives from the class of the target, what it leaves to that class
    private static readonly ConditionalWeakTable<Type, MethodInfo[]> s_leftToTheClass = new();

    /// <summary>
    /// Force transient assemblies to be resolvable by <see cref="Assembly.Load(string)"/>.
    /// </summary>
    static DefaultAopProxyFactory()
    {
        SystemUtils.RegisterLoadedAssemblyResolver();
    }

    /// <summary>
    /// Creates an actual proxy instance based on the supplied <paramref name="advisedSupport"/>
    /// </summary>
    /// <param name="advisedSupport"></param>
    /// <returns></returns>
    /// <exception cref="AopConfigException">
    /// If the proxy can't implement an interface that was named, or that is introduced.
    /// </exception>
    protected override IAopProxy DoCreateAopProxyInstance(AdvisedSupport advisedSupport)
    {
        if (advisedSupport.ProxyType == null)
        {
            Type targetType = advisedSupport.TargetSource.TargetType;
            RequireImplementable(advisedSupport, advisedSupport.ProxyTargetType ? targetType : null);

            IProxyTypeBuilder typeBuilder;
            if ((advisedSupport.ProxyTargetType) ||
                (advisedSupport.Interfaces.Count == 0) ||
                OnlyASubclassHas(advisedSupport.Interfaces, targetType))
            {
                typeBuilder = new DecoratorAopProxyTypeBuilder(advisedSupport);
            }
            else
            {
                typeBuilder = new CompositionAopProxyTypeBuilder(advisedSupport);
            }

            advisedSupport.ProxyType = BuildProxyType(typeBuilder);
            advisedSupport.ProxyConstructor = advisedSupport.ProxyType.GetConstructor(new Type[] { typeof(IAdvised) });
        }

        // for every proxy: the type can be another configuration's, and advisors can have been added
        RequireNoAdviceOnWhatIsLeftToTheClass(advisedSupport);

        return (IAopProxy) advisedSupport.ProxyConstructor.Invoke(new object[] { advisedSupport });
    }

    private static bool OnlyASubclassHas(IList<Type> interfaces, Type targetType)
    {
        return targetType is { IsClass: true }
               && ProxiableInterfaces.Of(interfaces).Count == 0
               && ProxiableInterfaces.Of(interfaces, targetType).Count > 0;
    }

    private static void RequireNoAdviceOnWhatIsLeftToTheClass(AdvisedSupport advised)
    {
        Type proxyType = advised.ProxyType;
        if (typeof(BaseCompositionAopProxy).IsAssignableFrom(proxyType))
        {
            return;
        }

        if (!s_leftToTheClass.TryGetValue(proxyType, out MethodInfo[] methods))
        {
            methods = s_leftToTheClass.GetValue(proxyType, _ => AbstractAopProxyTypeBuilder.MethodsLeftToTheClass(
                proxyType.BaseType, ProxiableInterfaces.Of(advised.Interfaces, proxyType.BaseType), false));
        }

        AbstractAopProxyTypeBuilder.RequireNoAdvice(advised, methods);
    }

    // What the caller asked for must not be missing from the proxy without a word.
    private static void RequireImplementable(AdvisedSupport advised, Type baseType)
    {
        List<Type> proxied = ProxiableInterfaces.Of(advised.Interfaces, baseType);
        Type missing = advised.NamedInterfaces
            .Concat(advised.Introductions.SelectMany(introduction => introduction.Interfaces))
            .FirstOrDefault(intf => !proxied.Contains(intf) && ProxiableInterfaces.IsWanted(intf));
        if (missing != null)
        {
            throw new AopConfigException(
                $"The proxy can't implement '{missing}': this interface, or one that it derives from, has a static abstract " +
                "or an internal member, which a proxy of interfaces has nothing to implement with. A proxy that derives " +
                "from the class has it when the class implements the interface: set ProxyTargetType, or don't name the " +
                "interface.");
        }
    }

    /// <summary>
    /// Generates the proxy type.
    /// </summary>
    /// <param name="typeBuilder">
    /// The <see cref="Spring.Proxy.IProxyTypeBuilder"/> to use
    /// </param>
    /// <returns>The generated proxy class.</returns>
    protected virtual Type BuildProxyType(IProxyTypeBuilder typeBuilder)
    {
        return typeBuilder.BuildProxyType();
    }
}
