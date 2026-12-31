using System.Reflection;
using System.Runtime.CompilerServices;

namespace Spring;

/// <summary>
/// Knows the methods that implement an interface explicitly. Their names don't tell which method they implement: C#
/// and F# put the name of the interface in front, as in <c>Shop.IShelf.Count</c>, F# before 5 wrote
/// <c>Shop-IShelf-Count</c>, and Visual Basic takes any name. The interface map of the class tells. Linked into the
/// libraries that select methods by their names or by what their interfaces say about them.
/// </summary>
internal static class ExplicitImplementation
{
    // for each type, the methods of interfaces that each of its virtual methods that aren't public implements
    private static readonly ConditionalWeakTable<Type, ILookup<RuntimeMethodHandle, MethodInfo>> s_implemented = new();

    /// <summary>
    /// Whether the method implements a method of an interface explicitly.
    /// </summary>
    internal static bool Is(MethodInfo method)
    {
        return NamesInInterfaces(method).Any();
    }

    /// <summary>
    /// The names that the method has in its interfaces, none if it isn't an explicit implementation. Visual Basic lets
    /// one method implement several.
    /// </summary>
    internal static IEnumerable<string> NamesInInterfaces(MethodInfo method)
    {
        if (!CanBeExplicit(method))
        {
            return [];
        }

        if (HasInterfaceMaps(method.DeclaringType))
        {
            return InterfaceMethodsOf(method).Select(implemented => implemented.Name);
        }

        // There is no map for an interface that implements a method of another one, nor for an open generic type, so
        // the name has to do, as C# writes it. The name of an interface can have dots, the name of its method can't.
        return method.IsFinal && method.Name.IndexOf('.') > 0
            ? [method.Name.Substring(method.Name.LastIndexOf('.') + 1)]
            : [];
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
        return CanBeExplicit(method) && HasInterfaceMaps(type)
            ? s_implemented.GetValue(type, MapExplicitImplementations)[Definition(method).MethodHandle]
            : [];
    }

    /// <summary>
    /// Whether two methods are the same one of the same type. The type that they were asked from and the type
    /// arguments of a generic method, which make them unequal, don't count.
    /// </summary>
    internal static bool IsSame(MethodInfo method, MethodInfo other)
    {
        return Definition(method).MethodHandle == Definition(other).MethodHandle && method.DeclaringType == other.DeclaringType;
    }

    private static MethodInfo Definition(MethodInfo method)
    {
        return method.IsGenericMethod ? method.GetGenericMethodDefinition() : method;
    }

    // A virtual method that isn't public implements a method of an interface only where its class says so. C# and F# make
    // it private, Visual Basic private, Friend or Protected. F# and Visual Basic don't always make it final.
    private static bool CanBeExplicit(MethodInfo method)
    {
        return method is { IsPublic: false, IsVirtual: true };
    }

    private static ILookup<RuntimeMethodHandle, MethodInfo> MapExplicitImplementations(Type type)
    {
        List<(MethodInfo Target, MethodInfo Implemented)> pairs = new();
        foreach (Type implemented in type.GetInterfaces())
        {
            InterfaceMapping map = type.GetInterfaceMap(implemented);
            for (int i = 0; i < map.TargetMethods.Length; i++)
            {
                if (map.TargetMethods[i] is { } target && CanBeExplicit(target) && target.DeclaringType == type)
                {
                    pairs.Add((target, map.InterfaceMethods[i]));
                }
            }
        }

        return pairs.ToLookup(pair => pair.Target.MethodHandle, pair => pair.Implemented);
    }

    private static bool HasInterfaceMaps(Type type)
    {
        return type is { IsInterface: false, IsArray: false, ContainsGenericParameters: false };
    }
}
