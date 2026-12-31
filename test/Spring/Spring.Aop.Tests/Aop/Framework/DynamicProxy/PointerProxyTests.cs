using NUnit.Framework;
using NUnit.Framework.Constraints;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using Spring.Expressions;
using Spring.Objects.Factory.Support;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// An interceptor works with objects, which can't carry a pointer: a method with one can't be advised, and a proxy
/// calls it directly where no advice applies.
/// </summary>
[TestFixture]
public unsafe class PointerProxyTests
{
    public interface IPointed
    {
        string Name();
        int Read(int* value);
        int* Same(int* value);
        void Clear(ref int* value);
    }

    public class Pointed : IPointed
    {
        public virtual string Name() => "pointed";
        public virtual int Read(int* value) => *value;
        public virtual int* Same(int* value) => value;
        public virtual void Clear(ref int* value) => value = null;
    }

    public enum ProxyKind
    {
        Composition,
        Decorator,
        Inheritance,
        AutoProxy
    }

    [Test]
    public void AMethodWithAPointerIsCalledOnlyWhereNoAdviceAppliesToIt([Values] ProxyKind kind, [Values] bool advised)
    {
        NopInterceptor interceptor = new();
        IPointed proxy = (IPointed) CreateProxy(kind, new Pointed(), interceptor, advised);

        Verify(() => Read(proxy), 5, advised);
        Verify(() => ReadSame(proxy), 5, advised);
        Verify(() => Clear(proxy), true, advised);
        Assert.That(interceptor.Count, Is.Zero);

        Assert.That(proxy.Name(), Is.EqualTo("pointed"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
    }

    private static void Verify<T>(Func<T> call, T result, bool advised)
    {
        if (advised)
        {
            Constraint refused = Throws.TypeOf<NotSupportedException>().With.Message.Contains("pointer");
            Assert.That(() => call(), refused);
        }
        else
        {
            Assert.That(call(), Is.EqualTo(result));
        }
    }

    private static int Read(IPointed pointed)
    {
        int value = 5;
        return pointed.Read(&value);
    }

    private static int ReadSame(IPointed pointed)
    {
        int value = 5;
        return *pointed.Same(&value);
    }

    private static bool Clear(IPointed pointed)
    {
        int value = 5;
        int* pointer = &value;
        pointed.Clear(ref pointer);
        return pointer == null;
    }

    // without advice on the methods with pointers, a proxy is made for the advice on Name
    private static object CreateProxy(ProxyKind kind, object target, NopInterceptor interceptor, bool advised)
    {
        NameMatchMethodPointcutAdvisor advisor = new(interceptor) { MappedNames = advised ? ["*"] : ["Name"] };

        if (kind == ProxyKind.AutoProxy)
        {
            DefaultListableObjectFactory objectFactory = new();
            objectFactory.RegisterSingleton("advisor", advisor);
            objectFactory.AddObjectPostProcessor(new DefaultAdvisorAutoProxyCreator { ObjectFactory = objectFactory });
            objectFactory.RegisterObjectDefinition("target", new RootObjectDefinition(target.GetType()));
            return objectFactory.GetObject("target");
        }

        ProxyFactory factory = new(target) { ProxyTargetType = kind == ProxyKind.Decorator };
        factory.AddAdvisor(advisor);
        if (kind != ProxyKind.Inheritance)
        {
            return factory.GetProxy();
        }

        Type proxyType = new InheritanceAopProxyTypeBuilder(factory).BuildProxyType();
        ExpressionEvaluator.GetValue(factory, "Activate()");
        return ((IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([factory])).GetProxy();
    }
}
