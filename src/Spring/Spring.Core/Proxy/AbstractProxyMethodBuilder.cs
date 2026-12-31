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
using System.Reflection.Emit;
using Spring.Util;

namespace Spring.Proxy;

/// <summary>
/// Base class for method builders that contains common functionalities.
/// </summary>
/// <author>Bruno Baia</author>
public abstract class AbstractProxyMethodBuilder : IProxyMethodBuilder
{
    /// <summary>
    /// The type builder to use.
    /// </summary>
    protected TypeBuilder typeBuilder;

    /// <summary>
    /// The <see cref="IProxyTypeGenerator"/> implementation to use.
    /// </summary>
    protected IProxyTypeGenerator proxyGenerator;

    /// <summary>
    /// Indicates whether interfaces should be implemented explicitly.
    /// </summary>
    protected bool explicitImplementation;

    // the generic parameters of the proxy method that is being built
    private Type[] _genericArguments;

    /// <summary>
    /// Creates a new instance of the method builder.
    /// </summary>
    /// <param name="typeBuilder">The type builder to use.</param>
    /// <param name="proxyGenerator">
    /// The <see cref="IProxyTypeGenerator"/> implementation to use.
    /// </param>
    /// <param name="explicitImplementation">
    /// <see langword="true"/> if the interface is to be
    /// implemented explicitly; otherwise <see langword="false"/>.
    /// </param>
    public AbstractProxyMethodBuilder(TypeBuilder typeBuilder,
        IProxyTypeGenerator proxyGenerator, bool explicitImplementation)
    {
        this.typeBuilder = typeBuilder;
        this.proxyGenerator = proxyGenerator;
        this.explicitImplementation = explicitImplementation;
    }

    /// <summary>
    /// Dynamically builds proxy method.
    /// </summary>
    /// <param name="method">The method to proxy.</param>
    /// <param name="interfaceMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    /// <returns>
    /// The <see cref="System.Reflection.Emit.MethodBuilder"/> for the proxy method.
    /// </returns>
    public virtual MethodBuilder BuildProxyMethod(MethodInfo method, MethodInfo interfaceMethod)
    {
        MethodBuilder methodBuilder =
            DefineMethod(method, interfaceMethod, explicitImplementation);
        _genericArguments = methodBuilder.GetGenericArguments();

        ILGenerator il = methodBuilder.GetILGenerator();

        GenerateMethod(il, method, interfaceMethod);

        il.Emit(OpCodes.Ret);

        // A method of an interface gets an override whatever its name: two public methods of the proxy can have the same
        // name and signature, and the runtime would take one of them for both interfaces. But an override of an internal
        // method that its assembly doesn't show is refused, so such a method is implemented by its name.
        if (interfaceMethod != null && ProxiableInterfaces.CanOverride(interfaceMethod) &&
            (explicitImplementation || interfaceMethod.Name != method.Name || CanReferTo(interfaceMethod)))
        {
            typeBuilder.DefineMethodOverride(methodBuilder, interfaceMethod);
        }

        return methodBuilder;
    }

    // The Reflection.Emit of .NET Framework leaves the modifiers, such as that of 'in', out of its reference to a
    // generic method or to a method of a generic type, so an override would name no method.
    private static bool CanReferTo(MethodInfo interfaceMethod)
    {
#if NETFRAMEWORK
        return !(interfaceMethod.IsGenericMethod || interfaceMethod.DeclaringType.IsGenericType)
               || interfaceMethod.GetParameters().Append(interfaceMethod.ReturnParameter)
                   .All(p => p.GetRequiredCustomModifiers().Length == 0 && p.GetOptionalCustomModifiers().Length == 0);
#else
        return true;
#endif
    }

    /// <summary>
    /// Generates the IL instructions that pushes
    /// the proxy instance on stack.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    protected virtual void PushProxy(ILGenerator il)
    {
        proxyGenerator.PushProxy(il);
    }

    /// <summary>
    /// Generates the IL instructions that pushes
    /// the target instance on which calls should be delegated to.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    protected virtual void PushTarget(ILGenerator il)
    {
        proxyGenerator.PushTarget(il);
    }

