using Spring.Context.Support;

namespace Shop.Tests;

internal static class AspectContainer
{
    public static CodeConfigApplicationContext Start<TConfiguration>()
    {
        var context = new CodeConfigApplicationContext();
        context.ScanWithTypeFilter(type => type == typeof(TConfiguration));
        context.Refresh();
        return context;
    }
}
