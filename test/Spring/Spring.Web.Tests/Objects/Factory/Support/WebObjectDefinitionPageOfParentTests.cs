using System.Web;
using NUnit.Framework;
using Spring.TestSupport;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// A definition that takes that of a page as its parent.
/// </summary>
[TestFixture]
public class WebObjectDefinitionPageOfParentTests
{
    private const string Template = "reportTemplate";
    private const string Name = "/Admin/Report.aspx";

    private VirtualEnvironmentMock _environment;
    private WebObjectFactory _factory;

    [SetUp]
    public void SetUp()
    {
        _environment = new VirtualEnvironmentMock("/Test" + Name, null, null, "/Test", true);
        _environment.VirtualPath2ArtifactsTable["/Test/Admin/Report.aspx"] = typeof(ReportPage);
        _environment.VirtualPath2ArtifactsTable["/Test/Admin/Summary.aspx"] = typeof(SummaryPage);
        _factory = new WebObjectFactory("/Test/Admin/", false);
        Register(Template, "~/Admin/Report.aspx", null).IsAbstract = true;
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
        _environment.Dispose();
    }

    [Test]
    public void ChildWithoutATypeOfItsOwnIsAPage()
    {
        Register(Name, null, Template);

        object first = _factory.GetObject(Name);
        object second = _factory.GetObject(Name);

        Assert.That(first, Is.TypeOf<ReportPage>());
        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(_factory.IsSingleton(Name), Is.False);
    }

    [Test]
    public void ChildWithAnotherPageIsThatPage()
    {
        Register(Name, "~/Admin/Summary.aspx", Template);

        Assert.That(MergedDefinition().PageName, Is.EqualTo("/Test/Admin/Summary.aspx"));
        Assert.That(_factory.GetObject(Name), Is.TypeOf<SummaryPage>());
    }

    [Test]
    public void ChildWithAClassIsNoPage()
    {
        Register(Name, typeof(TestObject).FullName, Template);

        Assert.That(MergedDefinition().IsPage, Is.False);
        Assert.That(_factory.GetObject(Name), Is.TypeOf<TestObject>());
    }

    [Test]
    public void ChildDefinitionOfAnotherKindWithAClassIsNoPage()
    {
        _factory.RegisterObjectDefinition(Name, new ChildObjectDefinition(Template) { ObjectType = typeof(TestObject) });

        Assert.That(MergedDefinition().IsPage, Is.False);
        Assert.That(_factory.GetObject(Name), Is.TypeOf<TestObject>());
    }

    // as the XML parser makes a definition
    private AbstractObjectDefinition Register(string name, string typeName, string parent)
    {
        AbstractObjectDefinition definition = new WebObjectDefinitionFactory().CreateObjectDefinition(typeName, parent, AppDomain.CurrentDomain);
        _factory.RegisterObjectDefinition(name, definition);
        return definition;
    }

    private IWebObjectDefinition MergedDefinition()
    {
        return (IWebObjectDefinition) _factory.GetMergedObjectDefinition(Name, true);
    }

    public class ReportPage : IHttpHandler
    {
        public bool IsReusable => false;

        public void ProcessRequest(HttpContext context)
        {
        }
    }

    public class SummaryPage : ReportPage
    {
    }
}
