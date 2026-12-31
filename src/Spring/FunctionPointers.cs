using System.Reflection;

namespace Spring;

/// <summary>
/// Knows the methods with a function pointer in their signature. Reflection.Emit can't write one, so a proxy can't
/// override or implement such a method. Linked into Spring.Core and Spring.Aop, which build the proxies.
/// </summary>
internal static class FunctionPointers
{
#if !NET && !NETFRAMEWORK
    // netstandard2.0 has no Type.IsFunctionPointer, which .NET 8 added
    private static readonly PropertyInfo s_isFunctionPointer = typeof(Type).GetProperty("IsFunctionPointer");
#endif

    /// <summary>
    /// Whether the method or constructor takes or returns a function pointer, or a type that is made of one, or the
    /// method is declared by such a type.
    /// </summary>
    internal static bool AreIn(MethodBase method)
    {
        IEnumerable<Type> types = method.GetParameters().Select(parameter => parameter.ParameterType);
        if (method is MethodInfo { ReturnType: var returnType, DeclaringType: var declaringType })
        {
            // a proxy that overrides, implements or calls the method names the type that declares it
            types = types.Append(returnType).Append(declaringType);
        }

#if NETFRAMEWORK
        // reflection shows a function pointer as an IntPtr: only the signature tells a bare one apart
        return types.Any(AreIn)
               || types.Any(MentionsIntPtr) && SignatureHasOne(method.Module.ResolveSignature(method.MetadataToken));
#else
        return types.Any(AreIn);
#endif
    }

    /// <summary>
    /// Whether the type is made of a function pointer, such as an array of them or a generic type of such an array.
    /// </summary>
    internal static bool AreIn(Type type)
    {
        if (type.IsGenericType)
        {
            return type.GetGenericArguments().Any(AreIn);
        }

        if (type.HasElementType)
        {
            Type element = type.GetElementType();
#if NETFRAMEWORK
            // an array or a pointer of function pointers shows its element as IntPtr, and is unequal to one of IntPtr
            if (element == typeof(IntPtr))
            {
                if (type.IsArray)
                {
                    int rank = type.GetArrayRank();
                    return type != (rank == 1 ? element.MakeArrayType() : element.MakeArrayType(rank));
                }

                return type.IsPointer && type != element.MakePointerType();
            }
#endif
            return AreIn(element);
        }

#if NETFRAMEWORK
        return false;
#elif NET
        return type.IsFunctionPointer;
#else
        return s_isFunctionPointer != null && (bool) s_isFunctionPointer.GetValue(type);
#endif
    }

#if NETFRAMEWORK
    private static bool MentionsIntPtr(Type type)
    {
        while (type.HasElementType)
        {
            type = type.GetElementType();
        }

        return type == typeof(IntPtr) || type.IsGenericType && type.GetGenericArguments().Any(MentionsIntPtr);
    }

    // The signature of a method, ECMA-335 II.23.2.1: the calling convention, the number of generic parameters if it has
    // any, the number of parameters, then the return type and the parameter types.
    private static bool SignatureHasOne(byte[] signature)
    {
        int position = 0;
        if ((signature[position++] & 0x10) != 0)
        {
            ReadNumber(signature, ref position);
        }

        for (int types = ReadNumber(signature, ref position) + 1; types > 0; types--)
        {
            if (TypeHasOne(signature, ref position))
            {
                return true;
            }
        }

        return false;
    }

    // Reads one type, up to where it ends or to the first function pointer in it.
    private static bool TypeHasOne(byte[] signature, ref int position)
    {
        switch (signature[position++])
        {
            case 0x1B: // function pointer
                return true;
            case 0x0F: // pointer
            case 0x10: // by reference
            case 0x1D: // vector
                return TypeHasOne(signature, ref position);
            case 0x1F: // required modifier
            case 0x20: // optional modifier
                ReadNumber(signature, ref position);
                return TypeHasOne(signature, ref position);
            case 0x11: // value type
            case 0x12: // class
            case 0x13: // type parameter of the type
            case 0x1E: // type parameter of the method
                ReadNumber(signature, ref position);
                return false;
            case 0x14: // array: the element type, the rank, the sizes and the lower bounds
                if (TypeHasOne(signature, ref position))
                {
                    return true;
                }

                ReadNumber(signature, ref position);
                for (int list = 0; list < 2; list++)
                {
                    for (int count = ReadNumber(signature, ref position); count > 0; count--)
                    {
                        ReadNumber(signature, ref position);
                    }
                }

                return false;
            case 0x15: // generic type: its definition, then the type arguments
                if (TypeHasOne(signature, ref position))
                {
                    return true;
                }

                for (int count = ReadNumber(signature, ref position); count > 0; count--)
                {
                    if (TypeHasOne(signature, ref position))
                    {
                        return true;
                    }
                }

                return false;
            default: // a type that is this one byte, such as int or string
                return false;
        }
    }

    // a compressed unsigned integer, ECMA-335 II.23.2
    private static int ReadNumber(byte[] signature, ref int position)
    {
        int first = signature[position++];
        if ((first & 0x80) == 0)
        {
            return first;
        }

        if ((first & 0x40) == 0)
        {
            return (first & 0x3F) << 8 | signature[position++];
        }

        int number = (first & 0x1F) << 24 | signature[position] << 16 | signature[position + 1] << 8 | signature[position + 2];
        position += 3;
        return number;
    }
#endif
}
