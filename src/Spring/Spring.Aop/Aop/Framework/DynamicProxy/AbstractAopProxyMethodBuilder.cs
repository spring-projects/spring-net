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
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using Spring.Proxy;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Base class for AOP method builders that contains common functionalities.
/// </summary>
/// <author>Aleksandar Seovic</author>
/// <author>Bruno Baia</author>
public abstract class AbstractAopProxyMethodBuilder : AbstractProxyMethodBuilder
{
    /// <summary>
    /// The <see cref="IAopProxyTypeGenerator"/> implementation to use.
    /// </summary>
    protected IAopProxyTypeGenerator aopProxyGenerator;

    /// <summary>
    /// The dictionary to cache the list of target
    /// <see cref="System.Reflection.MethodInfo"/>s.
    /// </summary>
    protected IDictionary<string, MethodInfo> targetMethods;

    /// <summary>
    /// The dictionary to cache the list of target
    /// <see cref="System.Reflection.MethodInfo"/>s defined on the proxy.
    /// </summary>
    protected IDictionary<string, MethodInfo> onProxyTargetMethods;

    // variables

    /// <summary>
    /// The local variable to store the list of method interceptors.
    /// </summary>
    protected LocalBuilder interceptors;

    /// <summary>
    /// The local variable to store the target type being proxied.
    /// </summary>
    protected LocalBuilder targetType;

    /// <summary>
    /// The local variable to store method arguments.
    /// </summary>
    protected LocalBuilder arguments;

    /// <summary>
    /// The local variable to store the return value.
    /// </summary>
    protected LocalBuilder returnValue;

    /// <summary>
    /// The local variable to store the closed generic method
    /// when the target method is generic.
    /// </summary>
    protected LocalBuilder genericTargetMethod;

    /// <summary>
    /// The local variable to store the closed generic method
    /// when the target method defined on the proxy is generic.
    /// </summary>
    protected LocalBuilder genericOnProxyTargetMethod;

    /// <summary>
    /// The field to cache the target <see cref="System.Reflection.MethodInfo"/>.
    /// </summary>
    protected FieldBuilder targetMethodCacheField;

    /// <summary>
    /// The field to cache the target <see cref="System.Reflection.MethodInfo"/>
    /// defined on the proxy.
    /// </summary>
    protected FieldBuilder onProxyTargetMethodCacheField;

    // convinience fields

    /// <summary>
    /// Indicates if the method returns a value.
    /// </summary>
    protected bool methodReturnsValue;

    // private fields

    private static Dictionary<Type, OpCode> ldindOpCodes;

    /// <summary>
    /// Records whether this call pushed the proxy on the <see cref="AopContext"/> stack
    /// (i.e. whether <c>ExposeProxy</c> was set), so that exactly the calls that pushed also pop.
    /// </summary>
    private LocalBuilder proxyExposed;

    /// <summary>
    /// The field to cache the <see cref="System.Reflection.MethodInfo"/> of the interface, for a method that the
    /// proxy can't call itself; otherwise <see langword="null"/>.
    /// </summary>
    private FieldBuilder _interfaceMethodCacheField;

