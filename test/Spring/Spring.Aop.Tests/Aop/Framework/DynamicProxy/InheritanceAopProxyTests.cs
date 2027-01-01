/*
 * Copyright � 2002-2011 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using NUnit.Framework;
using Spring.Objects;
using Spring.Aop.Interceptor;
using Spring.Aop.Support;
using System.Reflection;
using Spring.Expressions;
using Spring.Util;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Additional and overridden tests for the inheritance-based proxy.
/// </summary>
/// <author>Bruno Baia</author>
[TestFixture]
public class InheritanceAopProxyTests
{
    protected object CreateProxy(AdvisedSupport advisedSupport)
    {
        Type proxyType = new InheritanceAopProxyTypeBuilder(advisedSupport).BuildProxyType();
        ConstructorInfo proxyCtorInfo = proxyType.GetConstructor(new Type[] { typeof(IAdvised) });

        ExpressionEvaluator.GetValue(advisedSupport, "Activate()");
        return ((IAopProxy) proxyCtorInfo.Invoke(new object[] { advisedSupport })).GetProxy();
    }

    public class ThrowingInheritanceObject
    {
        public virtual void Throw() => throw new InvalidOperationException("boom");

        public virtual void DoNothing()
        {
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ExposedProxyIsPoppedWhenCallThrows(bool advised)
    {
        while (AopContext.IsActive)
        {
            AopContext.PopProxy();
        }

        AdvisedSupport support = new AdvisedSupport();
        support.Target = new ThrowingInheritanceObject();
        support.ExposeProxy = true;
        if (advised)
        {
            support.AddAdvice(new NopInterceptor());
        }

        ThrowingInheritanceObject proxy = (ThrowingInheritanceObject) CreateProxy(support);

        Assert.That(() => proxy.Throw(), Throws.TypeOf<InvalidOperationException>());
        Assert.That(AopContext.IsActive, Is.False, "proxy stack leaked an entry after a throwing call");

        proxy.DoNothing();
        Assert.That(AopContext.IsActive, Is.False);
    }

    [Test]
    public void DirectCall()
    {
        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new InheritanceTestObject();

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.Name = "DirectCall";
        Assert.That(proxiedClass.Name, Is.EqualTo("DirectCall"));

        Assert.That(proxy is IIncrementable, Is.True);
        IIncrementable proxiedIntf = proxy as IIncrementable;
        proxiedIntf.Increment();
        Assert.That(proxiedIntf.Value, Is.EqualTo(1));
    }

    [Test]
    public void ProxyTargetTypeOnly()
    {
        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new InheritanceTestObject("ProxyTargetTypeOnly");

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        Assert.That(proxiedClass.Name, Is.Not.EqualTo("ProxyTargetTypeOnly"));
    }

    [Test]
    public void CallBaseConstructor()
    {
        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new InheritanceTestObject();

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        Assert.That(proxiedClass.Name, Is.EqualTo("InheritanceTestObject"));
    }

    [Test]
    public void AConstructorCallsTheObjectWithoutAdvice()
    {
        NopInterceptor advice = new NopInterceptor();
        AdvisedSupport advised = new AdvisedSupport(new Desk());
        advised.AddAdvice(advice);

        Desk desk = (Desk) CreateProxy(advised);

        Assert.That(advice.Count, Is.Zero);
        Assert.That(desk.Label, Is.EqualTo("oak"));
        Assert.That(desk.Owner, Is.EqualTo("none"));
        Assert.That(desk.Kind, Is.EqualTo("desk"));
        Assert.That(desk.Opened, Is.EqualTo(1));
        Assert.That(desk.Cleared, Is.EqualTo(1));
        desk.Open();
        ((IDesk) desk).Clear();
        Assert.That(advice.Count, Is.EqualTo(4));
    }

    [Test]
    public void AnObjectThatNoConstructorRanForIsNotCalledWithoutAdvice()
    {
        AdvisedSupport advised = new AdvisedSupport(new Desk());
        advised.AddAdvice(new NopInterceptor());
        Type proxyType = CreateProxy(advised).GetType();

        // as a DataContractSerializer creates an object
#if NET
        Desk desk = (Desk) System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(proxyType);
#else
        Desk desk = (Desk) System.Runtime.Serialization.FormatterServices.GetUninitializedObject(proxyType);
#endif

        Assert.That(() => desk.Open(), Throws.InstanceOf<NullReferenceException>());
    }

    [Serializable]
    public class Tally
    {
        public virtual int Next() => 1;
    }

    [Test]
    public void ADeserializedProxyHasItsAdvice()
    {
        AdvisedSupport advised = new AdvisedSupport(new Tally());
        advised.AddAdvice(new SerializableNopInterceptor());
        Tally proxy = (Tally) CreateProxy(advised);

        Tally copy = (Tally) SerializationTestUtils.SerializeAndDeserialize(proxy);

        Assert.That(copy.Next(), Is.EqualTo(1));
        Assert.That(((SerializableNopInterceptor) ((IAdvised) copy).Advisors[0].Advice).Count, Is.EqualTo(1));
        Assert.That(copy.GetType().GetField("__constructing", BindingFlags.Instance | BindingFlags.NonPublic)!
            .IsDefined(typeof(NonSerializedAttribute), false), Is.True);
    }

    public interface IDesk
    {
        void Clear();
    }

    public class Desk : IDesk
    {
        public Desk()
        {
            Label = "oak";
            Owner = "none";
            Kind = Echo("desk");
            Open();
            ((IDesk) this).Clear();
        }

        public virtual string Label { get; init; }
        public virtual string Owner { get; set; }
        public string Kind { get; }
        public int Opened { get; private set; }
        public int Cleared { get; private set; }
        public virtual void Open() => Opened++;
        public virtual T Echo<T>(T value) => value;
        public void Clear() => Cleared++;
    }

#if NET
    public interface IGreeter
    {
        // declared first: the proxy of this one gets a base method for interceptors, that of Name doesn't
        string Greet() => "hello";

        string Name();
    }

    public class Greeter : IGreeter
    {
        public string Name() => "name";
    }

    [Test]
    public void AnAdvisedCallRunsItsOwnMethodAfterADefaultOneOfTheInterface()
    {
        NopInterceptor interceptor = new NopInterceptor();
        AdvisedSupport advised = new AdvisedSupport(new Greeter());
        advised.AddAdvisor(new NameMatchMethodPointcutAdvisor(interceptor) { MappedName = "Name" });

        IGreeter greeter = (IGreeter) CreateProxy(advised);

        Assert.That(greeter.Name(), Is.EqualTo("name"));
        Assert.That(interceptor.Count, Is.EqualTo(1));
        Assert.That(greeter.Greet(), Is.EqualTo("hello"));
    }

#endif
    [Test]
    public void InterceptVirtualMethod()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new InheritanceTestObject();
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.Name = "InterceptVirtualMethod";
        Assert.That(proxiedClass.Name, Is.EqualTo("InterceptVirtualMethod"));
        Assert.That(ni.Count, Is.EqualTo(2));
    }

    [Test]
    //SPRNET-1168
    public void InterceptVirtualMethodAndAmbiguousMatches()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new AmbiguousMatchesTestObject();
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is AmbiguousMatchesTestObject, Is.True);
        AmbiguousMatchesTestObject proxiedClass = proxy as AmbiguousMatchesTestObject;
        proxiedClass.DoIt(new TestObject());
        Assert.That(ni.Count, Is.EqualTo(1));
    }

    public class AmbiguousMatchesTestObject
    {
        public virtual void DoIt(object obj)
        {
        }

        public virtual void DoIt(ITestObject obj)
        {
        }
    }

    [Test]
    public void InterceptVirtualGenericMethod()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new AnotherTestObject();
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is AnotherTestObject, Is.True);
        AnotherTestObject proxiedClass = proxy as AnotherTestObject;
        Assert.That(proxiedClass.GenericMethod<int>(), Is.EqualTo(typeof(int)));
        Assert.That(ni.Count, Is.EqualTo(1));
    }

    [Test]
    // SPRNET-1429
    public void InterceptVirtualGenericMethodWithGenericParameter()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new AnotherTestObject();
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is AnotherTestObject, Is.True);
        AnotherTestObject proxiedClass = proxy as AnotherTestObject;
        Assert.That(proxiedClass.AnotherGenericMethod<string>("Hello"), Is.EqualTo("Hello"));
        Assert.That(ni.Count, Is.EqualTo(1));
    }

    public class AnotherTestObject
    {
        public virtual Type GenericMethod<T>()
        {
            return typeof(T);
        }

        // Test ambiguous match
        public virtual Type GenericMethod()
        {
            return typeof(string);
        }

        public virtual T AnotherGenericMethod<T>(T arg)
        {
            return arg;
        }
    }

    [Test]
    public void DoesNotInterceptFinalMethod()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new InheritanceTestObject();
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.Name = "DoesNotInterceptFinalMethod";
        Assert.That(proxiedClass.Name, Is.EqualTo("DoesNotInterceptFinalMethod"));
        Assert.That(ni.Count, Is.EqualTo(2));

        proxiedClass.Reset();
        Assert.That(ni.Count, Is.EqualTo(2));
        Assert.That(proxiedClass.Name, Is.EqualTo("InheritanceTestObject"));
        Assert.That(ni.Count, Is.EqualTo(3));
    }

    [Test]
    public void DoesNotInterceptInternalMethod()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport();
        advised.Target = new InheritanceTestObject();
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.InternalToDo();
        Assert.That(ni.Count, Is.EqualTo(0));
    }

    [Test]
    public void InterceptVirtualMethodThatBelongsToAnInterface()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport(new InheritanceTestObject());
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.Increment();
        Assert.That(ni.Count, Is.EqualTo(1));

        Assert.That(proxy is IIncrementable, Is.True);
        IIncrementable proxiedInterface = proxy as IIncrementable;
        proxiedInterface.Increment();
        Assert.That(ni.Count, Is.EqualTo(2));
    }

    [Test]
    public void InterceptNonVirtualMethodThatBelongsToAnInterface()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport(new InheritanceTestObject());
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        Assert.That(proxiedClass.Value, Is.EqualTo(0));
        Assert.That(ni.Count, Is.EqualTo(0));

        Assert.That(proxy is IIncrementable, Is.True);
        IIncrementable proxiedInterface = proxy as IIncrementable;
        proxiedInterface.Increment();
        Assert.That(proxiedInterface.Value, Is.EqualTo(1));
        Assert.That(ni.Count, Is.EqualTo(2));
    }

    [Test]
    public void InterceptThisCalls()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport(new InheritanceTestObject());
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.IncrementTwice();
        Assert.That(ni.Count, Is.EqualTo(2));
        Assert.That(proxiedClass.Value, Is.EqualTo(2));
    }

    [Test]
    public void InterceptProtectedMethod()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport(new InheritanceTestObject());
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.Todo();
        Assert.That(ni.Count, Is.EqualTo(1));
    }

    [Test]
    public void InterceptInheritedMethods()
    {
        NopInterceptor ni = new NopInterceptor();

        AdvisedSupport advised = new AdvisedSupport(new InheritanceTestObject());
        advised.AddAdvice(ni);

        object proxy = CreateProxy(advised);
        //DynamicProxyManager.SaveAssembly();

        Assert.That(proxy is InheritanceTestObject, Is.True);
        InheritanceTestObject proxiedClass = proxy as InheritanceTestObject;
        proxiedClass.Todo();
        proxiedClass.Name = "Erich";
        Assert.That(proxiedClass.Name, Is.EqualTo("Erich"));
        Assert.That(ni.Count, Is.EqualTo(3));
    }
}

public interface IIncrementable
{
    int Value { get; set; }
    void Increment();
}

public class InheritanceTestObject : IIncrementable
{
    // virtual method
    private string _name;

    public virtual string Name
    {
        get { return _name; }
        set { _name = value; }
    }

    // many constructors
    public InheritanceTestObject() : this("InheritanceTestObject", 0)
    {
    }

    public InheritanceTestObject(string name) : this(name, 0)
    {
    }

    public InheritanceTestObject(string name, int value)
    {
        this._name = name;
        this._value = value;
    }

    // non virtual method that belongs to an interface
    private int _value;

    public int Value
    {
        get { return _value; }
        set { _value = value; }
    }

    // virtual method that belongs to an interface too
    public virtual void Increment()
    {
        // this call
        this._value++;
    }

    // final method
    public void Reset()
    {
        this._name = "InheritanceTestObject";
        this._value = 0;
    }

    // this call
    public void IncrementTwice()
    {
        this.Increment();
        this.Increment();
    }

    // protected method call
    public void Todo()
    {
        ProtectedTodo();
    }

    protected virtual void ProtectedTodo()
    {
    }

    // "internal virtual" is not supported on net 1.0 CLR
    // see http://support.microsoft.com/?scid=kb%3Ben-us%3B317129&x=11&y=12
    internal virtual void InternalToDo()
    {
    }

    internal protected virtual void InternalProtectedToDo()
    {
    }
}

public class DerivedInheritanceTestObject : InheritanceTestObject
{
}
