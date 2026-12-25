using System.Collections;
using System.Collections.Concurrent;

namespace Spring;

/// <summary>
/// Knows the types that stand for work which can go on after the method that returned them has ended.
/// Linked into the libraries whose aspects have to know that.
/// </summary>
internal static class TaskLike
{
    /// <summary>Explains to users what such an aspect does with an async method, and what to do instead.</summary>
    internal const string DocumentationUrl = "https://springframework.net/docs/4.x/aspects/async/";

    private static readonly ConcurrentDictionary<Type, bool> s_types = new();

    /// <summary>
    /// Whether <paramref name="type"/> is a <see cref="Task"/>, a <see cref="ValueTask"/> or an async stream.
    /// </summary>
    /// <param name="type">The return type of a method, or the type of an object that it returned.</param>
    internal static bool Is(Type type) => s_types.GetOrAdd(type, Classify);

    /// <summary>
    /// On .NET Framework, <see cref="ValueTask"/> and <see cref="IAsyncEnumerable{T}"/> are in assemblies of NuGet packages.
    /// They are compared by name, so that a synchronous method doesn't need these assemblies and their binding redirects.
    /// </summary>
    private static bool Classify(Type type)
    {
        return typeof(Task).IsAssignableFrom(type)
               || type is { Namespace: "System.Threading.Tasks", Name: "ValueTask" or "ValueTask`1" }
               || IsAsyncStream(type);
    }

    /// <summary>
    /// The queries of an object-relational mapper are both <see cref="IAsyncEnumerable{T}"/> and
    /// <see cref="IEnumerable"/>. A synchronous method returns them, too, so they don't count.
    /// </summary>
    private static bool IsAsyncStream(Type type)
    {
        return !typeof(IEnumerable).IsAssignableFrom(type)
               && (IsAsyncEnumerable(type) || Array.Exists(type.GetInterfaces(), IsAsyncEnumerable));
    }

    private static bool IsAsyncEnumerable(Type type) => type is { Namespace: "System.Collections.Generic", Name: "IAsyncEnumerable`1" };
}
