/*
 * Copyright © 2002-2011 the original author or authors.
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
using System.Reflection.Emit;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// <see cref="Spring.Proxy.IProxyMethodBuilder"/> implementation
/// that delegates method calls to target object.
/// </summary>
/// <author>Aleksandar Seovic</author>
/// <author>Bruno Baia</author>
public class TargetAopProxyMethodBuilder : AbstractAopProxyMethodBuilder
{
    /// <summary>
    /// The local variable to store the target instance.
    /// </summary>
    protected LocalBuilder target;

    // GenericParameterAttributes.AllowByRefLike, which netstandard2.0 and .NET Framework don't have
    private const GenericParameterAttributes AllowByRefLike = (GenericParameterAttributes) 0x20;

    // For a method that can return work that goes on: whether the call has handed the target over to
    // AdvisedProxy.ReleaseTargetAfter. Null for any other method.
    private LocalBuilder _targetHandedOver;

    /// <summary>
    /// Creates a new instance of the method builder.
    /// </summary>
    /// <param name="typeBuilder">The type builder to use.</param>
    /// <param name="aopProxyGenerator">
    /// The <see cref="IAopProxyTypeGenerator"/> implementation to use.
    /// </param>
    /// <param name="explicitImplementation">
    /// <see langword="true"/> if the interface is to be
    /// implemented explicitly; otherwise <see langword="false"/>.
    /// </param>
    /// <param name="targetMethods">
    /// The dictionary to cache the list of target
    /// <see cref="System.Reflection.MethodInfo"/>s.
    /// </param>
    public TargetAopProxyMethodBuilder(TypeBuilder typeBuilder,
        IAopProxyTypeGenerator aopProxyGenerator, bool explicitImplementation, IDictionary<string, MethodInfo> targetMethods)
        : base(typeBuilder, aopProxyGenerator, explicitImplementation, targetMethods)
    {
    }

    /// <summary>
    /// Creates local variable declarations.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected override void DeclareLocals(ILGenerator il, MethodInfo method)
    {
        base.DeclareLocals(il, method);
        target = il.DeclareLocal(typeof(object));
        _targetHandedOver = CanReturnWork(method.ReturnType) ? il.DeclareLocal(typeof(bool)) : null;

#if DEBUG && NETFRAMEWORK
        target.SetLocalSymInfo("target");
#endif
    }

    /// <summary>
    /// Generates the IL instructions that pushes
    /// the target instance on which calls should be delegated to.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    protected override void PushTarget(ILGenerator il)
    {
        il.Emit(OpCodes.Ldloc, target);
    }

    /// <summary>
    /// Generates method logic.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    /// <param name="interfaceMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    protected override void GenerateMethodLogic(
        ILGenerator il, MethodInfo method, MethodInfo interfaceMethod)
    {
        PushAdvisedProxy(il);
        il.Emit(OpCodes.Ldfld, References.TargetSourceField);
        il.EmitCall(OpCodes.Callvirt, References.GetTargetMethod, null);
        il.Emit(OpCodes.Stloc, target);

        // The target has been borrowed (it may come from a pool), so it must go back
        // on every path out of the invocation, including when the advice chain or the
        // target method throws. The evaluation stack is empty at both ends of the
        // protected region, results live in locals (returnValue, arguments), and
        // BeginExceptionBlock/EndExceptionBlock emit the required 'leave' instructions.
        il.BeginExceptionBlock();

        base.GenerateMethodLogic(il, method, interfaceMethod);

        if (_targetHandedOver != null)
        {
            // the method has returned; its work may go on, and the target stays borrowed until that has ended
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Stloc, _targetHandedOver);

            PushAdvisedProxy(il);
            il.Emit(OpCodes.Ldloc, returnValue);
            PushTarget(il);
            il.EmitCall(OpCodes.Callvirt, References.ReleaseTargetAfterMethod.MakeGenericMethod(method.ReturnType), null);
            il.Emit(OpCodes.Stloc, returnValue);
        }

        il.BeginFinallyBlock();

        Label released = il.DefineLabel();
        if (_targetHandedOver != null)
        {
            il.Emit(OpCodes.Ldloc, _targetHandedOver);
            il.Emit(OpCodes.Brtrue_S, released);
        }

        PushAdvisedProxy(il);
        il.Emit(OpCodes.Ldfld, References.TargetSourceField);
        PushTarget(il);
        il.EmitCall(OpCodes.Callvirt, References.GetReleaseTargetMethod, null);

        il.MarkLabel(released);
        il.EndExceptionBlock();
    }

    // A caller of a generic method chooses what a type parameter stands for, so ReleaseTargetAfter looks at it when the
    // method is called. A type parameter that can stand for a ref struct can't be a type argument of that method.
    private static bool CanReturnWork(Type returnType)
    {
        return returnType.IsGenericParameter
            ? (returnType.GenericParameterAttributes & AllowByRefLike) == 0
            : TaskLike.IsAwaitable(returnType);
    }

    /// <summary>
    /// Calls proxied method directly.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    /// <param name="interfaceMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    protected override void CallDirectProxiedMethod(
        ILGenerator il, MethodInfo method, MethodInfo interfaceMethod)
    {
        if (interfaceMethod != null)
            CallDirectTargetMethod(il, interfaceMethod);
        else
            CallDirectTargetMethod(il, method);
    }
}
