namespace Shop.Introductions
{
    public interface IProduct
    {
        string Name { get; }
    }

    public class Product(string name) : IProduct
    {
        public string Name => name;
    }

    #region introductions-mixin
    public interface IArchivable
    {
        bool Archived { get; set; }
    }

    // IAdvice is empty. It marks the class as something that a proxy can use.
    public class Archivable : IArchivable, AopAlliance.Aop.IAdvice
    {
        public bool Archived { get; set; }
    }
    #endregion
}

namespace Shop.Introductions
{
    #region introductions-configuration
    using Spring.Aop.Framework;
    using Spring.Context.Attributes;
    using Spring.Objects.Factory.Support;

    [Configuration]
    public class ProductConfiguration
    {
        [ObjectDef, Scope(ObjectScope.Prototype)]
        public virtual Archivable Archivable() => new();

        [ObjectDef]
        public virtual ProxyFactoryObject Coffee() => new()
        {
            Target = new Product("coffee"),
            IntroductionNames = ["Archivable"]
        };
    }
    #endregion

    [Configuration]
    public class TwoProductsConfiguration : ProductConfiguration
    {
        [ObjectDef]
        public virtual ProxyFactoryObject Tea() => new()
        {
            Target = new Product("tea"),
            IntroductionNames = ["Archivable"]
        };
    }
}

namespace Shop.Introductions
{
    using Spring.Aop.Framework;
    using Spring.Context.Attributes;

    public interface ILabel
    {
        string Text { get; }
    }

    public class Label : ILabel, AopAlliance.Aop.IAdvice, ITargetAware
    {
        public IAopProxy TargetProxy { get; set; }

        public string Text => "Buy " + ((IProduct) TargetProxy).Name;
    }

    [Configuration]
    public class SharedMixinConfiguration
    {
        [ObjectDef]
        public virtual Archivable Archivable() => new();

        [ObjectDef]
        public virtual Label Label() => new();

        [ObjectDef]
        public virtual ProxyFactoryObject Coffee() => new() { Target = new Product("coffee"), IntroductionNames = ["Archivable", "Label"] };

        [ObjectDef]
        public virtual ProxyFactoryObject Tea() => new() { Target = new Product("tea"), IntroductionNames = ["Archivable"] };
    }
}

namespace Shop.Introductions
{
    using Spring.Aop.Framework.AutoProxy;
    using Spring.Aop.Support;
    using Spring.Context.Attributes;

    #region introductions-many
    public class ArchivableAdvisor() : DefaultIntroductionAdvisor(new Archivable(), typeof(IArchivable))
    {
        public override bool Matches(Type type) => typeof(IProduct).IsAssignableFrom(type);
    }
    #endregion

    [Configuration]
    public class ManyProductsConfiguration
    {
        [ObjectDef]
        public virtual IProduct Coffee() => new Product("coffee");

        [ObjectDef]
        public virtual IProduct Tea() => new Product("tea");

        [ObjectDef]
        public virtual List<string> Names() => new();

        [ObjectDef]
        public virtual ArchivableAdvisor Archivable() => new();

        [ObjectDef]
        public virtual DefaultAdvisorAutoProxyCreator AutoProxy() => new();
    }
}

namespace Shop.Tests
{
    using NUnit.Framework;
    using Shop.Introductions;

    public class IntroductionTests
    {
        [Test]
        public void OneObject()
        {
            using var context = AspectContainer.Start<ProductConfiguration>();

            #region introductions-program
            var coffee = context.GetObject<IProduct>("Coffee");
            ((IArchivable) coffee).Archived = true;
            #endregion

            Assert.That(coffee.Name, Is.EqualTo("coffee"));
            Assert.That(((IArchivable) coffee).Archived, Is.True);
        }

        [Test]
        public void EachObjectHasItsOwnState()
        {
            using var context = AspectContainer.Start<TwoProductsConfiguration>();

            ((IArchivable) context.GetObject("Coffee")).Archived = true;

            Assert.That(((IArchivable) context.GetObject("Tea")).Archived, Is.False);
        }

        [Test]
        public void SingletonMixinIsShared()
        {
            using var context = AspectContainer.Start<SharedMixinConfiguration>();

            ((IArchivable) context.GetObject("Coffee")).Archived = true;

            Assert.That(((IArchivable) context.GetObject("Tea")).Archived, Is.True);
        }

        [Test]
        public void MixinThatUsesTheProduct()
        {
            using var context = AspectContainer.Start<SharedMixinConfiguration>();

            Assert.That(((ILabel) context.GetObject("Coffee")).Text, Is.EqualTo("Buy coffee"));
        }

        [Test]
        public void AnAdvisorIsSharedByAllObjects()
        {
            using var context = AspectContainer.Start<ManyProductsConfiguration>();

            ((IArchivable) context.GetObject("Coffee")).Archived = true;

            Assert.That(((IArchivable) context.GetObject("Tea")).Archived, Is.True);
            Assert.That(context.GetObject("Names"), Is.Not.InstanceOf<IArchivable>());
        }
    }
}
