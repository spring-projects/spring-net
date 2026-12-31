using System.Web;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.Objects.Factory;
using Spring.Objects.Factory.Config;
using Spring.Objects.Factory.Support;
using Spring.TestSupport;

namespace Spring.Web.Support;

/// <summary>
/// Pages in a folder that has a container of its own, a child of the root container.
/// </summary>
[TestFixture]
public class PageHandlerFactoryFolderContainerTests
{
    private const string Report = "/Admin/Report.aspx";

    private VirtualEnvironmentMock _environment;
    private GenericApplicationContext _root;
    private GenericApplicationContext _folder;

    [SetUp]
    public void SetUp()
    {
        _environment = new VirtualEnvironmentMock("/Test" + Report, null, null, "/Test", true);
        _root = new GenericApplicationContext();
        _folder = new GenericApplicationContext(_root);
    }

    [TearDown]
    public void TearDown()
    {
        HttpContext.Current = null;
        _folder.Dispose();
        _root.Dispose();
        _environment.Dispose();
    }

    [Test]
    public void NestedRequestConfiguresAPageOfTheRootInBothContainers()
    {
        Define(_root, typeof(RecordingHandler), singleton: false);
        Start();

        RecordingHandler handler = (RecordingHandler) NestedRequest();

        Assert.That(handler.Initializations, Is.EqualTo(2), "by the root, then by the folder");
        Assert.That(handler.SeenByTheFolder, Is.True);
    }

    [Test]
    public void NestedRequestConfiguresAPageOfTheFolderOnce()
    {
        Define(_folder, typeof(RecordingHandler), singleton: true);
        Start();

        RecordingHandler handler = (RecordingHandler) NestedRequest();

        Assert.That(handler, Is.SameAs(_folder.GetObject(Report)));
        Assert.That(handler.Initializations, Is.EqualTo(1));
    }

    [Test]
    public void NestedRequestGetsWhatAFactoryObjectOfTheFolderMakes()
    {
        _folder.DefaultListableObjectFactory.RegisterObjectDefinition(Report,
            new RootObjectDefinition(typeof(HandlerFactoryObject)));
        Start();

        Assert.That(NestedRequest(), Is.TypeOf<RecordingHandler>());
    }

    [Test]
    public void NestedRequestsDoNotConfigureASingletonHandlerOfTheRootAgain()
    {
        Define(_root, typeof(RecordingHandler), singleton: true);
        Start();

        NestedRequest();
        RecordingHandler handler = (RecordingHandler) NestedRequest();

        Assert.That(handler.Initializations, Is.EqualTo(1), "by the root, when it was made");
        Assert.That(handler.SeenByTheFolder, Is.False);
    }

    private static void Define(GenericApplicationContext container, Type type, bool singleton)
    {
        RootObjectDefinition definition = new RootObjectDefinition(type) { IsSingleton = singleton };
        definition.InitMethodName = nameof(RecordingHandler.Initialize);
        container.DefaultListableObjectFactory.RegisterObjectDefinition(Report, definition);
    }

    private void Start()
    {
        _root.Refresh();
        _folder.Refresh();
        _folder.ObjectFactory.AddObjectPostProcessor(new FolderPostProcessor());
    }

    /// <summary>
    /// Asks for the page as Server.Transfer() and Server.Execute() do: while another handler has the request.
    /// </summary>
    private IHttpHandler NestedRequest()
    {
        HttpContext context = new HttpContext(
            new HttpRequest(string.Empty, "http://localhost/Test" + Report, string.Empty),
            new HttpResponse(new StringWriter()));
        HttpContext.Current = context;
        context.Handler = new RecordingHandler();

        return new FolderPageHandlerFactory(_folder).GetHandler(context, "GET", "/Test" + Report, "Report.aspx");
    }

    private sealed class FolderPageHandlerFactory : PageHandlerFactory
    {
        private readonly IApplicationContext _context;

        public FolderPageHandlerFactory(IApplicationContext context)
        {
            _context = context;
        }

        protected override IApplicationContext GetContext(string virtualPath)
        {
            return _context;
        }
    }

    public class RecordingHandler : IHttpHandler
    {
        public int Initializations { get; private set; }

        public bool SeenByTheFolder { get; set; }

        public bool IsReusable => false;

        public void Initialize()
        {
            Initializations++;
        }

        public void ProcessRequest(HttpContext context)
        {
        }
    }

    public class HandlerFactoryObject : IFactoryObject
    {
        public object GetObject() => new RecordingHandler();

        public Type ObjectType => typeof(RecordingHandler);

        public bool IsSingleton => false;
    }

    private sealed class FolderPostProcessor : IObjectPostProcessor
    {
        public object PostProcessBeforeInitialization(object instance, string name)
        {
            if (instance is RecordingHandler handler)
            {
                handler.SeenByTheFolder = true;
            }

            return instance;
        }

        public object PostProcessAfterInitialization(object instance, string objectName)
        {
            return instance;
        }
    }
}