    /// <summary>
    /// Defines proxy method for the target object.
    /// </summary>
    /// <param name="method">The method to proxy.</param>
    /// <param name="intfMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    /// <param name="explicitImplementation">
    /// <see langword="true"/> if the supplied <paramref name="intfMethod"/> is to be
    /// implemented explicitly; otherwise <see langword="false"/>.
    /// </param>
    /// <returns>
    /// The <see cref="System.Reflection.Emit.MethodBuilder"/> for the proxy method.
    /// </returns>
    protected virtual MethodBuilder DefineMethod(
        MethodInfo method, MethodInfo intfMethod, bool explicitImplementation)
    {
        MethodBuilder methodBuilder;
        string name;
        MethodAttributes attributes;

        if (intfMethod == null)
        {
            name = method.Name;
            attributes = MethodAttributes.Public | MethodAttributes.ReuseSlot
                                                 | MethodAttributes.HideBySig | MethodAttributes.Virtual;
        }
        else
        {
            attributes = MethodAttributes.HideBySig
                         | MethodAttributes.NewSlot | MethodAttributes.Virtual
                         | MethodAttributes.Final;

            // A method that isn't public and has another name than the interface method implements it explicitly. A
            // public one of the proxy would clash with that of another interface with the same method.
            if (ProxiableInterfaces.CanOverride(intfMethod) &&
                (explicitImplementation || !method.IsPublic && method.Name != intfMethod.Name))
            {
                name = String.Format("{0}.{1}",
                    intfMethod.DeclaringType.FullName, intfMethod.Name);
                attributes |= MethodAttributes.Private;
            }
            else
            {
                name = intfMethod.Name;
                attributes |= MethodAttributes.Public;
            }
        }

        if ((intfMethod != null && intfMethod.IsSpecialName) || method.IsSpecialName)
        {
            attributes |= MethodAttributes.SpecialName;
        }

        // Modifiers, such as those of 'in', 'init' and 'ref readonly', are part of the signature of a virtual method:
        // without them, the proxy method doesn't override or implement it.
        MethodInfo declaration = intfMethod ?? method;
        ParameterInfo[] parameters = declaration.GetParameters();
        bool copyModifiers = CanCopyModifiers(method, intfMethod);
        methodBuilder = typeBuilder.DefineMethod(name, attributes,
            method.CallingConvention, method.ReturnType,
            copyModifiers ? declaration.ReturnParameter.GetRequiredCustomModifiers() : null,
            copyModifiers ? declaration.ReturnParameter.GetOptionalCustomModifiers() : null,
            ReflectionUtils.GetParameterTypes(method.GetParameters()),
            copyModifiers ? Array.ConvertAll(parameters, p => p.GetRequiredCustomModifiers()) : null,
            copyModifiers ? Array.ConvertAll(parameters, p => p.GetOptionalCustomModifiers()) : null);

        DefineGenericParameters(methodBuilder, method);
        //DefineParameters(methodBuilder, method);

        return methodBuilder;
    }

    /// <summary>
    /// Whether a method of the class that returns by reference gets an override even where every call of it fails.
    /// </summary>
    internal virtual bool OverridesUncallableRefReturns => true;

    private bool CanCopyModifiers(MethodInfo method, MethodInfo intfMethod)
    {
#if NETFRAMEWORK
        // The Reflection.Emit of .NET Framework leaves the modifiers out of a call to a generic method, or to a method
        // of a generic type. An override of such a method would fail at every call, so there is none: the method stays
        // as it is, without advice. An AOP proxy overrides one that returns by reference all the same: left alone, a
        // proxy with ProxyTargetType would run it on itself instead of the object.
        return intfMethod != null || (method.ReturnType.IsByRef && OverridesUncallableRefReturns)
               || !(method.IsGenericMethod || method.DeclaringType.IsGenericType);
#else
        return true;
#endif
    }

    /*
    /// <summary>
    /// Defines method parameters based on proxied method metadata.
    /// </summary>
    /// <param name="methodBuilder">
    /// The <see cref="System.Reflection.Emit.MethodBuilder"/> to use.
    /// </param>
    /// <param name="method">The method to proxy.</param>
    protected void DefineParameters(MethodBuilder methodBuilder, MethodInfo method)
    {
        int n = 1;
        foreach (ParameterInfo param in method.GetParameters())
        {
            ParameterBuilder pb = methodBuilder.DefineParameter(n, param.Attributes, param.Name);
            n++;
        }
    }
    */

