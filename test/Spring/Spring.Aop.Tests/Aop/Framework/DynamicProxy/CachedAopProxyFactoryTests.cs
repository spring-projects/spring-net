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

using System.Reflection;
using AopAlliance.Aop;
using NUnit.Framework;
using Spring.Objects;
using Spring.Aop.Support;

namespace Spring.Aop.Framework.DynamicProxy;

/// <summary>
/// Unit tests for the CachedAopProxyFactoryTests class.
/// </summary>
/// <author>Bruno Baia</author>
[TestFixture]
public sealed class CachedAopProxyFactoryTests : DefaultAopProxyFactoryTests
{
    protected override IAopProxy CreateAopProxy(ProxyFactory advisedSupport)
    {
        //            return (IAopProxy) advisedSupport.GetProxy();
        IAopProxyFactory apf = new CachedAopProxyFactory();
        return apf.CreateAopProxy(advisedSupport);
    }

    [SetUp]
    public void SetUp()
    {
        CachedAopProxyFactory.ClearCache();
    }

    [Test]
    public void DoesNotCacheWithDifferentBaseType()
    {
        // Decorated-based proxy (BaseType == TargetType)
        ProxyFactory advisedSupport = new ProxyFactory(new TestObject());
        advisedSupport.ProxyTargetType = true;
        CreateAopProxy(advisedSupport);

        // Composition-based proxy (BaseType = BaseCompositionAopProxy)
        advisedSupport = new ProxyFactory(new TestObject());
        advisedSupport.ProxyTargetType = false;
        CreateAopProxy(advisedSupport);

        AssertAopProxyTypeCacheCount(2);
    }

    [Test]
    public void DoesNotCacheWithDifferentTargetType()
    {
        ProxyFactory advisedSupport = new ProxyFactory(new BadCommand());
        CreateAopProxy(advisedSupport);

        advisedSupport = new ProxyFactory(new GoodCommand());
        CreateAopProxy(advisedSupport);

        AssertAopProxyTypeCacheCount(2);
    }

    [Test]
    public void DoesNotCacheWithDifferentProxyTargetAttributes()
    {
        ProxyFactory advisedSupport = new ProxyFactory(new GoodCommand());
        advisedSupport.ProxyTargetAttributes = true;
        CreateAopProxy(advisedSupport);

        advisedSupport = new ProxyFactory(new GoodCommand());
        advisedSupport.ProxyTargetAttributes = false;
        CreateAopProxy(advisedSupport);

        AssertAopProxyTypeCacheCount(2);
    }

    [Test]
    public void DoesNotCacheWithDifferentInterfaces()
    {
        ProxyFactory advisedSupport = new ProxyFactory(new TestObject());
        CreateAopProxy(advisedSupport);

        advisedSupport = new ProxyFactory(new TestObject());
        advisedSupport.AddInterface(typeof(IPerson));
        CreateAopProxy(advisedSupport);

        AssertAopProxyTypeCacheCount(2);

        // Same with Introductions
        advisedSupport = new ProxyFactory(new TestObject());
        TimestampIntroductionInterceptor ti = new TimestampIntroductionInterceptor();
        ti.TimeStamp = new DateTime(666L);
        IIntroductionAdvisor introduction = new DefaultIntroductionAdvisor(ti, typeof(ITimeStamped));
        advisedSupport.AddIntroduction(introduction);
        CreateAopProxy(advisedSupport);

        AssertAopProxyTypeCacheCount(3);
    }

    [Test]
    public void DoesCacheWithTwoDecoratorBasedProxy()
    {
        ProxyFactory advisedSupport = new ProxyFactory(new TestObject());
        advisedSupport.ProxyTargetType = true;
        CreateAopProxy(advisedSupport);

        advisedSupport = new ProxyFactory(new TestObject());
        advisedSupport.ProxyTargetType = true;
        CreateAopProxy(advisedSupport);

        AssertAopProxyTypeCacheCount(1);
    }

    [Test]
    public void DoesCacheWithTwoCompositionBasedProxy()
    {
        ProxyFactory advisedSupport = new ProxyFactory(new TestObject());
        CreateAopProxy(advisedSupport);

        advisedSupport = new ProxyFactory(new TestObject());
        CreateAopProxy(advisedSupport);

        AssertAopProxyTypeCacheCount(1);
    }

    // a proxy type holds which introduction answers each interface
    [Test]
    public void DoesNotShareATypeBetweenIntroductionsInAnotherOrder()
    {
        object first = CreateIntroducing(new FirstMixin(), new SecondMixin());
        object second = CreateIntroducing(new SecondMixin(), new FirstMixin());

        foreach (object proxy in new[] { first, second })
        {
            Assert.That(((IFirst) proxy).First(), Is.EqualTo("first"));
            Assert.That(((ISecond) proxy).Second(), Is.EqualTo("second"));
        }
    }

    // and whether it can be serialized
    [Test]
    public void DoesNotShareATypeBetweenASerializableConfigurationAndOneThatIsNot([Values] bool serializableFirst)
    {
        IAdvice[] advices = [new SerializableAdvice(), new OtherAdvice()];
        if (!serializableFirst)
        {
            Array.Reverse(advices);
        }

        foreach (IAdvice advice in advices)
        {
            // without the attributes of the target, which would bring [Serializable] with them
            ProxyFactory factory = new(new SerializableCommand()) { ProxyTargetAttributes = false };
            factory.AddAdvice(advice);
            object proxy = CreateAopProxy(factory).GetProxy();

            Assert.That(proxy.GetType().IsDefined(typeof(SerializableAttribute), false), Is.EqualTo(advice is SerializableAdvice));
        }
    }

    private object CreateIntroducing(params IAdvice[] mixins)
    {
        ProxyFactory factory = new(new GoodCommand());
        foreach (IAdvice mixin in mixins)
        {
            factory.AddIntroduction(new DefaultIntroductionAdvisor(mixin));
        }

        return CreateAopProxy(factory).GetProxy();
    }

    private void AssertAopProxyTypeCacheCount(int count)
    {
        Assert.That(CachedAopProxyFactory.CountCachedTypes, Is.EqualTo(count));
    }

    public interface ICommand
    {
        void Execute();
    }

    public sealed class BadCommand : ICommand
    {
        public void Execute()
        {
            throw new NotImplementedException();
        }
    }

    public sealed class GoodCommand : ICommand
    {
        public void Execute()
        {
        }
    }

    [Serializable]
    public sealed class SerializableCommand : ICommand
    {
        public void Execute()
        {
        }
    }

    [Serializable]
    public sealed class SerializableAdvice : IMethodBeforeAdvice
    {
        public void Before(MethodInfo method, object[] args, object target)
        {
        }
    }

    public sealed class OtherAdvice : IMethodBeforeAdvice
    {
        public void Before(MethodInfo method, object[] args, object target)
        {
        }
    }

    public interface IFirst
    {
        string First();
    }

    public interface ISecond
    {
        string Second();
    }

    public sealed class FirstMixin : IFirst, IAdvice
    {
        public string First() => "first";
    }

    public sealed class SecondMixin : ISecond, IAdvice
    {
        public string Second() => "second";
    }
}
