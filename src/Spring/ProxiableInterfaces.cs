using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Spring.Proxy;
using Spring.Util;

namespace Spring;

/// <summary>
/// Knows the interfaces that a proxy implements. Linked into Spring.Core, which builds the proxies, and into
/// Spring.Aop, which has to know them before it makes a proxy.
/// </summary>
internal static class ProxiableInterfaces
{
    /// <summary>
    /// Those of the interfaces that a proxy implements, and the interfaces that they derive from.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Left out are interfaces that are marked with <see cref="ProxyIgnoreAttribute"/>, that the assembly of the
    /// proxies can't see, and <see cref="ISerializable"/>. One that another interface derives from comes with it.
    /// </para>
    /// <para>
    /// Unless the type that the proxy derives from implements them, left out too are an interface that declares an
    /// abstract member that is static, or internal and so out of the proxy's reach, and every interface that derives
    /// from it.
    /// </para>
    /// </remarks>
    /// <param name="interfaces">The interfaces asked for.</param>
    /// <param name="baseType">The type that the proxy derives from, or <see langword="null"/>.</param>
    internal static List<Type> Of(IEnumerable<Type> interfaces, Type baseType = null)
    {
        List<Type> proxiableInterfaces = new List<Type>();

        foreach (Type intf in interfaces)
        {
            if (IsWanted(intf))
            {
                if (!proxiableInterfaces.Contains(intf))
                {
                    proxiableInterfaces.Add(intf);
                }

                foreach (Type baseInterface in intf.GetInterfaces())
                {
                    if (!proxiableInterfaces.Contains(baseInterface))
                    {
                        proxiableInterfaces.Add(baseInterface);
                    }
                }
            }
        }

        proxiableInterfaces.RemoveAll(intf => intf.GetInterfaces().Append(intf)
            .Any(needed => !needed.IsAssignableFrom(baseType) && HasMemberThatAProxyCannotImplement(needed)));

        return proxiableInterfaces;
    }

    /// <summary>
    /// Whether a proxy is to implement the interface, if it can.
    /// </summary>
    internal static bool IsWanted(Type intf)
    {
        return !Attribute.IsDefined(intf, typeof(ProxyIgnoreAttribute), false) &&
               intf != typeof(ISerializable) &&
               ReflectionUtils.IsTypeVisible(intf, DynamicProxyManager.ASSEMBLY_NAME);
    }

    /// <summary>
    /// Whether the assembly of the proxies can override the method: an internal one only if its assembly lets it.
    /// </summary>
    internal static bool CanOverride(MethodInfo method)
    {
        return !(method.IsAssembly || method.IsFamilyAndAssembly) || ShowsItsInternals(method.DeclaringType.Assembly);
    }

    /// <summary>
    /// Whether a proxy can call the method of an interface on an object that isn't the proxy: a public one, or an
    /// internal one if its assembly lets the assembly of the proxies. A protected one is out of reach.
    /// </summary>
    internal static bool CanCall(MethodInfo method)
    {
        return method.IsPublic
               || (method.IsAssembly || method.IsFamilyOrAssembly) && ShowsItsInternals(method.DeclaringType.Assembly);
    }

    private static bool ShowsItsInternals(Assembly assembly)
    {
        return assembly.GetCustomAttributes(typeof(InternalsVisibleToAttribute), false)
            .Cast<InternalsVisibleToAttribute>()
            .Any(friend => friend.AssemblyName.Split(',')[0] == DynamicProxyManager.ASSEMBLY_NAME);
    }

    private static bool HasMemberThatAProxyCannotImplement(Type intf)
    {
        const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                      BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        return Array.Exists(intf.GetMethods(Declared), method => method.IsAbstract && (method.IsStatic || !CanOverride(method)));
    }
}