    static AbstractAopProxyMethodBuilder()
    {
        ldindOpCodes = new Dictionary<Type, OpCode>();
        ldindOpCodes[typeof(sbyte)] = OpCodes.Ldind_I1;
        ldindOpCodes[typeof(short)] = OpCodes.Ldind_I2;
        ldindOpCodes[typeof(int)] = OpCodes.Ldind_I4;
        ldindOpCodes[typeof(long)] = OpCodes.Ldind_I8;
        ldindOpCodes[typeof(byte)] = OpCodes.Ldind_U1;
        ldindOpCodes[typeof(ushort)] = OpCodes.Ldind_U2;
        ldindOpCodes[typeof(uint)] = OpCodes.Ldind_U4;
        ldindOpCodes[typeof(ulong)] = OpCodes.Ldind_I8;
        ldindOpCodes[typeof(float)] = OpCodes.Ldind_R4;
        ldindOpCodes[typeof(double)] = OpCodes.Ldind_R8;
        ldindOpCodes[typeof(char)] = OpCodes.Ldind_U2;
        ldindOpCodes[typeof(bool)] = OpCodes.Ldind_I1;
    }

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
    protected AbstractAopProxyMethodBuilder(
        TypeBuilder typeBuilder, IAopProxyTypeGenerator aopProxyGenerator,
        bool explicitImplementation, IDictionary<string, MethodInfo> targetMethods)
        : this(typeBuilder, aopProxyGenerator, explicitImplementation, targetMethods, new Dictionary<string, MethodInfo>())
    {
    }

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
    /// <param name="onProxyTargetMethods">
    /// The dictionary to cache the list of target
    /// <see cref="System.Reflection.MethodInfo"/>s defined on the proxy.
    /// </param>
    protected AbstractAopProxyMethodBuilder(
        TypeBuilder typeBuilder, IAopProxyTypeGenerator aopProxyGenerator,
        bool explicitImplementation, IDictionary<string, MethodInfo> targetMethods, IDictionary<string, MethodInfo> onProxyTargetMethods)
        : base(typeBuilder, aopProxyGenerator, explicitImplementation)
    {
        this.aopProxyGenerator = aopProxyGenerator;
        this.targetMethods = targetMethods;
        this.onProxyTargetMethods = onProxyTargetMethods;
    }