    /// <summary>
    /// Defines generic method parameters based on proxied method metadata.
    /// </summary>
    /// <param name="methodBuilder">
    /// The <see cref="System.Reflection.Emit.MethodBuilder"/> to use.
    /// </param>
    /// <param name="method">The method to proxy.</param>
    protected void DefineGenericParameters(MethodBuilder methodBuilder, MethodInfo method)
    {
        CopyGenericParameters(methodBuilder, method);
    }

    /// <summary>
    /// Gives a method the generic parameters of another one, with their constraints, so that it can override it.
    /// </summary>
    internal static void CopyGenericParameters(MethodBuilder methodBuilder, MethodInfo method)
    {
        if (method.IsGenericMethodDefinition)
        {
            Type[] genericArguments = method.GetGenericArguments();

            // define generic parameters
            GenericTypeParameterBuilder[] gtpBuilders =
                methodBuilder.DefineGenericParameters(ReflectionUtils.GetGenericParameterNames(genericArguments));

            // define constraints for each generic parameter
            Type[] typeArguments = method.DeclaringType.GetGenericArguments();
            for (int i = 0; i < genericArguments.Length; i++)
            {
                gtpBuilders[i].SetGenericParameterAttributes(genericArguments[i].GenericParameterAttributes);

                Type[] constraints = genericArguments[i].GetGenericParameterConstraints();
                System.Collections.Generic.List<Type> interfaces = new System.Collections.Generic.List<Type>(constraints.Length);
                foreach (Type constraint in constraints)
                {
                    Type type = InTheNewMethod(constraint, typeArguments, gtpBuilders);

                    // a type parameter goes with the interfaces, whatever it stands for
                    if (constraint.IsClass && !constraint.IsGenericParameter)
                        gtpBuilders[i].SetBaseTypeConstraint(type);
                    else
                        interfaces.Add(type);
                }

                gtpBuilders[i].SetInterfaceConstraints(interfaces.ToArray());
            }
        }
    }

    // A constraint names the type parameters of the class that declares the method, and those of the method. The new
    // method has the type arguments of that class in place of the former, and its own parameters for the latter.
    private static Type InTheNewMethod(Type type, Type[] typeArguments, Type[] methodParameters)
    {
        if (type.IsGenericParameter)
        {
            Type[] replacements = type.DeclaringMethod == null ? typeArguments : methodParameters;
            return replacements[type.GenericParameterPosition];
        }

        if (type.IsArray)
        {
            Type element = InTheNewMethod(type.GetElementType(), typeArguments, methodParameters);
            return type.GetArrayRank() == 1 ? element.MakeArrayType() : element.MakeArrayType(type.GetArrayRank());
        }

        if (!type.IsGenericType)
        {
            return type;
        }

        Type[] arguments = Array.ConvertAll(type.GetGenericArguments(), a => InTheNewMethod(a, typeArguments, methodParameters));
        return type.GetGenericTypeDefinition().MakeGenericType(arguments);
    }

    /// <summary>
    /// Generates the proxy method.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    /// <param name="interfaceMethod">
    /// The interface definition of the method, if applicable.
    /// </param>
    protected abstract void GenerateMethod(
        ILGenerator il, MethodInfo method, MethodInfo interfaceMethod);

    /// <summary>
    /// Calls target method directly.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="targetMethod">The method to invoke.</param>
    protected virtual void CallDirectTargetMethod(
        ILGenerator il, MethodInfo targetMethod)
    {
        // TODO (EE): check for null and interface type and throw NotSupportedException
        // setup target instance for CallAssertUnderstands
        PushTarget(il);
        CallAssertUnderstands(il, targetMethod, "target");

        // setup target and cast to type method is on
        PushTarget(il);
        il.Emit(OpCodes.Castclass, targetMethod.DeclaringType);

        // setup parameters for call
        ParameterInfo[] paramArray = targetMethod.GetParameters();
        for (int i = 0; i < paramArray.Length; i++)
        {
            il.Emit(OpCodes.Ldarg_S, i + 1);
        }

        // call method
        il.EmitCall(OpCodes.Callvirt, targetMethod, null);
    }

