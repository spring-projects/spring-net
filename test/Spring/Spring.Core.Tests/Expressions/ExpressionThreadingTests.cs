using System.Collections.Concurrent;
using System.Reflection;
using NUnit.Framework;

namespace Spring.Expressions;

/// <summary>
/// Several threads evaluate one parsed expression that resolves to different members for each of them.
/// </summary>
[TestFixture]
public sealed class ExpressionThreadingTests
{
    private const int ThreadCount = 8;
    private const int CallsPerThread = 20_000;

    [Test]
    public void MethodsOfUnrelatedTypes()
    {
        var expression = Expression.Parse("Who()");

        AssertEveryThreadGetsItsOwnResult(expression,
            (new Left(), null, "left"),
            (new Right(), null, "right"));
    }

    [Test]
    public void OverloadsChosenByTheTypeOfAnArgument()
    {
        var expression = Expression.Parse($"Describe({string.Join(",", Enumerable.Repeat("#x", 64))})");

        AssertEveryThreadGetsItsOwnResult(expression,
            (new Overloads(), new Dictionary<string, object> { ["x"] = 1 }, "numbers"),
            (new Overloads(), new Dictionary<string, object> { ["x"] = "one" }, "texts"));
    }

    [Test]
    public void MethodsThatTakeAParamArray()
    {
        // many arguments make it take long to package them, between the lookup of the method and its call
        var expression = Expression.Parse($"Count({string.Join(",", Enumerable.Range(0, 64))})");

        AssertEveryThreadGetsItsOwnResult(expression,
            (new Left(), null, "left 64"),
            (new Right(), null, "right 64"));
    }

    // ObjectWrapper asks a node for the member on an expression of its own, so only reflection can share one
    [Test]
    public void MemberOfAPropertyOrFieldNode()
    {
        var node = new PropertyOrFieldNode { Text = "Name" };
        var getMemberInfo = (Func<object, MemberInfo>) typeof(PropertyOrFieldNode)
            .GetMethod("GetMemberInfo", BindingFlags.Instance | BindingFlags.NonPublic)
            .CreateDelegate(typeof(Func<object, MemberInfo>), node);
        object[] roots = [new Named(), new AlsoNamed()];
        var failures = 0;

        Parallel.For(0, ThreadCount, new ParallelOptions { MaxDegreeOfParallelism = ThreadCount }, i =>
        {
            var root = roots[i % roots.Length];
            for (var n = 0; n < 1_000_000 && Volatile.Read(ref failures) == 0; n++)
            {
                if (getMemberInfo(root).DeclaringType != root.GetType())
                {
                    Interlocked.Increment(ref failures);
                }
            }
        });

        Assert.That(failures, Is.Zero);
    }

    private sealed class Named
    {
        public string Name { get; set; }
    }

    private sealed class AlsoNamed
    {
        public string Name { get; set; }
    }

    private static void AssertEveryThreadGetsItsOwnResult(
        IExpression expression,
        params (object Root, Dictionary<string, object> Variables, string Expected)[] calls)
    {
        var failures = new ConcurrentQueue<string>();
        using var start = new Barrier(ThreadCount);

        var threads = Enumerable.Range(0, ThreadCount).Select(i => new Thread(() =>
        {
            var (root, variables, expected) = calls[i % calls.Length];
            start.SignalAndWait();
            try
            {
                for (var n = 0; n < CallsPerThread && failures.IsEmpty; n++)
                {
                    var result = expression.GetValue(root, variables);
                    if (!expected.Equals(result))
                    {
                        failures.Enqueue($"'{result}' instead of '{expected}'");
                    }
                }
            }
            catch (Exception e)
            {
                failures.Enqueue($"{e.GetType().Name} where '{expected}' was expected: {e.Message}");
            }
        })).ToList();

        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.That(failures, Is.Empty);
    }

    private sealed class Left
    {
        public string Who() => "left";

        public string Count(params object[] values) => "left " + values.Length;
    }

    private sealed class Right
    {
        public string Who() => "right";

        public string Count(params object[] values) => "right " + values.Length;
    }

    private sealed class Overloads
    {
        public string Describe(params int[] values) => "numbers";

        public string Describe(params string[] values) => "texts";
    }
}
