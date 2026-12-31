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

using AopAlliance.Aop;
using NUnit.Framework;
using Spring.Aop;
using Spring.Aop.Framework;
using Spring.Aop.Support;
using Spring.Context.Support;
using Spring.Dao.Support;
using Spring.Objects;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Support;
using Spring.Stereotype;

namespace Spring.Dao.Attributes;

/// <summary>
/// Unit tests for PersistenceExceptionTranslationPostProcessor. Does not test
/// translation; there are separate unit tests for the Spring AOP Advisor.
/// Just checks whether proxying occurs correctly,
/// </summary>
/// <author>Rod Johnson</author>
/// <author>Mark Pollack (.NET)</author>
/// <version>$Id:$</version>
[TestFixture]
public class PersistenceExceptionTranslationPostProcessorTests
{
    [SetUp]
    public void Setup()
    {
    }

    [Test]
    public void FailsWithNoPersistenceExceptionTranslators()
    {
        GenericApplicationContext gac = new GenericApplicationContext();
        gac.RegisterObjectDefinition("translator", new RootObjectDefinition(typeof(PersistenceExceptionTranslationPostProcessor)));
        gac.RegisterObjectDefinition("proxied", new RootObjectDefinition(typeof(StereotypedRepositoryInterfaceImpl)));
        try
        {
            gac.Refresh();
            Assert.Fail("Should fail with no translators");
        }
        catch (ObjectsException)
        {
            // expected.
        }
    }

    [Test]
    public void ProxiesCorrectly()
    {
        GenericApplicationContext gac = new GenericApplicationContext();
        gac.RegisterObjectDefinition("translator", new RootObjectDefinition(typeof(PersistenceExceptionTranslationPostProcessor)));
        gac.RegisterObjectDefinition("notProxied", new RootObjectDefinition(typeof(RepositoryInterfaceImpl)));
        gac.RegisterObjectDefinition("proxied",
            new RootObjectDefinition(typeof(StereotypedRepositoryInterfaceImpl)));
        gac.RegisterObjectDefinition("chainedTranslator",
            new RootObjectDefinition(typeof(ChainedPersistenceExceptionTranslator)));
        gac.Refresh();

        IRepositoryInterface shouldNotBeProxied = (IRepositoryInterface) gac.GetObject("notProxied");
        Assert.That(AopUtils.IsAopProxy(shouldNotBeProxied), Is.False);

        IRepositoryInterface shouldBeProxied = (IRepositoryInterface) gac.GetObject("proxied");
        Assert.That(AopUtils.IsAopProxy(shouldBeProxied), Is.True);

        CheckWillTranslateExceptions(shouldBeProxied);
    }

    [Test]
    public void ProxiesARepositoryWhoseMethodsAreAllExplicit()
    {
        GenericApplicationContext gac = new GenericApplicationContext();
        gac.RegisterObjectDefinition("translator", new RootObjectDefinition(typeof(PersistenceExceptionTranslationPostProcessor)));
        gac.RegisterObjectDefinition("proxied", new RootObjectDefinition(typeof(ExplicitRepository)));
        gac.RegisterObjectDefinition("chainedTranslator",
            new RootObjectDefinition(typeof(ChainedPersistenceExceptionTranslator)));
        gac.Refresh();

        IRepositoryInterface repository = (IRepositoryInterface) gac.GetObject("proxied");
        Assert.That(AopUtils.IsAopProxy(repository), Is.True);

        CheckWillTranslateExceptions(repository);
    }

    // the post processor can't add its advisor to the frozen proxy that the factory object hands out
    [Test]
    public void TranslatesForAFrozenProxy([Values] bool proxyTargetAttributes)
    {
        RootObjectDefinition proxied = new(typeof(FrozenRepositoryFactoryObject));
        proxied.PropertyValues.Add("ProxyTargetAttributes", proxyTargetAttributes);

        object repository = GetFromContext(proxied);

        Assert.That(((IStamped) repository).Stamp(), Is.EqualTo("stamped"));
        Assert.That(() => ((IRepositoryInterface) repository).Throws(), Throws.InstanceOf<DataAccessException>());
    }

