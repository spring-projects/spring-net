using System.Reflection;

namespace Spring.Data.Common;

/// <summary>
/// Makes <see cref="DbProviderFactory"/> read additional providers from a resource, until it is disposed.
/// </summary>
public sealed class AdditionalDbProviders : IDisposable
{
    private readonly string _previousResourceName = DbProviderFactory.DBPROVIDER_ADDITIONAL_RESOURCE_NAME;

    public AdditionalDbProviders(string resourceName)
    {
        DbProviderFactory.DBPROVIDER_ADDITIONAL_RESOURCE_NAME = resourceName;
        Reset();
    }

    public void Dispose()
    {
        DbProviderFactory.DBPROVIDER_ADDITIONAL_RESOURCE_NAME = _previousResourceName;
        Reset();
    }

    /// <summary>
    /// Makes the factory read its providers again.
    /// </summary>
    public static void Reset()
    {
        FieldInfo context = typeof(DbProviderFactory).GetField("ctx", BindingFlags.NonPublic | BindingFlags.Static);
        context.SetValue(null, null);
    }
}
