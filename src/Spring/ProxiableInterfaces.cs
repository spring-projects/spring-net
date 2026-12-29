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
    /// Left out are interfaces that are marked with <see cref="ProxyIgnoreAttribute"/>, that the assembly of the
    /// proxies can't see, and <see cref="ISerializable"/>. One that another interface derives from comes with it.
    /// </remarks>
    internal static List<Type> Of(IEnumerable<Type> interfaces)
    {
        List<Type> proxiableInterfaces = new List<Type>();

        foreach (Type intf in interfaces)
        {
            if (!Attribute.IsDefined(intf, typeof(ProxyIgnoreAttribute), false) &&
                intf != typeof(ISerializable) &&
                ReflectionUtils.IsTypeVisible(intf, DynamicProxyManager.ASSEMBLY_NAME))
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

        return proxiableInterfaces;
    }
}
