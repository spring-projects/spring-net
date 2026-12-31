using BenchmarkDotNet.Attributes;
using Spring.Objects.Factory.Support;

namespace Spring.Benchmark;

/// <summary>
/// Replaces definitions whose singletons exist, as an application does that registers them again while it runs.
/// </summary>
[Config(typeof(FrameworkAndCoreConfig))]
[MemoryDiagnoser]
public class OverrideBenchmark
{
    private DefaultListableObjectFactory factory;
    private RootObjectDefinition[] definitions;
    private RootObjectDefinition[] replacements;
    private string[] names;

    [Params(1_000)] public int Definitions { get; set; }

    /// <summary>
    /// Whether each definition declares that it depends on another object.
    /// </summary>
    [Params(false, true)] public bool DependsOn { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        names = new string[Definitions];
        definitions = new RootObjectDefinition[Definitions];
        replacements = new RootObjectDefinition[Definitions];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = "object" + i;
            definitions[i] = NewDefinition();
            replacements[i] = NewDefinition();
        }
    }

    private RootObjectDefinition NewDefinition()
    {
        RootObjectDefinition definition = new RootObjectDefinition(typeof(object));
        if (DependsOn)
        {
            definition.DependsOn = new[] { "shared" };
        }

        return definition;
    }

    [IterationSetup]
    public void IterationSetup()
    {
        factory = new DefaultListableObjectFactory();
        factory.RegisterSingleton("shared", new object());
        for (int i = 0; i < names.Length; i++)
        {
            factory.RegisterObjectDefinition(names[i], definitions[i]);
        }

        factory.PreInstantiateSingletons();
    }

    [Benchmark]
    public int OverrideLiveSingletons()
    {
        for (int i = 0; i < names.Length; i++)
        {
            factory.RegisterObjectDefinition(names[i], replacements[i]);
        }

        return factory.SingletonCount;
    }
}
