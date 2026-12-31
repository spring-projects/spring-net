using NUnit.Framework;
using Spring.Objects.Factory.Config;
using Spring.TestSupport;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// The factory of a folder configures the pages that the factory of the application defines.
/// </summary>
[TestFixture]
public sealed class WebObjectFactoryParentDefinitionTests
{
    public sealed class Page
    {
        public string Title { get; set; }
    }

    [Test]
    public void FolderFactoryConfiguresPagesWithADefinitionOfTheRoot()
    {
        using (new VirtualEnvironmentMock("/somedir/some.file", null, null, "/", true))
        {
            var root = new WebObjectFactory("/", false);
            var definition = new RootWebObjectDefinition(typeof(Page), new ConstructorArgumentValues(), new MutablePropertyValues())
            {
                IsSingleton = false
            };
            definition.PropertyValues.Add("Title", "configured");
            root.RegisterObjectDefinition("page.aspx", definition);
            var folder = new WebObjectFactory("/somedir/", false, root);

            for (int request = 0; request < 2; request++)
            {
                var page = new Page();
                folder.ConfigureObject(page, "page.aspx");
                Assert.That(page.Title, Is.EqualTo("configured"));
            }
        }
    }
}