    /// <summary>
    /// Generates the proxy method.
    /// </summary>
    /// <remarks>
    /// The method logic (<see cref="GenerateMethodLogic"/>) is emitted inside a try region whose
    /// finally pops the exposed proxy from the <see cref="AopContext"/> stack. An override that
    /// bypasses this method must therefore pop the proxy itself, on every path out of the call.
    /// </remarks>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    /// <param name="interfaceMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    protected override void GenerateMethod(
        ILGenerator il, MethodInfo method, MethodInfo interfaceMethod)
    {
        methodReturnsValue = (method.ReturnType != typeof(void));

        DeclareLocals(il, method);

        GenerateTargetMethodCacheField(il, method);
        GenerateOnProxyTargetMethodCacheField(il, method);
        GenerateInterfaceMethodCacheField(il, method, interfaceMethod);

        BeginMethod(il, method);

        // Everything between the push and the pop of the exposed proxy runs inside a try,
        // and the pop is in the finally, so the AopContext stack is restored even when the
        // advice chain or the target throws. The stack is empty at both ends of the region
        // and the result lives in the returnValue local, which EndMethod loads afterwards.
        il.BeginExceptionBlock();
        GenerateMethodLogic(il, method, interfaceMethod);
        il.BeginFinallyBlock();
        PopExposedProxy(il);
        il.EndExceptionBlock();

        EndMethod(il, method);
    }

    /// <summary>
    /// Generates unique method id for the cache field.
    /// </summary>
    /// <param name="method">The target method.</param>
    /// <returns>An unique method name.</returns>
    protected virtual string GenerateMethodCacheFieldId(MethodInfo method)
    {
        return "_m" + Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// Create static field that will cache target method.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The target method.</param>
    protected virtual void GenerateTargetMethodCacheField(
        ILGenerator il, MethodInfo method)
    {
        string methodId = GenerateMethodCacheFieldId(method);
        targetMethods.Add(methodId, method);

        targetMethodCacheField = typeBuilder.DefineField(methodId, typeof(MethodInfo),
            FieldAttributes.Private | FieldAttributes.Static);

        MakeGenericMethod(il, method, targetMethodCacheField, genericTargetMethod);
    }

    /// <summary>
    /// Create static field that will cache target method when defined on the proxy.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The target method.</param>
    protected virtual void GenerateOnProxyTargetMethodCacheField(
        ILGenerator il, MethodInfo method)
    {
    }

    // A method that the proxy can't call is invoked by reflection, on whatever the target is by then: by its
    // declaration in the interface, not by the method of the first target.
    private void GenerateInterfaceMethodCacheField(ILGenerator il, MethodInfo method, MethodInfo interfaceMethod)
    {
        _interfaceMethodCacheField = null;
        if (interfaceMethod == null || CanCallDirectly(method, interfaceMethod))
        {
            return;
        }

        string methodId = GenerateMethodCacheFieldId(interfaceMethod);
        targetMethods.Add(methodId, interfaceMethod);

        _interfaceMethodCacheField = typeBuilder.DefineField(methodId, typeof(MethodInfo),
            FieldAttributes.Private | FieldAttributes.Static);

        MakeGenericMethod(il, interfaceMethod, _interfaceMethodCacheField, genericOnProxyTargetMethod);
    }

    /// <summary>
    /// Create a closed generic method for the current call
    /// if target method is a generic definition.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The target method.</param>
    /// <param name="methodCacheField">
    /// The field that contains the method generic definition
    /// </param>
    /// <param name="localMethod">
    /// The local variable to store the closed generic method.
    /// </param>
    protected void MakeGenericMethod(ILGenerator il, MethodInfo method,
        FieldBuilder methodCacheField, LocalBuilder localMethod)
    {
        // if target method is a generic definition,
        // create a closed generic method for the current call.
        if (method.IsGenericMethodDefinition)
        {
            Type[] genericArgs = method.GetGenericArguments();

            LocalBuilder typeArgs = il.DeclareLocal(typeof(Type[]));

            il.Emit(OpCodes.Ldsfld, methodCacheField);

            // specify array size and create an array
            il.Emit(OpCodes.Ldc_I4, genericArgs.Length);
            il.Emit(OpCodes.Newarr, typeof(Type));
            il.Emit(OpCodes.Stloc, typeArgs);

            // populate array with type arguments
            for (int i = 0; i < genericArgs.Length; i++)
            {
                il.Emit(OpCodes.Ldloc, typeArgs);
                il.Emit(OpCodes.Ldc_I4, i);
                il.Emit(OpCodes.Ldtoken, genericArgs[i]);
                il.EmitCall(OpCodes.Call, References.GetTypeFromHandle, null);
                il.Emit(OpCodes.Stelem_Ref);
            }

            il.Emit(OpCodes.Ldloc, typeArgs);
            il.Emit(OpCodes.Callvirt, References.MakeGenericMethod);
            il.Emit(OpCodes.Stloc, localMethod);
        }
    }

    /// <summary>
    /// Generates the IL instructions that pushes
    /// the target type on stack.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    protected virtual void PushTargetType(ILGenerator il)
    {
        aopProxyGenerator.PushAdvisedProxy(il);
        il.Emit(OpCodes.Ldfld, References.TargetTypeField);
    }

    /// <summary>
    /// Generates the IL instructions that pushes
    /// the current <see cref="Spring.Aop.Framework.DynamicProxy.AdvisedProxy"/>
    /// instance on stack.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    protected virtual void PushAdvisedProxy(ILGenerator il)
    {
        aopProxyGenerator.PushAdvisedProxy(il);
    }

    /// <summary>
    /// Pushes the target <see cref="System.Reflection.MethodInfo"/> to stack.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected virtual void PushTargetMethodInfo(ILGenerator il, MethodInfo method)
    {
        if (method.IsGenericMethodDefinition)
        {
            il.Emit(OpCodes.Ldloc, genericTargetMethod);
            return;
        }

        il.Emit(OpCodes.Ldsfld, targetMethodCacheField);
    }

    /// <summary>
    /// Pushes the target <see cref="System.Reflection.MethodInfo"/> defined on the proxy to stack.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected virtual void PushOnProxyTargetMethodInfo(ILGenerator il, MethodInfo method)
    {
        FieldBuilder field = _interfaceMethodCacheField ?? onProxyTargetMethodCacheField;
        if (field != null)
        {
            if (method.IsGenericMethodDefinition)
            {
                il.Emit(OpCodes.Ldloc, genericOnProxyTargetMethod);
                return;
            }

            il.Emit(OpCodes.Ldsfld, field);
        }
        else
        {
            il.Emit(OpCodes.Ldnull);
        }
    }

    /// <summary>
    /// Creates local variable declarations.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected virtual void DeclareLocals(ILGenerator il, MethodInfo method)
    {
        interceptors = il.DeclareLocal(typeof(System.Collections.IList));
        targetType = il.DeclareLocal(typeof(Type));
        arguments = il.DeclareLocal(typeof(Object[]));
        proxyExposed = il.DeclareLocal(typeof(bool));

        if (method.IsGenericMethodDefinition)
        {
            genericTargetMethod = il.DeclareLocal(typeof(MethodInfo));
            genericOnProxyTargetMethod = il.DeclareLocal(typeof(MethodInfo));
        }

        if (methodReturnsValue)
        {
            returnValue = il.DeclareLocal(method.ReturnType);
        }

#if DEBUG && NETFRAMEWORK
            interceptors.SetLocalSymInfo("interceptors");
            targetType.SetLocalSymInfo("targetType");
            arguments.SetLocalSymInfo("arguments");

            if (method.IsGenericMethodDefinition)
            {
                genericTargetMethod.SetLocalSymInfo("genericTargetMethod");
                genericOnProxyTargetMethod.SetLocalSymInfo("genericOnProxyTargetMethod");
            }

            if (methodReturnsValue)
            {
                returnValue.SetLocalSymInfo("returnValue");
            }
#endif
    }

    /// <summary>
    /// Initializes local variables
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected virtual void BeginMethod(ILGenerator il, MethodInfo method)
    {
        // remember whether the proxy is exposed, so the pop mirrors the push
        PushAdvisedProxy(il);
        il.Emit(OpCodes.Ldfld, References.AdvisedField);
        il.EmitCall(OpCodes.Callvirt, References.ExposeProxyProperty, null);
        il.Emit(OpCodes.Stloc, proxyExposed);

        // initialize targetType
        PushTargetType(il);
        il.Emit(OpCodes.Stloc, targetType);

        // initialize interceptors
        PushAdvisedProxy(il);
        il.Emit(OpCodes.Ldloc, targetType);
        PushTargetMethodInfo(il, method);
        il.EmitCall(OpCodes.Call, References.GetInterceptorsMethod, null);
        il.Emit(OpCodes.Stloc, interceptors);

        // set current proxy to this object; this comes last, right before the protected
        // region, so nothing that can fail sits between the push and the try
        Label jmpProxyNotExposed = il.DefineLabel();
        il.Emit(OpCodes.Ldloc, proxyExposed);
        il.Emit(OpCodes.Brfalse_S, jmpProxyNotExposed);
        il.Emit(OpCodes.Ldarg_0);
        il.EmitCall(OpCodes.Call, References.PushProxyMethod, null);

        il.MarkLabel(jmpProxyNotExposed);
    }

    /// <summary>
    /// Emits the code that resets the current proxy to its old value, if this call exposed it.
    /// Runs in the finally block of the method.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    private void PopExposedProxy(ILGenerator il)
    {
        Label jmpProxyNotExposed = il.DefineLabel();

        il.Emit(OpCodes.Ldloc, proxyExposed);
        il.Emit(OpCodes.Brfalse_S, jmpProxyNotExposed);
        il.EmitCall(OpCodes.Call, References.PopProxyMethod, null);

        il.MarkLabel(jmpProxyNotExposed);
    }

    /// <summary>
    /// Generates method logic.
    /// </summary>
    /// <remarks>
    /// The emitted code runs inside try/finally regions (see <see cref="GenerateMethod"/>), so it must
    /// leave the evaluation stack empty, keep the result in the return value local, and must not
    /// emit <c>ret</c> or branch out of the region. Overrides that acquire a resource (such as the
    /// target) should release it in a finally block of their own.
    /// </remarks>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    /// <param name="interfaceMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    protected virtual void GenerateMethodLogic(
        ILGenerator il, MethodInfo method, MethodInfo interfaceMethod)
    {
        Label jmpDirectCall = il.DefineLabel();
        Label jmpEndIf = il.DefineLabel();

        bool canCallDirectly = CanCallDirectly(method, interfaceMethod);
        string obstacle = GetObstacleToInterception(method);

        // A method that can't be called directly goes through the invocation without interceptors, too: it gets there
        // by reflection. One that no invocation can carry keeps the direct call, which the runtime refuses.
        bool invokeAlways = obstacle == null && !canCallDirectly;
        if (!invokeAlways)
        {
            // check if there are any interceptors
            il.Emit(OpCodes.Ldloc, interceptors);
            il.EmitCall(OpCodes.Callvirt, References.CountProperty, null);
            il.Emit(OpCodes.Ldc_I4_0);

            // if not jump to direct call
            il.Emit(OpCodes.Ble, jmpDirectCall);
        }

        if (obstacle != null)
        {
            EmitThrowException(il, typeof(NotSupportedException),
                $"An advice applies to '{method.DeclaringType.FullName}.{method.Name}', which {obstacle}. " +
                "An interceptor works with objects: change the pointcut so that it doesn't match this method.");
        }
        else
        {
            // otherwise call Invoke and jump to method end
            CallInvoke(il, method);
            il.Emit(OpCodes.Br, jmpEndIf);
        }

        if (!invokeAlways)
        {
            // call method directly
            il.MarkLabel(jmpDirectCall);
            CallDirectProxiedMethod(il, method, interfaceMethod);
            if (methodReturnsValue)
            {
                // store return value, unboxing is not necessary because we called method directly
                il.Emit(OpCodes.Stloc, returnValue);
            }
        }

        il.MarkLabel(jmpEndIf);

        if (methodReturnsValue)
        {
            if (!method.ReturnType.IsValueType)
            {
                ProcessReturnValue(il, returnValue);
            }
        }
    }

    // whether the proxy can call the method itself where no interceptor applies
    internal virtual bool CanCallDirectly(MethodInfo method, MethodInfo interfaceMethod)
    {
        return (interfaceMethod == null || ProxiableInterfaces.CanCall(interfaceMethod))
               && MethodCalls.CanName(interfaceMethod ?? method);
    }

    // why no interceptor, which gets and returns objects, can be around the method; null if one can
    private static string GetObstacleToInterception(MethodInfo method)
    {
        if (method.ReturnType.IsByRef)
        {
            return "returns by reference";
        }

        if (IsByRefLike(method.ReturnType))
        {
            return "returns a by-ref-like type";
        }

        ParameterInfo parameter = Array.Find(method.GetParameters(), p => IsByRefLike(p.ParameterType));
        if (parameter != null)
        {
            return $"has the parameter '{parameter.Name}' of a by-ref-like type";
        }

        // an object can't carry a pointer either
        return method.ReturnType.IsPointer || Array.Exists(method.GetParameters(), p => IsPointer(p.ParameterType))
            ? "uses a pointer"
            : null;

        static bool IsPointer(Type type) => (type.IsByRef ? type.GetElementType() : type).IsPointer;
    }

    private static bool IsByRefLike(Type type)
    {
#if NETFRAMEWORK
        // .NET Framework has no by-ref-like types: it boxes them like other structs
        return false;
#else
        if (type.IsByRef)
        {
            type = type.GetElementType();
        }

        // netstandard2.0 has no Type.IsByRefLike
        return type.IsValueType && type.GetCustomAttributesData().Any(
            a => a.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute");
#endif
    }

    /// <summary>
    /// Calls method using Invoke
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected virtual void CallInvoke(ILGenerator il, MethodInfo method)
    {
        ParameterInfo[] parameters = method.GetParameters();

        SetupMethodArguments(il, method, parameters);

        PushAdvisedProxy(il);

        // setup parameters for call
        il.Emit(OpCodes.Ldarg_0); // proxy
        PushTarget(il); // target
        il.Emit(OpCodes.Ldloc, targetType); // target type
        PushTargetMethodInfo(il, method); // method
        PushOnProxyTargetMethodInfo(il, method); // method defined on proxy
        il.Emit(OpCodes.Ldloc, arguments); // args
        il.Emit(OpCodes.Ldloc, interceptors); // interceptors

        // call Invoke
        il.EmitCall(OpCodes.Call, References.InvokeMethod, null);

        // process return value
        if (methodReturnsValue)
        {
            EmitUnboxIfNeeded(il, method.ReturnType);
            il.Emit(OpCodes.Stloc, returnValue);
        }
        else
        {
            il.Emit(OpCodes.Pop);
        }

        // process byRef arguments
        for (int i = 0; i < parameters.Length; i++)
        {
            // the method can't write an 'in' argument, which can be a readonly variable of the caller
            if (parameters[i].ParameterType.IsByRef &&
                Array.IndexOf(parameters[i].GetRequiredCustomModifiers(), typeof(InAttribute)) < 0)
            {
                il.Emit(OpCodes.Ldarg_S, i + 1);
                il.Emit(OpCodes.Ldloc, arguments);
                il.Emit(OpCodes.Ldc_I4_S, i);
                il.Emit(OpCodes.Ldelem_Ref);
                Type type = parameters[i].ParameterType.GetElementType();
                EmitUnboxIfNeeded(il, type);
                EmitStoreValueIndirect(il, type);
            }
        }
    }

    /// <summary>
    /// Setup proxied method arguments.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    /// <param name="parameters">The method's parameters.</param>
    protected void SetupMethodArguments(
        ILGenerator il, MethodInfo method, ParameterInfo[] parameters)
    {
        if (parameters.Length > 0)
        {
            // specify array size and create an array
            il.Emit(OpCodes.Ldc_I4, parameters.Length);
            il.Emit(OpCodes.Newarr, typeof(Object));
            il.Emit(OpCodes.Stloc, arguments);

            // populate array with params
            for (int i = 0; i < parameters.Length; i++)
            {
                Type type = parameters[i].ParameterType;

                il.Emit(OpCodes.Ldloc, arguments);
                il.Emit(OpCodes.Ldc_I4, i);
                il.Emit(OpCodes.Ldarg_S, i + 1);

                // setup byRef arguments
                if (type.IsByRef)
                {
                    type = type.GetElementType();
                    EmitLoadValueIndirect(il, type);
                }

                if (type.IsValueType || type.IsGenericParameter)
                {
                    il.Emit(OpCodes.Box, type);
                }

                il.Emit(OpCodes.Stelem_Ref);
            }
        }
        else
        {
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Stloc, arguments);
        }
    }

    /// <summary>
    /// Calls proxied method directly.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    /// <param name="interfaceMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    protected abstract void CallDirectProxiedMethod(
        ILGenerator il, MethodInfo method, MethodInfo interfaceMethod);

    /// <summary>
    /// Ends method by loading the return value, if appropriate.
    /// </summary>
    /// <remarks>
    /// This runs after the try/finally regions, which have already popped the exposed proxy from
    /// the <see cref="AopContext"/> stack. It must not emit <c>ret</c>; the caller does.
    /// </remarks>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected virtual void EndMethod(ILGenerator il, MethodInfo method)
    {
        // the exposed proxy has already been reset in the finally block (see GenerateMethod)
        if (methodReturnsValue)
        {
            il.Emit(OpCodes.Ldloc, returnValue);
        }
    }

    /// <summary>
    /// Emits MSIL instructions to load a value of the specified <paramref name="type"/>
    /// onto the evaluation stack indirectly.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="type">The type of the value.</param>
    protected static void EmitLoadValueIndirect(ILGenerator il, Type type)
    {
        if (type.IsGenericParameter)
        {
            // it can stand for a value type, and ldobj loads a reference too
            il.Emit(OpCodes.Ldobj, type);
        }
        else if (type.IsValueType)
        {
            if (type == typeof(int)) il.Emit(OpCodes.Ldind_I4);
            else if (type == typeof(uint)) il.Emit(OpCodes.Ldind_U4);
            else if (type == typeof(char)) il.Emit(OpCodes.Ldind_I2);
            else if (type == typeof(bool)) il.Emit(OpCodes.Ldind_I1);
            else if (type == typeof(float)) il.Emit(OpCodes.Ldind_R4);
            else if (type == typeof(double)) il.Emit(OpCodes.Ldind_R8);
            else if (type == typeof(short)) il.Emit(OpCodes.Ldind_I2);
            else if (type == typeof(ushort)) il.Emit(OpCodes.Ldind_U2);
            else if (type == typeof(long) || type == typeof(ulong)) il.Emit(OpCodes.Ldind_I8);
            else il.Emit(OpCodes.Ldobj, type);
        }
        else
        {
            il.Emit(OpCodes.Ldind_Ref);
        }
    }

    /// <summary>
    /// Emit MSIL instructions to store a value of the specified <paramref name="type"/>
    /// at a supplied address.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="type">The type of the value.</param>
    protected static void EmitStoreValueIndirect(ILGenerator il, Type type)
    {
        if (type.IsGenericParameter)
        {
            il.Emit(OpCodes.Stobj, type);
        }
        else if (type.IsValueType)
        {
            if (type.IsEnum) EmitStoreValueIndirect(il, Enum.GetUnderlyingType(type));
            else if (type == typeof(int)) il.Emit(OpCodes.Stind_I4);
            else if (type == typeof(short)) il.Emit(OpCodes.Stind_I2);
            else if (type == typeof(long) || type == typeof(ulong)) il.Emit(OpCodes.Stind_I8);
            else if (type == typeof(char)) il.Emit(OpCodes.Stind_I2);
            else if (type == typeof(bool)) il.Emit(OpCodes.Stind_I1);
            else if (type == typeof(float)) il.Emit(OpCodes.Stind_R4);
            else if (type == typeof(double)) il.Emit(OpCodes.Stind_R8);
            else il.Emit(OpCodes.Stobj, type);
        }
        else
        {
            il.Emit(OpCodes.Stind_Ref);
        }
    }

    /// <summary>
    /// Emits MSIL instructions to convert an <see cref="object"/> to the supplied <paramref name="type"/>:
    /// a value type is unboxed, a reference type is cast.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="type">The type specified in the instruction.</param>
    protected static void EmitUnboxIfNeeded(ILGenerator il, Type type)
    {
        // an object is never a pointer or a reference to a variable
        if (!type.IsPointer && !type.IsByRef)
        {
            il.Emit(OpCodes.Unbox_Any, type); // for a class, the same as Castclass
        }
    }
}

