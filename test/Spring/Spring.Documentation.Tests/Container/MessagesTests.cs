using System.Globalization;
using System.Resources;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;

namespace Shop.Messages
{
    #region messages-class
    public class ShippingMail(IMessageSource messages)
    {
        public string Subject(int order, DateTime day, CultureInfo customer)
            => messages.GetMessage("OrderShipped", customer, order, day);
    }
    #endregion

    #region messages-code
    [Configuration]
    public class MessageConfiguration
    {
        // The name matters: the container looks for an object called messageSource.
        [ObjectDef(Names = "messageSource")]
        public virtual IMessageSource MessageSource() => new ResourceSetMessageSource
        {
            ResourceManagers = [new ResourceManager("Shop.Container.MessagesTexts", typeof(ShippingMail).Assembly)]
        };

        [ObjectDef]
        public virtual ShippingMail ShippingMail() => new ShippingMail(MessageSource());
    }
    #endregion
}

namespace Shop.Tests
{
    using Shop.Messages;

    public class MessagesTests
    {
        private static readonly CultureInfo s_english = new("en-GB", useUserOverride: false);
        private static readonly CultureInfo s_finnish = new("fi-FI", useUserOverride: false);
        private static readonly DateTime s_day = new(2026, 12, 31);

        [Test]
        public void Code()
        {
            using var context = new CodeConfigApplicationContext();
            context.ScanWithTypeFilter(type => type == typeof(MessageConfiguration));
            context.Refresh();

            Check(context);
        }

        [Test]
        public void Xml()
        {
            using var context = new XmlApplicationContext("file://~/Container/messages.xml");

            Check(context);
        }

        private static void Check(IApplicationContext context)
        {
            var mail = context.GetObject<ShippingMail>();
            Assert.That(mail.Subject(7, s_day, s_english), Is.EqualTo("Order 7 ships on 31/12/2026."));
            Assert.That(mail.Subject(7, s_day, s_finnish), Is.EqualTo("Tilaus 7 lähtee 31.12.2026."));

            // The container is a message source too. What Finnish lacks comes from the neutral file.
            Assert.That(context.GetMessage("Email", s_finnish), Is.EqualTo("The email address"));
        }

        [Test]
        public void WithoutACulture()
        {
            using var context = new XmlApplicationContext("file://~/Container/messages.xml");
            var before = CultureInfo.CurrentUICulture;
            CultureInfo.CurrentUICulture = s_finnish;
            try
            {
                Assert.That(context.GetMessage("OrderShipped", 7, s_day), Is.EqualTo("Tilaus 7 lähtee 31.12.2026."));
            }
            finally
            {
                CultureInfo.CurrentUICulture = before;
            }
        }

        [Test]
        public void MissingMessages()
        {
            using var context = new XmlApplicationContext("file://~/Container/messages.xml");

            Assert.That(() => context.GetMessage("Nothing"), Throws.TypeOf<NoSuchMessageException>());
            #region messages-default
            var text = context.GetMessage("Nothing", "Thank you, {0}", CultureInfo.CurrentUICulture, "Ada");
            #endregion
            Assert.That(text, Is.EqualTo("Thank you, Ada"));

            ((ResourceSetMessageSource) context.MessageSource).UseCodeAsDefaultMessage = true;
            Assert.That(context.GetMessage("Nothing"), Is.EqualTo("Nothing"));
        }

        [Test]
        public void MessageInAMessage()
        {
            using var context = new XmlApplicationContext("file://~/Container/messages.xml");

            #region messages-nested
            var field = new DefaultMessageSourceResolvable("Email");
            var text = context.GetMessage("Required", CultureInfo.CurrentUICulture, field);
            #endregion

            Assert.That(text, Is.EqualTo("The email address is required."));

            var missing = new DefaultMessageSourceResolvable("Phone");
            Assert.That(context.GetMessage("Required", CultureInfo.CurrentUICulture, missing), Is.EqualTo(" is required."));
            var withKey = new DefaultMessageSourceResolvable(["Phone"], [], "Phone");
            Assert.That(context.GetMessage("Required", CultureInfo.CurrentUICulture, withKey), Is.EqualTo("Phone is required."));
        }
    }
}
