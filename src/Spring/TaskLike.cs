using System.Collections;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using AopAlliance.Intercept;

namespace Spring;

/// <summary>
/// Knows the types that stand for work which can go on after the method that returned them has ended.
/// Linked into the libraries whose aspects have to know that.
/// </summary>
/// <remarks>
/// An instance belongs to a return type that can be awaited: <see cref="Task"/>, <see cref="Task{TResult}"/>,
/// <see cref="ValueTask"/> or <see cref="ValueTask{TResult}"/>. With it, an advice treats all four as a <see cref="Task"/>.
/// </remarks>
internal abstract class TaskLike
{
    /// <summary>Explains to users what such an aspect does with an async method, and what to do instead.</summary>
    internal const string DocumentationUrl = "https://springframework.net/docs/4.x/aspects/async/";

    private static readonly ConcurrentDictionary<Type, bool> s_types = new();

    private static readonly ConcurrentDictionary<Type, TaskLike> s_awaitables = new();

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

    /// <summary>
    /// Whether <see cref="For(Type)"/> gives an instance for this type. Unlike that method, this one also answers for the
    /// return type of a generic method definition, such as <c>Task&lt;T&gt;</c>.
    /// </summary>
    internal static bool IsAwaitable(Type type)
    {
        return type == typeof(Task) || type is { Namespace: "System.Threading.Tasks", Name: "Task`1" or "ValueTask" or "ValueTask`1" };
    }

    /// <summary>
    /// Returns null if a method with this return type has ended when it returns.
    /// </summary>
    /// <param name="returnType">The return type that a method declares.</param>
    internal static TaskLike For(Type returnType) => s_awaitables.GetOrAdd(returnType, Create);

    /// <summary>
    /// Returns null if the method has ended with the result <paramref name="returned"/>. Most synchronous calls are
    /// recognized by the result, without a look at the method: null, an object, or a number, enum or date, which are
    /// all <see cref="IConvertible"/>.
    /// </summary>
    internal static TaskLike For(IMethodInvocation invocation, object returned)
    {
        return returned is Task or (ValueType and not IConvertible) ? For(invocation.Method.ReturnType) : null;
    }

    /// <summary>
    /// Only <see cref="OfValueTask"/> and <see cref="OfValueTask{T}"/> use <see cref="ValueTask"/>, for the reason that
    /// <see cref="Classify"/> has. A class derived from <see cref="Task"/> can't be made from another task, so it doesn't count.
    /// </summary>
    private static TaskLike Create(Type type)
    {
        if (type == typeof(Task))
        {
            return new OfTask();
        }

        if (type.Namespace != "System.Threading.Tasks")
        {
            return null;
        }

        return type.Name switch
        {
            "Task`1" => (TaskLike) Activator.CreateInstance(typeof(OfTask<>).MakeGenericType(type.GetGenericArguments())),
            "ValueTask" => new OfValueTask(),
            "ValueTask`1" => (TaskLike) Activator.CreateInstance(typeof(OfValueTask<>).MakeGenericType(type.GetGenericArguments())),
            _ => null
        };
    }

    /// <summary>
    /// The type of the result that the work has, or <c>typeof(void)</c>.
    /// </summary>
    internal abstract Type ResultType { get; }

