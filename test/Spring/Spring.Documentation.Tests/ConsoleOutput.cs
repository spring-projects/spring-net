using NUnit.Framework;

// The samples write to the console, and the tests read it.
[assembly: NonParallelizable]

namespace Shop.Tests;

internal static class ConsoleOutput
{
    public static string[] Of(Action action)
    {
        var original = Console.Out;
        using var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            action();
        }
        finally
        {
            Console.SetOut(original);
        }

        return writer.ToString().Split([Environment.NewLine], StringSplitOptions.RemoveEmptyEntries);
    }
}