    /// <summary>
    /// Emits code to ensure that target on stack understands the method and throw a sensible exception otherwise.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to test for</param>
    /// <param name="targetName">the name of the target to be used in error messages</param>
    protected virtual void CallAssertUnderstands(ILGenerator il, MethodInfo method, string targetName)
    {
        il.Emit(OpCodes.Ldstr, targetName);
        il.Emit(OpCodes.Ldtoken, method.DeclaringType);
        il.Emit(OpCodes.Call, References.GetTypeFromHandleMethod);
        //il.Emit(OpCodes.Ldstr, string.Format("Interface method '{0}.{1}()' was not handled by any interceptor and the target does not implement this method.", method.DeclaringType.FullName, method.Name));
        il.Emit(OpCodes.Call, References.UnderstandsMethod);
    }

    /// <summary>
    /// Calls base method directly.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to proxy.</param>
    protected virtual void CallDirectBaseMethod(ILGenerator il, MethodInfo method)
    {
        // TODO (EE): check for null and interface type and throw NotSupportedException
        // setup proxy instance for CallAssertUnderstands
        PushProxy(il);
        CallAssertUnderstands(il, method, "base");

        // setup proxy and cast to type method is on
        PushProxy(il);
        il.Emit(OpCodes.Castclass, method.DeclaringType);

        // setup parameters for call
        ParameterInfo[] paramArray = method.GetParameters();
        for (int i = 0; i < paramArray.Length; i++)
        {
            il.Emit(OpCodes.Ldarg_S, i + 1);
        }

        // call method
        if (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly)
        {
            il.EmitCall(OpCodes.Call, method, null);
        }
        else
        {
            // such as the private method behind an explicit implementation of an interface
            CallThroughPointer(il, method);
        }
    }

    // A call instruction on a method that only its class may call throws MethodAccessException. A calli instruction
    // on the pointer to the method checks no access, and like the call it doesn't look for an override.
    private void CallThroughPointer(ILGenerator il, MethodInfo method)
    {
        LocalBuilder handle = il.DeclareLocal(typeof(RuntimeMethodHandle));
        PushMethodHandle(il, method);
        il.Emit(OpCodes.Stloc, handle);
        il.Emit(OpCodes.Ldloca, handle);
        il.Emit(OpCodes.Call, References.GetFunctionPointerMethod);
        il.EmitCalli(OpCodes.Calli, CallingConventions.HasThis, method.ReturnType,
            ReflectionUtils.GetParameterTypes(method.GetParameters()), null);
    }

    private void PushMethodHandle(ILGenerator il, MethodInfo method)
    {
#if NETFRAMEWORK
        // The Reflection.Emit of .NET Framework leaves the modifiers out of the token of a generic method, or of a method
        // of a generic type, and then the runtime finds no method: reflection finds it at the call instead.
        if ((method.IsGenericMethod || method.DeclaringType.IsGenericType) && HasModifiers(method))
        {
            PushMethodHandleFoundByReflection(il, method);
            return;
        }
#endif
        il.Emit(OpCodes.Ldtoken, method.IsGenericMethodDefinition ? method.MakeGenericMethod(_genericArguments) : method);
    }

#if NETFRAMEWORK
    private static bool HasModifiers(MethodInfo method)
    {
        return method.GetParameters().Append(method.ReturnParameter)
            .Any(p => p.GetRequiredCustomModifiers().Length > 0 || p.GetOptionalCustomModifiers().Length > 0);
    }

    private void PushMethodHandleFoundByReflection(ILGenerator il, MethodInfo method)
    {
        il.Emit(OpCodes.Ldtoken, method.DeclaringType);
        il.Emit(OpCodes.Call, References.GetTypeFromHandleMethod);
        il.Emit(OpCodes.Callvirt, typeof(Type).GetProperty(nameof(Type.Module)).GetGetMethod());
        il.Emit(OpCodes.Ldc_I4, method.MetadataToken);
        il.Emit(OpCodes.Callvirt, typeof(Module).GetMethod(nameof(Module.ResolveMethod), [typeof(int)]));
        MethodInfo getMethodHandle = typeof(MethodBase).GetProperty(nameof(MethodBase.MethodHandle)).GetGetMethod();
        il.Emit(OpCodes.Callvirt, getMethodHandle);

        // the method of the closed type
        il.Emit(OpCodes.Ldtoken, method.DeclaringType);
        il.Emit(OpCodes.Call, typeof(MethodBase).GetMethod(nameof(MethodBase.GetMethodFromHandle),
            [typeof(RuntimeMethodHandle), typeof(RuntimeTypeHandle)]));

        if (method.IsGenericMethodDefinition)
        {
            il.Emit(OpCodes.Castclass, typeof(MethodInfo));
            EmitMakeGenericMethod(il, _genericArguments);
        }

        il.Emit(OpCodes.Callvirt, getMethodHandle);
    }
#endif

