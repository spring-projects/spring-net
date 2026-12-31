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
using System.Reflection.Emit;
using Spring.Proxy;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Base class for proxy builders that can be used
/// to create an AOP proxy for any object.
/// </summary>
/// <author>Bruno Baia</author>
public abstract class AbstractAopProxyTypeBuilder :
    AbstractProxyTypeBuilder, IAopProxyTypeGenerator
{
    /// <summary>
    /// Generates the IL instructions that pushes
    /// the target instance on which calls should be delegated to.
    /// </summary>
    /// <remarks>
    /// This default borrows a target with <see cref="ITargetSource.GetTarget"/> and emits no matching
    /// <see cref="ITargetSource.ReleaseTarget"/>. No builder in this library reaches it: the
    /// composition and decorator method builders keep the target in a local and release it themselves,
    /// and the inheritance builder overrides it. A derived builder that relies on this default with a
    /// pooled or otherwise non-static target source must release the target itself.
    /// </remarks>
    /// <param name="il">The IL generator to use.</param>
    public override void PushTarget(ILGenerator il)
    {
        PushAdvisedProxy(il);
        il.Emit(OpCodes.Ldfld, References.TargetSourceField);
        il.EmitCall(OpCodes.Callvirt, References.GetTargetMethod, null);
    }

    /// <summary>
    /// Generates the IL instructions that pushes
    /// the current <see cref="Spring.Aop.Framework.DynamicProxy.AdvisedProxy"/>
    /// instance on stack.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    public abstract void PushAdvisedProxy(ILGenerator il);

    // the configuration that the type is built for; a cache of types must tell apart what the type takes from it
    internal virtual IAdvised Advised => null;

    /// <summary>
    /// The index of the introduction that answers for the interface, or -1 if the target does.
    /// </summary>
    /// <remarks>
    /// An introduced interface brings the interfaces that it derives from. The introduction answers for one of those,
    /// unless the type of the target source implements it, or an interface that is the target's is or derives from it.
    /// </remarks>
    internal static int IntroductionOf(IAdvised advised, IDictionary<Type, object> interfaceMap, Type intf)
    {
        if (interfaceMap.TryGetValue(intf, out var mapped) && mapped is IIntroductionAdvisor introduction)
        {
            return advised.IndexOf(introduction);
        }

        // the target source's type can say less about the target than an interface that was named for it
        if (intf.IsAssignableFrom(advised.TargetSource.TargetType)
            || interfaceMap.Any(entry => entry.Value is null && intf.IsAssignableFrom(entry.Key)))
        {
            return -1;
        }

        // of several introductions that bring it, the last one, as for an interface that several name
        return interfaceMap
            .Where(entry => entry.Value is IIntroductionAdvisor && intf.IsAssignableFrom(entry.Key))
            .Select(entry => advised.IndexOf((IIntroductionAdvisor) entry.Value))
            .DefaultIfEmpty(-1)
            .Max();
    }

    /// <summary>
    /// The methods with a function pointer that a proxy which derives from the class would advise, if it could
    /// override or implement them.
    /// </summary>
    internal static MethodInfo[] MethodsLeftToTheClass(Type baseType, IEnumerable<Type> interfaces, bool declaredMembersOnly)
    {
        BindingFlags declared = declaredMembersOnly ? BindingFlags.DeclaredOnly : BindingFlags.Default;
        List<MethodInfo> methods = baseType
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | declared)
            .Where(method => IsOverridable(method) && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly)
                             && FunctionPointers.AreIn(method))
            .ToList();

        foreach (Type intf in interfaces.Where(intf => intf.IsAssignableFrom(baseType)))
        {
            InterfaceMapping mapping = baseType.GetInterfaceMap(intf);
            for (int i = 0; i < mapping.InterfaceMethods.Length; i++)
            {
                // a public virtual method of the class is one of those above
                MethodInfo method = mapping.TargetMethods[i];
                if (!mapping.InterfaceMethods[i].IsStatic && !mapping.InterfaceMethods[i].IsFinal
                    && !(IsOverridable(method) && method.IsPublic && !method.DeclaringType.IsInterface)
                    && FunctionPointers.AreIn(mapping.InterfaceMethods[i]))
                {
                    methods.Add(method);
                }
            }
        }

        return methods.ToArray();

        static bool IsOverridable(MethodInfo method) => method.IsVirtual && !method.IsFinal;
    }

    // what an advice applies to must not be missing from the proxy without a word
    internal static void RequireNoAdvice(IAdvised advised, MethodInfo[] leftToTheClass)
    {
        if (leftToTheClass.Length == 0)
        {
            return;
        }

        foreach (IAdvisor advisor in advised.Advisors)
        {
            RequireNoAdvice(advisor, leftToTheClass, advised.TargetSource.TargetType);
        }

        // advice can be added to the proxy later, too
        (advised as AdvisedSupport)?.LeaveToTheClass(leftToTheClass);
    }

    internal static void RequireNoAdvice(IAdvisor advisor, MethodInfo[] leftToTheClass, Type targetType)
    {
        if (advisor is not IPointcutAdvisor { Pointcut: var pointcut } || !pointcut.TypeFilter.Matches(targetType))
        {
            return;
        }

        MethodInfo method = leftToTheClass.FirstOrDefault(m => pointcut.MethodMatcher.Matches(m, targetType));
        if (method != null)
        {
            throw new AopConfigException(
                $"An advice applies to '{method.DeclaringType}.{method.Name}', which has a function pointer in " +
                "its signature or in a type argument of the type that declares it. A proxy can't override or implement " +
                "such a method: change the pointcut so that it doesn't match this method, put an attribute that selects " +
                "methods on the other methods instead of the class, or move this method to a class without aspects.");
        }
    }

    /// <inheritdoc />
    protected override IList GetTypeAttributes(Type type)
    {
        IList attrs = base.GetTypeAttributes(type);
        int i = 0;
        while (i < attrs.Count)
        {
            if (IsAttributeMatchingType(attrs[i], typeof(SerializableAttribute)))
            {
                attrs.RemoveAt(i);
            }
            else
            {
                i++;
            }
        }

        return attrs;
    }
}
