using System.Collections;
using System.Configuration;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using Spring.Core.TypeConversion;
using Spring.Expressions;
using Spring.Objects.Factory.Config;

namespace Shop.Tests
{
    public static class ReferencePage
    {
        private static readonly string s_repository = Path.GetFullPath(Path.Combine(Folder(), "..", "..", "..", ".."));

        private static string Folder([CallerFilePath] string file = null) => Path.GetDirectoryName(file);

        public static string Read(string page) => File.ReadAllText(InRepository($"docs/_content/docs/4.x/reference/{page}.md")).Replace("\r\n", "\n");

        public static string InRepository(string path) => Path.Combine(s_repository, path);

        // The words that a page writes as code, outside of its code blocks.
        public static HashSet<string> Names(params string[] pages)
        {
            var text = Regex.Replace(string.Join("\n", pages.Select(Read)), "^```.*?^```", "", RegexOptions.Multiline | RegexOptions.Singleline);
            var spans = Regex.Matches(text, "`([^`]+)`").Cast<Match>().Select(match => match.Groups[1].Value).ToList();
            return new HashSet<string>(spans.Concat(spans.SelectMany(span => Regex.Matches(span, @"[\w.\-]+").Cast<Match>()).Select(match => match.Value)));
        }
    }

    // The reference pages are written by hand. These tests fail when the code has a name that the page lacks.
    public class CompletenessTests
    {
        private static void AssertComplete(IEnumerable<string> names, params string[] pages)
        {
            var expected = names.Distinct().ToList();
            Assert.That(expected, Is.Not.Empty);
            Assert.That(expected.Except(ReferencePage.Names(pages)), Is.Empty, "names that the page does not have");
        }

        [TestCase("xml-objects", "Spring.Core/Objects/Factory/Xml/spring-objects-2.0.xsd")]
        [TestCase("xml-context-aop-tx", "Spring.Core/Context/Config/spring-context-2.0.xsd")]
        [TestCase("xml-context-aop-tx", "Spring.Aop/Aop/Config/spring-aop-1.1.xsd")]
        [TestCase("xml-context-aop-tx", "Spring.Data/Transaction/Config/spring-tx-1.1.xsd")]
        [TestCase("xml-context-aop-tx", "Spring.Data/Data/Config/spring-database-1.3.xsd")]
        [TestCase("xml-validation-nms", "Spring.Core/Validation/Config/spring-validation-1.3.xsd")]
        [TestCase("xml-validation-nms", "Spring.Messaging.Nms/Messaging/Nms/Config/spring-nms-1.3.xsd")]
        public void ElementsAndAttributes(string page, string schema)
        {
            XNamespace xsd = "http://www.w3.org/2001/XMLSchema";
            var document = XDocument.Load(ReferencePage.InRepository("src/Spring/" + schema));

            AssertComplete(
                document.Descendants().Where(node => node.Name == xsd + "element" || node.Name == xsd + "attribute").Select(node => (string) node.Attribute("name")).OfType<string>(),
                page);
        }

        [Test]
        public void Attributes()
        {
            string[] notForUse =
            [
                "BaseCache", // abstract
                "ConfigXml", // an attribute of an XML document
                "DefaultTransaction", "RuleBasedTransaction", "ObjectMetadata" // not derived from Attribute
            ];

            AssertComplete(
                Directory.EnumerateFiles(ReferencePage.InRepository("src/Spring"), "*Attribute.cs", SearchOption.AllDirectories)
                    .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"class (\w+)Attribute\s*:").Cast<Match>())
                    .Select(match => match.Groups[1].Value)
                    .Except(notForUse),
                "attributes");
        }

        [TestCase("dbproviders.xml")]
        [TestCase("dbproviders_netcore.xml")]
        public void Providers(string file)
        {
            var document = XDocument.Load(ReferencePage.InRepository("src/Spring/Spring.Data/Data/Common/" + file));

            AssertComplete(
                document.Root.Elements().SelectMany(node => node.Attributes().Where(attribute => attribute.Name == "id" || attribute.Name == "alias")).Select(attribute => attribute.Value),
                "providers");
        }

        [Test]
        public void Converters()
        {
            TypeConverterRegistry.GetConverter(typeof(string[]));
            var converters = (IDictionary) typeof(TypeConverterRegistry).GetField("converters", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

            AssertComplete(
                converters.Keys.Cast<Type>().Where(type => type.Assembly != typeof(CompletenessTests).Assembly).Select(type => type.Name),
                "converters-and-variables");
        }

        [Test]
        public void VariableSources() =>
            AssertComplete(Implementations(typeof(IVariableSource)).Select(type => type.Name), "converters-and-variables");

        [Test]
        public void SectionHandlers() =>
            AssertComplete(Implementations(typeof(IConfigurationSectionHandler)).Select(type => type.FullName), "xml-app-config");

        private static IEnumerable<Type> Implementations(Type contract) =>
            typeof(IVariableSource).Assembly.GetExportedTypes().Where(type => contract.IsAssignableFrom(type) && !type.IsAbstract);

        [Test]
        public void ExpressionOperators()
        {
            var grammar = File.ReadAllText(ReferencePage.InRepository("src/Spring/Spring.Core/Expressions/ExpressionGrammar.parlot.cs"));
            var text = ReferencePage.Read("expression-language") + ReferencePage.Read("expression-collections");
            var tokens = Regex.Matches(grammar, @"Terms\.(?:Keyword|Text|Char|Scan)\((?:Scan\w+, )?[""'](.+?)[""']").Cast<Match>().Select(match => match.Groups[1].Value).ToList();

            Assert.That(tokens, Has.Count.GreaterThan(30));
            Assert.That(tokens.Where(token => !text.Contains(token)), Is.Empty, "tokens that the pages do not have");
        }

        [Test]
        public void ExpressionFunctions()
        {
            var functions = new[] { "collectionProcessorMap", "extensionMethodProcessorMap" }
                .Select(field => (IDictionary) typeof(MethodNode).GetField(field, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null))
                .SelectMany(map => map.Keys.Cast<string>());

            var text = ReferencePage.Read("expression-language") + ReferencePage.Read("expression-collections");
            Assert.That(functions.Where(function => !text.Contains(function + "(")), Is.Empty, "functions that the pages do not have");
        }
    }
}
