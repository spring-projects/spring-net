using NUnit.Framework;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;

namespace Shop.Inheritance
{
    public class Mailer
    {
        public string Server { get; set; }

        public int Port { get; set; }

        public string From { get; set; }

        public IList<string> Copies { get; set; }

        public bool Connected { get; private set; }

        public void Connect() => Connected = true;
    }

    public class Server(string host, IList<string> names)
    {
        public Server(string host, string other, IList<string> names) : this(host + "+" + other, names)
        {
        }

        public string Host => host;

        public IList<string> Names => names;
    }

    #region definition-inheritance-code
    [Configuration]
    public class MailConfiguration
    {
        [ObjectDef]
        public virtual Mailer InvoiceMail() => Create("invoices@shop.example");

        [ObjectDef]
        public virtual Mailer NewsMail() => Create("news@shop.example", port: 587);

        private static Mailer Create(string from, int port = 25)
            => new Mailer { Server = "mail.shop.example", Port = port, From = from };
    }
    #endregion
}

namespace Shop.Tests
{
    using Shop.Inheritance;

    public class DefinitionInheritanceTests
    {
        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(MailConfiguration));
            context.Refresh();

            Assert.That(context.GetObject<Mailer>("InvoiceMail").Port, Is.EqualTo(25));
            Assert.That(context.GetObject<Mailer>("NewsMail").Port, Is.EqualTo(587));
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Container/definition-inheritance.xml");

            var invoices = context.GetObject<Mailer>("invoiceMail");
            var news = context.GetObject<Mailer>("newsMail");
            Assert.That((invoices.Server, invoices.Port, invoices.From), Is.EqualTo(("mail.shop.example", 25, "invoices@shop.example")));
            Assert.That((news.Server, news.Port, news.From), Is.EqualTo(("mail.shop.example", 587, "news@shop.example")));
        }

        [Test]
        public void WhatTheChildGets()
        {
            using var context = new XmlApplicationContext("file://~/Container/definition-inheritance.xml");
            var child = context.GetObject<Mailer>("child");

            Assert.That(child.Connected, "the init method is inherited");
            Assert.That(child.Copies, Is.EqualTo(new[] { "archive@shop.example", "boss@shop.example" }));
            Assert.That(context.IsSingleton("child"), "the scope is not inherited");
            Assert.That(((AbstractObjectFactory) context.ObjectFactory).GetMergedObjectDefinition("child", false).DependsOn,
                Is.EquivalentTo(new[] { "newsMail", "invoiceMail" }));
        }

        [Test]
        public void ConstructorArguments()
        {
            using var context = new XmlApplicationContext("file://~/Container/definition-inheritance.xml");

            Assert.That(context.GetObject<Server>("namedChild").Host, Is.EqualTo("child"));
            Assert.That(context.GetObject<Server>("namedChild").Names, Is.EqualTo(new[] { "child.example" }), "not merged");
            // Both are passed, so this calls the constructor with one more parameter.
            Assert.That(context.GetObject<Server>("unnamedChild").Host, Is.EqualTo("parent+child").Or.EqualTo("child+parent"));
        }

        [Test]
        public void AnAbstractDefinitionIsNoObject()
        {
            using var context = new XmlApplicationContext("file://~/Container/definition-inheritance.xml");

            Assert.That(context.GetObject("mail"), Is.InstanceOf<IObjectDefinition>());
            Assert.That(context.GetObject("withoutType"), Is.InstanceOf<IObjectDefinition>());
            Assert.That(context.GetObjects<Mailer>().Keys, Has.No.Member("prototypeMail"));
        }
    }
}
