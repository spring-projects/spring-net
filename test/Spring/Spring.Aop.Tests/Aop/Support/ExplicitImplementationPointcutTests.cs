using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using AopAlliance.Intercept;
using NUnit.Framework;
using Spring.Aop.Framework;
using Spring.Aop.Framework.AutoProxy;
using Spring.Aop.Framework.DynamicProxy;
using Spring.Context.Support;
using Spring.Expressions;
using Spring.Objects.Factory.Support;
using Spring.Proxy;
using Spring.Util;

namespace Spring.Aop.Support;

/// <summary>
/// Pointcuts and the methods that implement an interface explicitly. C# puts the name of the interface in front of
/// their names. The classes of F# and Visual Basic are emitted here, as those compilers write them.
/// </summary>
[TestFixture]
public class ExplicitImplementationPointcutTests
{
    [Test]
    public void NamePointcutMatches([Values("Count", "Cou*", "*unt")] string mappedName, [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        var shelf = (IShelf) Proxy(new Shelf(), new NameMatchMethodPointcutAdvisor(advice) { MappedName = mappedName }, proxyTargetType);

        Assert.That(shelf.Count(), Is.EqualTo(1));
        shelf.Add();

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void NamePointcutMatchesAGenericInterface([Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        var store = (IStore<int>) Proxy(new Store(), new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" }, proxyTargetType);

        Assert.That(store.Count(), Is.EqualTo(1));

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void NamePointcutMatchesAnExplicitMethodBesideAPublicOne([Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(new Both(), new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" }, proxyTargetType);

        Assert.That(((IShelf) proxy).Count(), Is.EqualTo(1));
        Assert.That(advice.Calls, Is.EqualTo(1));

        if (proxyTargetType)
        {
            Assert.That(((Both) proxy).Count(), Is.EqualTo(10));
            Assert.That(advice.Calls, Is.EqualTo(2));
        }
    }

    [Test]
    public void NamePointcutStillMatchesTheFullName()
    {
        var pointcut = new NameMatchMethodPointcut();

        foreach (string mappedName in new[] { Explicit(typeof(Shelf), typeof(IShelf), "Count").Name, "*.IShelf.Count" })
        {
            pointcut.MappedName = mappedName;
            Assert.That(pointcut.Matches(Explicit(typeof(Shelf), typeof(IShelf), "Count"), typeof(Shelf)), Is.True, mappedName);
        }
    }

    [TestCase("Count", true)]
    [TestCase("Cou*", true)]
    [TestCase("Cou", false)]
    [TestCase("*.Count", false)]
    [TestCase("Both.Count", false)]
    public void NamePointcutMatchesAPublicMethodAsBefore(string mappedName, bool matches)
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = mappedName };

        Assert.That(pointcut.Matches(typeof(Both).GetMethod(nameof(Both.Count)), typeof(Both)), Is.EqualTo(matches));
    }

    [Test]
    public void OverriddenNameMatchingGetsTheNameInTheInterface()
    {
        var pointcut = new IgnoringCase { MappedName = "count" };

        Assert.That(pointcut.Matches(Explicit(typeof(Shelf), typeof(IShelf), "Count"), typeof(Shelf)), Is.True);
    }

    [TestCase(typeof(Shelf), @"^{0}\.Count$", TestName = "A pattern sees an explicit method as Class.Method")]
    [TestCase(typeof(Shelf), @"^{0}\..*\.Count$", TestName = "A pattern still sees the interface after the class")]
    [TestCase(typeof(Shelf), @"\.IShelf\.Count$", TestName = "A pattern still finds an explicit method by its interface")]
    [TestCase(typeof(Store), @"^{0}\.Count$", TestName = "A pattern sees a method of a generic interface as Class.Method")]
    public void RegularExpressionMatches(Type type, string pattern)
    {
        var pointcut = new SdkRegularExpressionMethodPointcut(pattern.Replace("{0}", Regex.Escape(type.ToString())));
        Type intf = type == typeof(Store) ? typeof(IStore<int>) : typeof(IShelf);

        Assert.That(pointcut.Matches(Explicit(type, intf, "Count"), type), Is.True);
    }

    [Test]
    public void RegularExpressionSeesAnOrdinaryMethodOnce()
    {
        var pointcut = new Candidates { Pattern = "nothing" };

        pointcut.Matches(typeof(Both).GetMethod(nameof(Both.Count)), typeof(Both));
        Assert.That(pointcut.Seen, Is.EqualTo(new[] { $"{typeof(Both)}.Count" }));

        pointcut.Seen.Clear();
        pointcut.Matches(Explicit(typeof(Shelf), typeof(IShelf), "Count"), typeof(Shelf));
        Assert.That(pointcut.Seen, Is.EqualTo(new[]
        {
            $"{typeof(Shelf)}.{Explicit(typeof(Shelf), typeof(IShelf), "Count").Name}",
            $"{typeof(Shelf)}.Count"
        }));
    }

    [Test]
    public void AutoProxyIsMadeForAnExplicitMethodThatARegularExpressionMatches()
    {
        var advice = new Recorder();
        object shelf = AutoProxied(typeof(Shelf),
            new RegularExpressionMethodPointcutAdvisor(advice) { Pattern = $@"^{Regex.Escape(typeof(Shelf).ToString())}\.Count$" });

        Assert.That(AopUtils.IsAopProxy(shelf), Is.True);
        ((IShelf) shelf).Count();
        ((IShelf) shelf).Add();
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AttributePointcutsMatch(
        [Values] AttributePointcut kind,
        [Values(typeof(MarkedOnMethod), typeof(MarkedOnInterface), typeof(MarkedGeneric))] Type type,
        [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(Activator.CreateInstance(type), Advisor(kind, advice), proxyTargetType);

        Save(proxy);

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AutoProxyIsMadeForAnExplicitMethodThatAlonePointcutMatches()
    {
        var advice = new Recorder();
        object shelf = AutoProxied(typeof(Shelf), new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" });

        Assert.That(AopUtils.IsAopProxy(shelf), Is.True);
        ((IShelf) shelf).Count();
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AutoProxyIsMadeForAMarkedExplicitMethod(
        [Values] AttributePointcut kind,
        [Values(typeof(MarkedOnMethod), typeof(MarkedOnInterface), typeof(MarkedGeneric))] Type type)
    {
        var advice = new Recorder();
        object proxy = AutoProxied(type, Advisor(kind, advice));

        Assert.That(AopUtils.IsAopProxy(proxy), Is.True);
        Save(proxy);
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void CanApplyLooksAtTheExplicitMethodsOfTheProxiedInterfaces()
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = "Count" };

        Assert.That(AopUtils.CanApply(pointcut, typeof(Shelf), null), Is.True);
        Assert.That(AopUtils.CanApply(pointcut, typeof(Shelf), [typeof(IShelf)]), Is.True);
        Assert.That(AopUtils.CanApply(pointcut, typeof(Shelf), [typeof(IDisposable)]), Is.False);
    }

    [Test]
    public void CanApplyLeavesOutAnInterfaceThatAProxyCannotImplement()
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = "Count" };

        Assert.That(AopUtils.CanApply(pointcut, typeof(Hidden), null), Is.False);
    }

    [TestCase(typeof(Ignored), "Count")]
    [TestCase(typeof(Serialized), "GetObjectData")]
    public void CanApplyLeavesOutAnInterfaceThatAProxySkips(Type type, string name)
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = name };

        Assert.That(AopUtils.CanApply(pointcut, type, null), Is.False);
        Assert.That(AopUtils.CanApply(pointcut, type, type.GetInterfaces()), Is.False, "with the interfaces named");
        object target = AutoProxied(type, new DefaultPointcutAdvisor(pointcut, new Recorder()));
        Assert.That(target, Is.TypeOf(type));
    }

    [Test]
    public void CanApplyTakesASkippedInterfaceThatAProxyImplementsAsABase()
    {
        var advice = new Recorder();
        object target = AutoProxied(typeof(OnIgnored),
            new DefaultPointcutAdvisor(new NameMatchMethodPointcut { MappedName = "Count" }, advice));

        Assert.That(((IIgnored) target).Count(), Is.EqualTo(1));
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [TestCase(false, TestName = "A matched explicit ref method throws from a composition proxy")]
    [TestCase(true, TestName = "A matched explicit ref method throws from a decorator proxy")]
    public void ExplicitRefMethodThrowsWhenItsNameMatches(bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(new RefHolder(),
            new DefaultPointcutAdvisor(new NameMatchMethodPointcut { MappedName = "At" }, advice), proxyTargetType);

        Assert.That(proxy is RefHolder, Is.EqualTo(proxyTargetType));
        Assert.That(() => { ((IRefHolder) proxy).At(); }, Throws.TypeOf<NotSupportedException>());
        Assert.That(advice.Calls, Is.Zero);
    }

    [Test]
    public void CanApplyLeavesOutTheExplicitMethodsOfAProxy()
    {
        var pointcut = new NameMatchMethodPointcut { MappedName = "Count" };
        object proxy = Proxy(new Shelf(), new DefaultPointcutAdvisor(new Recorder()), false);

        Assert.That(AopUtils.CanApply(pointcut, proxy.GetType(), null), Is.False);
    }

    [Test]
    public void NamePointcutMatchesOtherLanguages(
        [Values("Count", "Cou*")] string mappedName, [Values] Language language, [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        var shelf = (IShelf) Proxy(Instance(language, typeof(IShelf)),
            new NameMatchMethodPointcutAdvisor(advice) { MappedName = mappedName }, proxyTargetType);

        Assert.That(shelf.Count(), Is.EqualTo(7));
        shelf.Add();

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void NamePointcutMatchesAMethodOfAGenericClass([Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        var store = (IStore<int>) Proxy(new Box<int>(), new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" }, proxyTargetType);

        store.Count();

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    // Visual Basic lets one method implement several
    [Test]
    public void AMethodMatchesByEachOfItsNames(
        [Values("Add", "Clear")] string name, [Values] bool regularExpression, [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        IAdvisor advisor = regularExpression
            ? new RegularExpressionMethodPointcutAdvisor(advice) { Pattern = $@"\.Shelf\.{name}$" }
            : new NameMatchMethodPointcutAdvisor(advice) { MappedName = name };
        object proxy = Proxy(Activator.CreateInstance(CompileOneMethod(typeof(IAdds), typeof(IClears))), advisor, proxyTargetType);

        ((IAdds) proxy).Add();
        ((IClears) proxy).Clear();

        Assert.That(advice.Calls, Is.EqualTo(2));
    }

    // Visual Basic can give a public method another name than that of the method of the interface that it implements
    [Test]
    public void AProxyKeepsAPublicMethodOfAnotherNameApart(
        [Values(typeof(IShelf), typeof(IStock))] Type renamed, [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(Activator.CreateInstance(CompilePublic(renamed)), new DefaultPointcutAdvisor(advice), proxyTargetType);

        Assert.That(((IShelf) proxy).Count(), Is.EqualTo(renamed == typeof(IShelf) ? 2 : 1));
        Assert.That(((IStock) proxy).Count(), Is.EqualTo(renamed == typeof(IStock) ? 2 : 1));

        Assert.That(advice.Calls, Is.EqualTo(2));
    }

    [Test]
    public void AProxyKeepsMethodsOfTheSameNameApart([Values] Language language, [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(Instance(language, typeof(IShelf), typeof(IStock)),
            new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" }, proxyTargetType);

        Assert.That(((IShelf) proxy).Count(), Is.EqualTo(7));
        Assert.That(((IStock) proxy).Count(), Is.EqualTo(8));

        Assert.That(advice.Calls, Is.EqualTo(2));
        // two public methods of one name and signature could be taken for one another
        Assert.That(proxy.GetType().GetMethods().Where(m => m.Name == "Count"), Is.Empty);
    }

    [Test]
    public void RegularExpressionMatchesOtherLanguages([Values] Language language)
    {
        Type type = Compile(language, typeof(IShelf));
        var pointcut = new SdkRegularExpressionMethodPointcut($@"^{Regex.Escape(type.ToString())}\.Count$");

        Assert.That(pointcut.Matches(Explicit(type, typeof(IShelf), "Count"), type), Is.True);
    }

    [Test]
    public void AttributePointcutsMatchOtherLanguages(
        [Values] AttributePointcut kind, [Values] Language language, [Values] bool proxyTargetType)
    {
        var advice = new Recorder();
        object proxy = Proxy(Instance(language, typeof(IMarked)), Advisor(kind, advice), proxyTargetType);

        Save(proxy);

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AutoProxyIsMadeForAnExplicitMethodOfAnotherLanguage([Values] Language language)
    {
        var advice = new Recorder();
        object shelf = AutoProxied(Compile(language, typeof(IShelf)),
            new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" });

        Assert.That(AopUtils.IsAopProxy(shelf), Is.True);
        ((IShelf) shelf).Count();
        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    [Test]
    public void AnInheritanceProxyRunsAdviceOnAnExplicitMethodOfAnotherLanguage([Values] Language language)
    {
        var advice = new Recorder();
        var advised = new AdvisedSupport(Instance(language, typeof(IShelf)));
        advised.AddAdvisor(new NameMatchMethodPointcutAdvisor(advice) { MappedName = "Count" });
        Type proxyType = new InheritanceAopProxyTypeBuilder(advised).BuildProxyType();
        ExpressionEvaluator.GetValue(advised, "Activate()");
        var shelf = (IShelf) ((IAopProxy) proxyType.GetConstructor([typeof(IAdvised)])!.Invoke([advised])).GetProxy();

        shelf.Count();
        shelf.Add();

        Assert.That(advice.Calls, Is.EqualTo(1));
    }

    private static object Instance(Language language, params Type[] interfaces)
    {
        Type type = Compile(language, interfaces);
        object target = Activator.CreateInstance(type);
        type.GetField("Value")!.SetValue(target, 7);
        return target;
    }

    private static TypeBuilder DefineShelf(params Type[] interfaces)
    {
        // a module like that of the proxies, which .NET Framework can't have refer to a transient one in a Debug build
        return DynamicCodeManager.GetModuleBuilder("Spring.Aop.Tests.OtherLanguages")
            .DefineType($"Shop{Guid.NewGuid():N}.Shelf", TypeAttributes.Public, typeof(object), interfaces);
    }

    // a class whose one private method implements the methods of all the interfaces
    private static Type CompileOneMethod(params Type[] interfaces)
    {
        TypeBuilder type = DefineShelf(interfaces);
        MethodBuilder body = type.DefineMethod("Tally", MethodAttributes.Private | MethodAttributes.HideBySig |
                                                        MethodAttributes.NewSlot | MethodAttributes.Virtual |
                                                        MethodAttributes.Final, typeof(void), Type.EmptyTypes);
        body.GetILGenerator().Emit(OpCodes.Ret);
        foreach (Type intf in interfaces)
        {
            type.DefineMethodOverride(body, intf.GetMethods().Single());
        }

        type.DefineDefaultConstructor(MethodAttributes.Public);
        return type.CreateTypeInfo();
    }

    // A class whose public method "Count" returns 1 and implements one of IShelf.Count and IStock.Count by its name,
    // and whose public method "Tally" returns 2 and implements that of the renamed interface.
    private static Type CompilePublic(Type renamed)
    {
        TypeBuilder type = DefineShelf(typeof(IShelf), typeof(IStock));
        const MethodAttributes Attributes = MethodAttributes.Public | MethodAttributes.HideBySig |
                                            MethodAttributes.NewSlot | MethodAttributes.Virtual | MethodAttributes.Final;
        Define("Count", 1);
        type.DefineMethodOverride(Define("Tally", 2), renamed.GetMethod("Count")!);
        type.DefineMethod("Add", Attributes, typeof(void), Type.EmptyTypes).GetILGenerator().Emit(OpCodes.Ret);

        type.DefineDefaultConstructor(MethodAttributes.Public);
        return type.CreateTypeInfo();

        MethodBuilder Define(string name, int result)
        {
            MethodBuilder method = type.DefineMethod(name, Attributes, typeof(int), Type.EmptyTypes);
            ILGenerator il = method.GetILGenerator();
            il.Emit(OpCodes.Ldc_I4, result);
            il.Emit(OpCodes.Ret);
            return method;
        }
    }

    // A class "Shelf" that implements the interfaces explicitly. A method that returns an int returns the field Value,
    // plus the position of its interface. F# names a method as C# does, or with '-' before F# 5, and doesn't always
    // make it final; Visual Basic takes any name, and its method can be Friend or Protected.
    private static Type Compile(Language language, params Type[] interfaces)
    {
        TypeBuilder type = DefineShelf(interfaces);
        FieldBuilder value = type.DefineField("Value", typeof(int), FieldAttributes.Public);
        MethodAttributes attributes = language switch
        {
            Language.VisualBasicFriend => MethodAttributes.Assembly,
            Language.VisualBasicProtected => MethodAttributes.Family,
            _ => MethodAttributes.Private
        };
        attributes |= MethodAttributes.HideBySig | MethodAttributes.NewSlot | MethodAttributes.Virtual;
        if (language == Language.VisualBasic)
        {
            attributes |= MethodAttributes.Final;
        }

        int number = 0;
        for (int position = 0; position < interfaces.Length; position++)
        {
            foreach (MethodInfo method in interfaces[position].GetMethods())
            {
                string qualified = $"{interfaces[position].FullName!.Replace('+', '.')}.{method.Name}";
                string name = language switch
                {
                    Language.FSharp => qualified,
                    Language.FSharpBefore5 => qualified.Replace('.', '-'),
                    _ => $"Tally{number++}"
                };
                MethodBuilder body = type.DefineMethod(name, attributes, method.ReturnType,
                    Array.ConvertAll(method.GetParameters(), p => p.ParameterType));
                ILGenerator il = body.GetILGenerator();
                if (method.ReturnType == typeof(int))
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Ldfld, value);
                    il.Emit(OpCodes.Ldc_I4, position);
                    il.Emit(OpCodes.Add);
                }

                il.Emit(OpCodes.Ret);
                type.DefineMethodOverride(body, method);
            }
        }

        type.DefineDefaultConstructor(MethodAttributes.Public);
        return type.CreateTypeInfo();
    }

    private static void Save(object proxy)
    {
        switch (proxy)
        {
            case IMarked<int> generic:
                generic.Save(1);
                break;
            case IMarked marked:
                marked.Save();
                marked.Other();
                break;
            default:
                ((IPlain) proxy).Save();
                break;
        }
    }

    private static IAdvisor Advisor(AttributePointcut kind, Recorder advice) => kind == AttributePointcut.AttributeMatchMethod
        ? new AttributeMatchMethodPointcutAdvisor
        {
            Advice = advice,
            Attribute = typeof(MarkedAttribute),
            CheckInterfaces = true
        }
        : new DefaultPointcutAdvisor(new AttributeMatchingPointcut(null, typeof(MarkedAttribute)), advice);

    private static object Proxy(object target, IAdvisor advisor, bool proxyTargetType)
    {
        var factory = new ProxyFactory(target) { ProxyTargetType = proxyTargetType };
        factory.AddAdvisor(advisor);
        return factory.GetProxy();
    }

    private static object AutoProxied(Type type, IAdvisor advisor)
    {
        var context = new GenericApplicationContext();
        context.ObjectFactory.RegisterObjectDefinition("creator", new RootObjectDefinition(typeof(DefaultAdvisorAutoProxyCreator)));
        context.ObjectFactory.RegisterSingleton("advisor", advisor);
        context.ObjectFactory.RegisterObjectDefinition("target", new RootObjectDefinition(type));
        context.Refresh();
        return context.GetObject("target");
    }

    private static MethodInfo Explicit(Type type, Type intf, string name)
    {
        var map = type.GetInterfaceMap(intf);
        return map.TargetMethods[Array.FindIndex(map.InterfaceMethods, m => m.Name == name)];
    }

    public enum AttributePointcut
    {
        AttributeMatchMethod,
        AttributeMatching
    }

    public enum Language
    {
        FSharp,
        FSharpBefore5,
        VisualBasic,
        VisualBasicFriend,
        VisualBasicProtected
    }

    public interface IStock
    {
        int Count();
    }

    public sealed class Recorder : IMethodInterceptor
    {
        public int Calls { get; private set; }

        public object Invoke(IMethodInvocation invocation)
        {
            Calls++;
            return invocation.Proceed();
        }
    }

    private sealed class Candidates : SdkRegularExpressionMethodPointcut
    {
        public List<string> Seen { get; } = [];

        protected override bool Matches(string pattern, int patternIndex)
        {
            Seen.Add(pattern);
            return base.Matches(pattern, patternIndex);
        }
    }

    private sealed class IgnoringCase : NameMatchMethodPointcut
    {
        protected override bool IsMatch(string methodName, string mappedName) =>
            string.Equals(methodName, mappedName, StringComparison.OrdinalIgnoreCase);
    }

    public interface IShelf
    {
        int Count();
        void Add();
    }

    public class Shelf : IShelf
    {
        int IShelf.Count() => 1;

        void IShelf.Add()
        {
        }
    }

    public class Both : IShelf
    {
        public virtual int Count() => 10;

        int IShelf.Count() => 1;

        void IShelf.Add()
        {
        }
    }

    public interface IStore<T>
    {
        T Count();
    }

    public class Store : IStore<int>
    {
        int IStore<int>.Count() => 1;
    }

    public class Box<T> : IStore<T>
    {
        T IStore<T>.Count() => default;
    }

    public interface IAdds
    {
        void Add();
    }

    public interface IClears
    {
        void Clear();
    }

    private interface IHidden
    {
        int Count();
    }

    public class Hidden : IHidden
    {
        int IHidden.Count() => 1;
    }

    [ProxyIgnore]
    public interface IIgnored
    {
        int Count();
    }

    public class Ignored : IIgnored
    {
        int IIgnored.Count() => 1;
    }

    public interface IOnIgnored : IIgnored;

    public class OnIgnored : IOnIgnored
    {
        int IIgnored.Count() => 1;
    }

    public class Serialized : ISerializable
    {
        void ISerializable.GetObjectData(SerializationInfo info, StreamingContext context)
        {
        }
    }

    public interface IRefHolder
    {
        ref int At();
    }

    public class RefHolder : IRefHolder
    {
        private int _value;

        ref int IRefHolder.At() => ref _value;
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MarkedAttribute : Attribute;

    public interface IPlain
    {
        void Save();
    }

    public class MarkedOnMethod : IPlain
    {
        [Marked]
        void IPlain.Save()
        {
        }
    }

    public interface IMarked
    {
        [Marked] void Save();
        void Other();
    }

    public class MarkedOnInterface : IMarked
    {
        void IMarked.Save()
        {
        }

        void IMarked.Other()
        {
        }
    }

    public interface IMarked<T>
    {
        [Marked] void Save(T item);
    }

    public class MarkedGeneric : IMarked<int>
    {
        void IMarked<int>.Save(int item)
        {
        }
    }
}
