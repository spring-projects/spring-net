using System.Web;
using System.Web.SessionState;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Attributes;
using Spring.Context.Support;
using Spring.Objects.Factory.Support;
using Spring.Stereotype;

namespace Shop.WebScopes
{
    public class Cart
    {
        public List<string> Products { get; } = [];
    }

    public class CartPage : System.Web.UI.Page
    {
        public Cart Cart { get; set; }

        protected override void OnLoad(EventArgs e)
        {
            if (Request.QueryString["add"] is { } product)
            {
                Cart.Products.Add(product);
            }
        }
    }

    // The container creates a handler before ASP.NET loads the session, so the cart can't be a property.
    public class CartHandler : IHttpHandler, IRequiresSessionState
    {
        public bool IsReusable => false;

        public void ProcessRequest(HttpContext context)
        {
            var cart = ContextRegistry.GetContext().GetObject<Cart>("cart");
            context.Response.Write(string.Join(" ", cart.Products));
        }
    }

    #region web-scopes-lookup-class
    public abstract class Totals
    {
        protected abstract Cart CurrentCart();

        public int Count() => CurrentCart().Products.Count;
    }
    #endregion

    public class KeepingTotals(Cart cart)
    {
        public int Count() => cart.Products.Count;
    }

    public class Visit : IDisposable
    {
        public static int Disposed { get; private set; }

        public void Dispose() => Disposed++;
    }

    [Component("scannedCart"), Scope(ObjectScope.Session)]
    public class ScannedCart : Cart;

    [Configuration]
    public class CartConfiguration
    {
        [ObjectDef, Scope(ObjectScope.Session), Lazy]
        public virtual Cart ConfiguredCart() => new Cart();
    }

    public class ScopesPage : System.Web.UI.Page
    {
        public Cart Cart { get; set; }
        public Cart ScannedCart { get; set; }
        public Totals Totals { get; set; }
        public KeepingTotals KeepingTotals { get; set; }
        public Visit Visit { get; set; }
        public Visit SameVisit { get; set; }

        protected override void OnLoad(EventArgs e)
        {
            if (Request.QueryString["add"] is { } product)
            {
                Cart.Products.Add(product);
                ScannedCart.Products.Add(product);
            }
        }
    }
}

namespace Shop.Tests
{
    public class WebScopesTests
    {
        private readonly WebHost _shop = WebHost.Of("WebForms");

        // The singleton of the page keeps this cart.
        [OneTimeSetUp]
        public void FirstVisitor() => _shop.NewVisitor().Get("Scopes.aspx?add=books");

        [Test]
        public void EachVisitorHasACart()
        {
            _shop.NewVisitor().Get("CartPage.aspx?add=books");
            Assert.That(_shop.Get("CartPage.aspx?add=coffee").Text, Is.EqualTo("books coffee"));
            Assert.That(_shop.NewVisitor().Get("CartPage.aspx?add=tea").Text, Is.EqualTo("tea"));
        }

        [Test]
        public void HandlerGetsTheCartInProcessRequest()
        {
            _shop.NewVisitor().Get("CartPage.aspx?add=books");
            Assert.That(_shop.Get("cart.ashx").Text, Is.EqualTo("books"));
            Assert.That(_shop.NewVisitor().Get("cart.ashx").Text, Is.Empty);
        }

        [Test]
        public void SingletonThatKeepsACartServesAllVisitorsWithTheFirst()
        {
            Assert.That(_shop.NewVisitor().Get("Scopes.aspx").Text,
                Does.StartWith("cart 0, totals 0, keeping 1, scanned 0, same visit True"));

            _shop.Get("Scopes.aspx?add=coffee");
            Assert.That(_shop.Get("Scopes.aspx?add=tea").Text,
                Does.StartWith("cart 2, totals 2, keeping 1, scanned 2, same visit True"));
        }

        [Test]
        public void MethodOfAConfigurationClassCannotHaveSessionScope()
        {
            Assert.That(_shop.Get("ScopeOfMethod.aspx").Text, Does.Contain("ObjectCurrentlyInCreationException"));
        }

        [Test]
        public void ObjectOfARequestIsDisposedAtItsEnd()
        {
            var before = int.Parse(_shop.Get("Scopes.aspx").Text.Split(' ').Last());

            Assert.That(_shop.Get("Scopes.aspx").Text, Does.EndWith("disposed " + (before + 1)));
        }
    }
}
