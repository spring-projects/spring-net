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
