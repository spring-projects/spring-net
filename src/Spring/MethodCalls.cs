using System.Reflection;
using System.Reflection.Emit;

namespace Spring;

/// <summary>
/// Emits what the call of a method needs where a call instruction can't name it. Linked into Spring.Core, which builds
/// the proxies, and into Spring.Aop, whose proxies call methods too.
/// </summary>
internal static class MethodCalls
{
    private static readonly MethodInfo s_getTypeFromHandle =
        typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle), new[] { typeof(RuntimeTypeHandle) });

    private static readonly MethodInfo s_getFunctionPointer =
        typeof(RuntimeMethodHandle).GetMethod(nameof(RuntimeMethodHandle.GetFunctionPointer), Type.EmptyTypes);

    /// <summary>
    /// Whether a call instruction, or an override, of generated code can name the method.
    /// </summary>
    /// <remarks>
    /// The Reflection.Emit of .NET Framework leaves the modifiers, such as that of 'in', out of its reference to a
    /// generic method or to a method of a generic type, so the runtime finds no such method.
    /// </remarks>
    internal static bool CanName(MethodInfo method)
    {
#if NETFRAMEWORK
        return !(method.IsGenericMethod || method.DeclaringType.IsGenericType)
               || method.GetParameters().Append(method.ReturnParameter)
                   .All(p => p.GetRequiredCustomModifiers().Length == 0 && p.GetOptionalCustomModifiers().Length == 0);
#else
        return true;
#endif
    }

    /// <summary>
    /// Calls the instance method through a pointer to it, with the instance and the arguments on the stack. It works
    /// where a call instruction throws MethodAccessException or can't name the method, and like the call it doesn't
    /// look for an override.
    /// </summary>
    /// <param name="il">The IL generator to use.</param>
    /// <param name="method">The method to call.</param>
    /// <param name="genericArguments">The generic parameters of the method that is being built.</param>
    internal static void CallThroughPointer(ILGenerator il, MethodInfo method, Type[] genericArguments)
    {
        LocalBuilder handle = il.DeclareLocal(typeof(RuntimeMethodHandle));
        PushMethodHandle(il, method, genericArguments);
        il.Emit(OpCodes.Stloc, handle);
        il.Emit(OpCodes.Ldloca, handle);
        il.Emit(OpCodes.Call, s_getFunctionPointer);
        il.EmitCalli(OpCodes.Calli, CallingConventions.HasThis, method.ReturnType,
            Array.ConvertAll(method.GetParameters(), p => p.ParameterType), null);
    }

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
            il.Emit(OpCodes.Call, s_getTypeFromHandle);
            il.Emit(OpCodes.Stelem_Ref);
        }

        il.Emit(OpCodes.Callvirt, typeof(MethodInfo).GetMethod(nameof(MethodInfo.MakeGenericMethod)));
    }

    private static void PushMethodHandle(ILGenerator il, MethodInfo method, Type[] genericArguments)
    {
#if NETFRAMEWORK
        // the token of a method that can't be named gives no method either: reflection finds it at the call instead
        if (!CanName(method))
        {
            PushMethodHandleFoundByReflection(il, method, genericArguments);
            return;
        }
#endif

        il.Emit(OpCodes.Ldtoken, method.IsGenericMethodDefinition ? method.MakeGenericMethod(genericArguments) : method);
    }

#if NETFRAMEWORK
    private static void PushMethodHandleFoundByReflection(ILGenerator il, MethodInfo method, Type[] genericArguments)
    {
        il.Emit(OpCodes.Ldtoken, method.DeclaringType);
        il.Emit(OpCodes.Call, s_getTypeFromHandle);
        il.Emit(OpCodes.Callvirt, typeof(Type).GetProperty(nameof(Type.Module)).GetGetMethod());
        il.Emit(OpCodes.Ldc_I4, method.MetadataToken);
        il.Emit(OpCodes.Callvirt, typeof(Module).GetMethod(nameof(Module.ResolveMethod), new[] { typeof(int) }));
        MethodInfo getMethodHandle = typeof(MethodBase).GetProperty(nameof(MethodBase.MethodHandle)).GetGetMethod();
        il.Emit(OpCodes.Callvirt, getMethodHandle);

        // the method of the closed type
        il.Emit(OpCodes.Ldtoken, method.DeclaringType);
        il.Emit(OpCodes.Call, typeof(MethodBase).GetMethod(nameof(MethodBase.GetMethodFromHandle),
            new[] { typeof(RuntimeMethodHandle), typeof(RuntimeTypeHandle) }));

        if (method.IsGenericMethodDefinition)
        {
            il.Emit(OpCodes.Castclass, typeof(MethodInfo));
            EmitMakeGenericMethod(il, genericArguments);
        }

        il.Emit(OpCodes.Callvirt, getMethodHandle);
    }
#endif
}
