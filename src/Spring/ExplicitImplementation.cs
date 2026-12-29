using System.Reflection;

namespace Spring;

/// <summary>
/// Knows the methods that implement an interface explicitly. The names of such a method have the name of the
/// interface in front, as in <c>Shop.IShelf.Count</c>. Linked into the libraries that select methods by their names
/// or by what their interfaces say about them.
/// </summary>
internal static class ExplicitImplementation
{
    /// <summary>
    /// Whether the method implements a method of an interface explicitly. A public method can't have such a name.
    /// Two kinds of method aren't recognised: a private one with another name than that of its interface method, as
    /// Visual Basic allows, and those of F#, which aren't final.
    /// </summary>
    internal static bool Is(MethodInfo method)
    {
        return method is { IsPrivate: true, IsFinal: true, IsVirtual: true } && method.Name.IndexOf('.') > 0;
    }

    /// <summary>
    /// The name that the method has in its interface, or null if it isn't an explicit implementation.
    /// </summary>
    internal static string NameInInterface(MethodInfo method)
    {
        // The name of an interface can have dots, the name of its method can't.
        return Is(method) ? method.Name.Substring(method.Name.LastIndexOf('.') + 1) : null;
    }

    /// <summary>
    /// The explicit implementations of a class or a struct, those of its base classes too, each with the interface
    /// whose method it implements.
    /// </summary>
    internal static IEnumerable<(Type Interface, MethodInfo Method)> Of(Type type)
    {
        if (!HasInterfaceMaps(type))
        {
            yield break;
        }

        foreach (Type implemented in type.GetInterfaces())
        {
            foreach (MethodInfo method in type.GetInterfaceMap(implemented).TargetMethods)
            {
                if (method != null && Is(method))
                {
                    yield return (implemented, method);
                }
            }
        }
    }

    /// <summary>
    /// The methods of interfaces that an explicit implementation implements.
    /// </summary>
    internal static IEnumerable<MethodInfo> InterfaceMethodsOf(MethodInfo method)
    {
        Type type = method.DeclaringType;
        if (!HasInterfaceMaps(type))
        {
            yield break;
        }

        foreach (Type implemented in type.GetInterfaces())
        {
            InterfaceMapping map = type.GetInterfaceMap(implemented);
            for (int i = 0; i < map.TargetMethods.Length; i++)
            {
                if (map.TargetMethods[i] is { } target && IsSame(target, method))
                {
                    yield return map.InterfaceMethods[i];
                }
            }
        }
    }

    /// <summary>
    /// Whether two methods are the same one of the same type. The type that they were asked from and the type
    /// arguments of a generic method, which make them unequal, don't count.
    /// </summary>
    internal static bool IsSame(MethodInfo method, MethodInfo other)
    {
        return Definition(method).MethodHandle == Definition(other).MethodHandle && method.DeclaringType == other.DeclaringType;

        static MethodInfo Definition(MethodInfo m) => m.IsGenericMethod ? m.GetGenericMethodDefinition() : m;
    }

    private static bool HasInterfaceMaps(Type type)
    {
        return type is { IsInterface: false, IsArray: false, ContainsGenericParameters: false };
    }
}