    // the factory object is IAdvised itself, so it has the advisor already when it makes its frozen proxy
    [Test]
    public void TranslatesForAFrozenProxyFactoryObject()
    {
        RootObjectDefinition proxied = new(typeof(ProxyFactoryObject));
        proxied.PropertyValues.Add("IsFrozen", true);
        proxied.PropertyValues.Add("Target", new ThrowingRepository());

        object repository = GetFromContext(proxied);

        Assert.That(() => ((IRepositoryInterface) repository).Throws(), Throws.InstanceOf<DataAccessException>());
        Assert.That(((IAdvised) repository).IsFrozen, Is.True);
    }

    // the post processor copies its own flags to the proxy that it makes, which it must configure before freezing it
    [Test]
    public void TranslatesWithAFrozenPostProcessor([Values] bool behindAFrozenProxy)
    {
        RootObjectDefinition proxied = new(behindAFrozenProxy ? typeof(FrozenRepositoryFactoryObject) : typeof(ThrowingRepository));

        object repository = GetFromContext(proxied, postProcessorIsFrozen: true);

        Assert.That(() => ((IRepositoryInterface) repository).Throws(), Throws.InstanceOf<DataAccessException>());
        Assert.That(((IAdvised) repository).IsFrozen, Is.True);
    }

    private static object GetFromContext(RootObjectDefinition proxied, bool postProcessorIsFrozen = false)
    {
        GenericApplicationContext context = new();
        RootObjectDefinition translator = new(typeof(PersistenceExceptionTranslationPostProcessor));
        translator.PropertyValues.Add("IsFrozen", postProcessorIsFrozen);
        context.RegisterObjectDefinition("translator", translator);
        context.RegisterObjectDefinition("exceptionTranslator", new RootObjectDefinition(typeof(TranslatorOfEverything)));
        context.RegisterObjectDefinition("proxied", proxied);
        context.Refresh();
        return context.GetObject("proxied");
    }

    public class TranslatorOfEverything : IPersistenceExceptionTranslator
    {
        public DataAccessException TranslateExceptionIfPossible(Exception ex) => new InvalidDataAccessApiUsageException("translated", ex);
    }

    [Repository]
    public class ThrowingRepository : IRepositoryInterface
    {
        void IRepositoryInterface.Throws() => throw new PersistenceException();
    }

    public interface IStamped
    {
        string Stamp();
    }

    public class Stamp : IStamped, IAdvice
    {
        string IStamped.Stamp() => "stamped";
    }

    public class FrozenRepositoryFactoryObject : IFactoryObject
    {
        public bool ProxyTargetAttributes { get; set; }

        public Type ObjectType => typeof(IRepositoryInterface);

        public bool IsSingleton => true;

        public object GetObject()
        {
            ProxyFactory factory = new(new ThrowingRepository());
            factory.AddIntroduction(new DefaultIntroductionAdvisor(new Stamp()));
            factory.ProxyTargetAttributes = ProxyTargetAttributes;
            factory.IsFrozen = true;
            return factory.GetProxy();
        }
    }

    [Repository]
    public class ExplicitRepository : IRepositoryInterface
    {
        void IRepositoryInterface.Throws()
        {
        }
    }

    private void CheckWillTranslateExceptions(object o)
    {
        IAdvised advised = o as IAdvised;
        Assert.That(advised, Is.Not.Null);
        foreach (IAdvisor advisor in advised.Advisors)
        {
            PersistenceExceptionTranslationAdvisor peta = advisor as PersistenceExceptionTranslationAdvisor;
            if (peta != null) return;
        }

        Assert.Fail("No translation");
    }
}