internal struct References
{
    // fields
    public static readonly FieldInfo AdvisedField =
        typeof(AdvisedProxy).GetField("m_advised", BindingFlags.Instance | BindingFlags.Public);

    public static readonly FieldInfo TargetTypeField =
        typeof(AdvisedProxy).GetField("m_targetType", BindingFlags.Instance | BindingFlags.Public);

    public static readonly FieldInfo IntroductionsField =
        typeof(AdvisedProxy).GetField("m_introductions", BindingFlags.Instance | BindingFlags.Public);

    public static readonly FieldInfo TargetSourceField =
        typeof(AdvisedProxy).GetField("m_targetSource", BindingFlags.Instance | BindingFlags.Public);

    // constructors
    public static readonly ConstructorInfo BaseCompositionAopProxyConstructor =
        typeof(BaseCompositionAopProxy).GetConstructor(new Type[] { typeof(IAdvised) });

    public static readonly ConstructorInfo BaseCompositionAopProxySerializationConstructor =
        typeof(BaseCompositionAopProxy).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
            new Type[] { typeof(SerializationInfo), typeof(StreamingContext) },
            null);

    public static readonly ConstructorInfo AdvisedProxyConstructor =
        typeof(AdvisedProxy).GetConstructor(new Type[] { typeof(IAdvised), typeof(IAopProxy) });

    public static readonly ConstructorInfo AdvisedProxySerializationConstructor =
        typeof(AdvisedProxy).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
            new Type[] { typeof(SerializationInfo), typeof(StreamingContext) },
            null);

    public static readonly ConstructorInfo ObjectConstructor =
        typeof(Object).GetConstructor(Type.EmptyTypes);

    // methods
    public static readonly MethodInfo PushProxyMethod =
        typeof(AopContext).GetMethod("PushProxy", BindingFlags.Static | BindingFlags.Public, null, new Type[] { typeof(Object) }, null);

    public static readonly MethodInfo PopProxyMethod =
        typeof(AopContext).GetMethod("PopProxy", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);

    public static readonly MethodInfo InvokeMethod =
        typeof(AdvisedProxy).GetMethod("Invoke", BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(Object), typeof(Object), typeof(Type), typeof(MethodInfo), typeof(MethodInfo), typeof(Object[]), typeof(System.Collections.IList) }, null);

    public static readonly MethodInfo GetInterceptorsMethod =
        typeof(AdvisedProxy).GetMethod("GetInterceptors", BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(Type), typeof(MethodInfo) }, null);

    public static readonly MethodInfo GetTargetMethod =
        typeof(ITargetSource).GetMethod("GetTarget", Type.EmptyTypes);

    public static readonly MethodInfo GetReleaseTargetMethod =
        typeof(ITargetSource).GetMethod("ReleaseTarget", BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(Object) }, null);

    public static readonly MethodInfo ReleaseTargetAfterMethod =
        typeof(AdvisedProxy).GetMethod("ReleaseTargetAfter", BindingFlags.Instance | BindingFlags.Public);

    public static readonly MethodInfo GetTypeMethod =
        typeof(Object).GetMethod("GetType", Type.EmptyTypes);

    public static readonly MethodInfo GetTypeFromHandle =
        typeof(Type).GetMethod("GetTypeFromHandle", new Type[] { typeof(RuntimeTypeHandle) });

    public static readonly MethodInfo MakeGenericMethod =
        typeof(MethodInfo).GetMethod("MakeGenericMethod", new Type[] { typeof(Type[]) });

    public static readonly MethodInfo DisposeMethod =
        typeof(IDisposable).GetMethod("Dispose", Type.EmptyTypes);

    public static readonly MethodInfo AddSerializationValue =
        typeof(SerializationInfo).GetMethod("AddValue", new Type[] { typeof(string), typeof(object) });

    public static readonly MethodInfo GetSerializationValue =
        typeof(SerializationInfo).GetMethod("GetValue", new Type[] { typeof(string), typeof(Type) });

    // properties
    public static readonly MethodInfo ExposeProxyProperty =
        typeof(IAdvised).GetProperty("ExposeProxy", typeof(Boolean)).GetGetMethod();

    public static readonly MethodInfo CountProperty =
        typeof(System.Collections.ICollection).GetProperty("Count", typeof(Int32)).GetGetMethod();
}
