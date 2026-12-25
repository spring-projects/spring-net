using NUnit.Framework;
using Spring.Context.Support;
using Spring.Core.IO;
using Spring.Web.Mvc;

namespace Shop.Mvc5
{
    using System.Web.Http;
    using System.Web.Mvc;
    using System.Web.Routing;
    using Spring.Context.Attributes;
    using Spring.Objects.Factory.Attributes;
    using Spring.Objects.Factory.Support;
    using Spring.Stereotype;
    using Spring.Web.Mvc;

    public class OrderRepository
    {
        public IReadOnlyList<string> OpenOrders() => ["books", "coffee"];
    }

    #region mvc5-application
    public class ShopApplication : SpringMvcApplication
    {
        protected void Application_Start()
        {
            RouteTable.Routes.MapHttpRoute("Api", "api/{controller}");
            RouteTable.Routes.MapRoute("Default", "{controller}/{action}", new { action = "Index" });
        }
    }
    #endregion

    public class CompleteShopApplication : ShopApplication
    {
        // ASP.NET calls only one Application_Start, which is that of the base class.
        public override void Init()
        {
            base.Init();
            #region mvc5-filter-factory
            ControllerBuilder.Current.SetControllerFactory(new SpringControllerFactory());
            #endregion
        }
    }

    #region mvc5-controllers
    public class OrdersController(OrderRepository orders) : Controller
    {
        public ActionResult Index() => Content(string.Join(", ", orders.OpenOrders()));
    }

    public class OrdersApiController(OrderRepository orders) : ApiController
    {
        public IEnumerable<string> Get() => orders.OpenOrders();
    }
    #endregion

    #region mvc5-scan-class
    [Component, Scope(ObjectScope.Prototype)]
    public class ProductsController : Controller
    {
        private readonly OrderRepository _orders;

        [Autowired]
        public ProductsController(OrderRepository orders) => _orders = orders;

        public ActionResult Index() => Content(_orders.OpenOrders().Count + " products");
    }
    #endregion

    public class PlainController : Controller
    {
        [OrderCount, HandleError]
        public ActionResult Index() => Content("plain");
    }

    public class CartController : Controller
    {
        public ActionResult Index() => Content("cart");
    }

    public class Cart : IDisposable
    {
        public static int Created { get; private set; }
        public static int Disposed { get; private set; }

        public Cart() => Created++;

        public void Dispose() => Disposed++;
    }

    public class OnceController : Controller
    {
        public ActionResult Index() => Content("once");
    }

    public class Visit;

    public class VisitController : Controller
    {
        public Visit Visit { get; set; }

        public ActionResult Index() => Content(Visit.GetHashCode().ToString());
    }

    #region mvc5-filter
    public class OrderCountAttribute : ActionFilterAttribute
    {
        public OrderRepository Orders { get; set; }

        public override void OnActionExecuted(ActionExecutedContext context)
            => context.HttpContext.Response.AddHeader("X-Orders", Orders.OpenOrders().Count.ToString());
    }
    #endregion
}

namespace Shop.Tests
{
    public class Mvc5Tests
    {
        private readonly WebHost _shop = WebHost.Of("Mvc5");

        [TestCase("orders", "books, coffee")]
        [TestCase("products", "2 products")]
        [TestCase("plain", "plain", Description = "A controller that the container doesn't know")]
        [TestCase("api/ordersapi", "[\"books\",\"coffee\"]")]
        public void ControllerAnswers(string url, string text)
        {
            Assert.That(_shop.Get(url).Text, Is.EqualTo(text));
            Assert.That(_shop.Get(url).Text, Is.EqualTo(text), "the second time");
        }

        [Test]
        public void SingletonControllerAnswersOnce()
        {
            Assert.That(_shop.Get("once").Text, Is.EqualTo("once"));
            Assert.That(_shop.Get("once").Text, Does.Contain("A single instance of controller 'Shop.Mvc5.OnceController' cannot be used to handle multiple requests"));
        }

        [Test]
        public void RequestScopeWorks()
        {
            var first = _shop.Get("visit").Text;
            var second = _shop.Get("visit").Text;

            Assert.That(int.Parse(first), Is.Not.EqualTo(int.Parse(second)));
        }

        [Test]
        public void ObjectWithTheNameOfAControllerHidesIt()
        {
            Assert.That(_shop.Get("cart").Text, Does.Contain("'Spring.Web.Mvc.SpringControllerFactory' did not return a controller for the name 'cart'"));
        }

        [Test]
        public void ChildContainerOfWebApiIsCreatedForEachRequestAndNeverDisposed()
        {
            using var context = new GenericApplicationContext();
            context.Refresh();
            ContextRegistry.RegisterContext(context);
            try
            {
                var resolver = new SpringWebApiDependencyResolver(context);
                resolver.AddChildApplicationContextConfigurationResource(new StringResource(
                    "<objects xmlns='http://www.springframework.net'><object type='Shop.Mvc5.Cart, Shop' /></objects>"));

                using (resolver.BeginScope())
                {
                }

                using (resolver.BeginScope())
                {
                }

                Assert.That(Shop.Mvc5.Cart.Created, Is.EqualTo(2));
                Assert.That(Shop.Mvc5.Cart.Disposed, Is.EqualTo(0));
            }
            finally
            {
                ContextRegistry.Clear();
            }
        }

        [Test]
        public void FilterIsFilled()
        {
            Assert.That(_shop.Get("plain").Headers["X-Orders"], Is.EqualTo("2"));
        }
    }
}
