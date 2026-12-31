using BenchmarkDotNet.Attributes;
using Spring.Objects.Factory.Support;

namespace Spring.Benchmark;

[Config(typeof(FrameworkAndCoreConfig))]
[MemoryDiagnoser]
public class RegistrationBenchmark
{
    private readonly RootObjectDefinition definition = new(typeof(object));
    private string[] names;

    [Params(5_000)] public int Definitions { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        names = new string[Definitions];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = "object" + i;
        }
    }

    [Benchmark]
    public int RegisterDefinitions()
    {
        var factory = new DefaultListableObjectFactory();
        foreach (string name in names)
        {
            factory.RegisterObjectDefinition(name, definition);
        }

        return factory.ObjectDefinitionCount;
    }

    [Benchmark]
    public int RegisterSingletons()
    {
        var factory = new DefaultListableObjectFactory();
        foreach (string name in names)
        {
            factory.RegisterSingleton(name, definition);
        }

        return factory.SingletonCount;
    }
}