    /// <summary>
    /// Waits for the end of <paramref name="task"/> and returns its exception, or null if it has succeeded.
    /// </summary>
    internal static async Task<Exception> FailureOf(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
            return null;
        }
        catch (Exception e)
        {
            return e;
        }
    }

    /// <summary>
    /// Whether the work that a method has returned has ended. It doesn't use up a <see cref="ValueTask"/>.
    /// </summary>
    internal abstract bool IsCompleted(object returned);

    /// <summary>
    /// Gives the work that a method has returned as a task. A <see cref="ValueTask"/> is used up by this:
    /// give the caller the result of <see cref="ToReturnType(Task)"/> instead.
    /// </summary>
    internal abstract Task ToTask(object returned);

    /// <summary>
    /// Gives the result of a task that has succeeded, or null if the method has none.
    /// </summary>
    internal abstract object ResultOf(Task succeeded);

    /// <summary>
    /// Makes a completed task with the value that an advice gives instead of the result. If the value is a task of the
    /// method's type, that is used.
    /// </summary>
    /// <param name="value">The value, or null for the default value. Ignored if the method has no result.</param>
    internal abstract Task FromValue(object value);

    /// <summary>
    /// Makes the task of a method that throws before it returns one. It ends as that of an async method does: cancelled
    /// after an <see cref="OperationCanceledException"/>, and failed after any other exception.
    /// </summary>
    internal abstract Task FromException(Exception exception);

    /// <summary>
    /// Makes what the method returns from <paramref name="task"/>, which one of the methods above has made.
    /// </summary>
    internal abstract object ToReturnType(Task task);

    /// <summary>
    /// Makes what the method returns while an advice is still at work.
    /// </summary>
    /// <param name="advice">
    /// The work of the advice. It gives the task that decides about the end of the method: the caller sees the result, all
    /// exceptions or the cancellation of that task. If the advice itself fails, the caller sees its exception.
    /// </param>
    internal object ToReturnType(Task<Task> advice)
    {
        if (advice.Status != TaskStatus.RanToCompletion)
        {
            return ToReturnType(Unwrap(advice));
        }

        // The advice has looked at the exception. In the task itself, TaskScheduler.UnobservedTaskException would no longer
        // report it when the caller ignores the task.
        return ToReturnType(advice.Result.IsFaulted ? Copy(advice.Result) : advice.Result);
    }

    /// <summary>
    /// Makes a task that ends as the inner one does.
    /// </summary>
    protected abstract Task Unwrap(Task<Task> task);

    /// <summary>
    /// Makes another task with all exceptions of <paramref name="failed"/>.
    /// </summary>
    protected abstract Task Copy(Task failed);

    private class OfTask : TaskLike
    {
        internal override Type ResultType => typeof(void);

        internal override bool IsCompleted(object returned) => ((Task) returned).IsCompleted;

        internal override Task ToTask(object returned) => (Task) returned;

        internal override object ResultOf(Task succeeded) => null;

        internal override Task FromValue(object value) => value as Task ?? Task.CompletedTask;

        internal override Task FromException(Exception exception)
        {
            var method = AsyncTaskMethodBuilder.Create();
            method.SetException(exception);
            return method.Task;
        }

        internal override object ToReturnType(Task task) => task;

        protected override Task Unwrap(Task<Task> task) => task.Unwrap();

        protected override Task Copy(Task failed)
        {
            // unwrapped before it is complete, because Unwrap can give the inner task itself afterwards
            var outer = new TaskCompletionSource<Task>();
            Task copy = outer.Task.Unwrap();
            outer.SetResult(failed);
            return copy;
        }
    }

    private class OfTask<T> : TaskLike
    {
        internal override Type ResultType => typeof(T);

        internal override bool IsCompleted(object returned) => ((Task) returned).IsCompleted;

        internal override Task ToTask(object returned) => (Task<T>) returned;

        internal override object ResultOf(Task succeeded) => ((Task<T>) succeeded).Result;

        internal override Task FromValue(object value) => value as Task<T> ?? Task.FromResult(value == null ? default : (T) value);

        internal override Task FromException(Exception exception)
        {
            var method = AsyncTaskMethodBuilder<T>.Create();
            method.SetException(exception);
            return method.Task;
        }

        internal override object ToReturnType(Task task) => task;

        protected override Task Unwrap(Task<Task> task)
        {
            return WithResult().Unwrap();

            async Task<Task<T>> WithResult() => (Task<T>) await task.ConfigureAwait(false);
        }

        protected override Task Copy(Task failed)
        {
            var outer = new TaskCompletionSource<Task<T>>();
            Task copy = outer.Task.Unwrap();
            outer.SetResult((Task<T>) failed);
            return copy;
        }
    }

    private sealed class OfValueTask : OfTask
    {
        internal override bool IsCompleted(object returned) => ((ValueTask) returned).IsCompleted;

        internal override Task ToTask(object returned) => ((ValueTask) returned).AsTask();

        internal override Task FromValue(object value) => value is ValueTask task ? task.AsTask() : base.FromValue(value);

        internal override object ToReturnType(Task task) => new ValueTask(task);
    }

    private sealed class OfValueTask<T> : OfTask<T>
    {
        internal override bool IsCompleted(object returned) => ((ValueTask<T>) returned).IsCompleted;

        internal override Task ToTask(object returned) => ((ValueTask<T>) returned).AsTask();

        internal override Task FromValue(object value) => value is ValueTask<T> task ? task.AsTask() : base.FromValue(value);

        internal override object ToReturnType(Task task) => new ValueTask<T>((Task<T>) task);
    }
}