    /// <summary>
    /// Replaces the generic method definition on the stack with the method for the type arguments of the current call.
    /// </summary>
    internal static void EmitMakeGenericMethod(ILGenerator il, Type[] genericArguments)
    {
        il.Emit(OpCodes.Ldc_I4, genericArguments.Length);
        il.Emit(OpCodes.Newarr, typeof(Type));
        for (int i = 0; i < genericArguments.Length; i++)
        {
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Ldc_I4, i);
            il.Emit(OpCodes.Ldtoken, genericArguments[i]);
            il.Emit(OpCodes.Call, References.GetTypeFromHandleMethod);
            il.Emit(OpCodes.Stelem_Ref);
        }

        il.Emit(OpCodes.Callvirt, typeof(MethodInfo).GetMethod(nameof(MethodInfo.MakeGenericMethod)));
    }

    /// <summary>
    /// Replaces a raw reference with a reference to a proxy.
    /// </summary>
    /// <remarks>
    /// <p>
    /// If the target object returns reference to itself -- 'this' --
    /// we need to treat it as a special case and return a reference
    /// to a proxy object instead.
    /// </p>
    /// <p>
    /// A method that returns by reference returns a variable of the target, which stays as it is.
    /// </p>
    /// </remarks>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="returnValue">The location of the return value.</param>
    protected virtual void ProcessReturnValue(ILGenerator il, LocalBuilder returnValue)
    {
        if (returnValue.LocalType.IsByRef)
        {
            return;
        }

        Label jmpMethodReturn = il.DefineLabel();

        // A type parameter can stand for a value type, so its value is boxed to compare references and the proxy is
        // unboxed to take its place. For a reference type, both leave the reference as it is.
        bool isTypeParameter = returnValue.LocalType.IsGenericParameter;

        // check if target method returned 'this', reference to target
        PushTarget(il);
        il.Emit(OpCodes.Ldloc, returnValue);
        if (isTypeParameter)
        {
            il.Emit(OpCodes.Box, returnValue.LocalType);
        }

        il.Emit(OpCodes.Bne_Un_S, jmpMethodReturn);

        // check if proxy can be casted to the return type
        PushProxy(il);
        il.Emit(OpCodes.Isinst, returnValue.LocalType);
        il.Emit(OpCodes.Brfalse_S, jmpMethodReturn);

        // if it did, return reference to this proxy instead
        PushProxy(il);
        if (isTypeParameter)
        {
            il.Emit(OpCodes.Unbox_Any, returnValue.LocalType);
        }

        il.Emit(OpCodes.Stloc, returnValue);

        il.MarkLabel(jmpMethodReturn);
    }

    /// <summary>
    /// Generates code that throws <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <param name="il">IL generator to use.</param>
    /// <param name="exceptionType">the type of the exception to throw</param>
    /// <param name="message">Error message to use.</param>
    protected static void EmitThrowException(ILGenerator il, Type exceptionType, string message)
    {
        ConstructorInfo NewException = exceptionType.GetConstructor(new Type[] { typeof(string) });

        il.Emit(OpCodes.Ldstr, message);
        il.Emit(OpCodes.Newobj, NewException);
        il.Emit(OpCodes.Throw);
    }
}

internal struct References
{
    // methods
    public static readonly MethodInfo GetTypeFromHandleMethod =
        typeof(Type).GetMethod("GetTypeFromHandle", new Type[] { typeof(RuntimeTypeHandle) });

    public static readonly MethodInfo UnderstandsMethod =
        typeof(AssertUtils).GetMethod("Understands", new Type[] { typeof(object), typeof(string), typeof(Type) });

    public static readonly MethodInfo GetFunctionPointerMethod =
        typeof(RuntimeMethodHandle).GetMethod(nameof(RuntimeMethodHandle.GetFunctionPointer), Type.EmptyTypes);
}