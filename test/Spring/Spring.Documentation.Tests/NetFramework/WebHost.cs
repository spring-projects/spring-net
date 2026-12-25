using System.Collections;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Hosting;
using System.Xml.Linq;

namespace Shop.Tests;

/// <summary>
/// Runs a web application of this folder without a web server: ASP.NET compiles its pages and answers requests in an
/// AppDomain of its own, as it does in IIS.
/// </summary>
/// <remarks>
/// The classes behind the pages are in this assembly. A file such as Orders.aspx.resx.xml becomes Orders.aspx.resx here:
/// samples of the documentation are read from .xml files, and the build would compile a .resx file.
/// </remarks>
public sealed class WebHost : MarshalByRefObject
{
    private static readonly Dictionary<string, WebHost> s_started = [];

    private readonly Dictionary<string, string> _cookies = [];
    private string _acceptLanguage;
    private string _lastBody;

    /// <summary>The application in the folder of that name. It starts once, because a start takes seconds.</summary>
    public static WebHost Of(string application)
    {
        if (!s_started.TryGetValue(application, out var host))
        {
            host = s_started[application] = Start(application);
        }

        return host.NewVisitor();
    }

    private static WebHost Start(string application)
    {
        var output = AppDomain.CurrentDomain.BaseDirectory;
        var source = Path.Combine(output, "NetFramework", application);
        // Not below the folder of the program: tests of other pages scan that one, and would load the assemblies of the
        // last run from here, so that they can't be deleted.
        var target = Path.GetFullPath(Path.Combine(output, "..", "WebHost", application));
        if (Directory.Exists(target))
        {
            Directory.Delete(target, true);
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var name = file.Substring(source.Length + 1);
            Copy(file, Path.Combine(target, Regex.IsMatch(name, @"\.\w+\.xml$") ? Path.ChangeExtension(name, null) : name));
        }

        foreach (var file in Directory.GetFiles(output, "*.dll"))
        {
            Copy(file, Path.Combine(target, "bin", Path.GetFileName(file)));
        }

        // ASP.NET looks for the classes of pages in .dll files only.
        Copy(typeof(WebHost).Assembly.Location, Path.Combine(target, "bin", "Shop.dll"));
        CompleteConfiguration(target);

        return (WebHost) ApplicationHost.CreateApplicationHost(typeof(WebHost), "/shop", target);
    }

    public override object InitializeLifetimeService() => null;

    /// <summary>Forgets the session.</summary>
    public WebHost NewVisitor(string acceptLanguage = null)
    {
        _cookies.Clear();
        _acceptLanguage = acceptLanguage;
        return this;
    }

    public WebAnswer Get(string page) => Send(page, null);

    /// <summary>Fills in fields of the page that was read last, and presses a button of it.</summary>
    public WebAnswer Submit(string page, string button, params string[] fields)
    {
        var form = new Dictionary<string, string>();
        foreach (Match input in Regex.Matches(_lastBody, "<input [^>]*>"))
        {
            var name = Attribute(input.Value, "name");
            var type = Attribute(input.Value, "type");
            if (name != null && (type is "hidden" or "text" || input.Value.Contains("checked=")))
            {
                form[name] = Attribute(input.Value, "value") ?? "on";
            }
        }

        form[button] = "";
        foreach (var field in fields)
        {
            var parts = field.Split('=');
            form[parts[0]] = parts[1];
        }

        return Send(page, string.Join("&", form.Select(x => HttpUtility.UrlEncode(x.Key) + "=" + HttpUtility.UrlEncode(x.Value))));
    }

    private static string Attribute(string tag, string name)
        => Regex.Match(tag, $" {name}=\"(?<value>[^\"]*)\"") is { Success: true } match ? HttpUtility.HtmlDecode(match.Groups["value"].Value) : null;

    private WebAnswer Send(string page, string form)
    {
        using var output = new StringWriter();
        using var request = new Request(page, form, _acceptLanguage, _cookies, output);
        HttpRuntime.ProcessRequest(request);
        request.Wait();
        _lastBody = output.ToString();
        if (request.Status >= 400 && _lastBody.Contains("<!--"))
        {
            // ASP.NET writes the exceptions into a comment at the end.
            _lastBody = _lastBody.Substring(_lastBody.LastIndexOf("<!--", StringComparison.Ordinal) + 4);
        }

        return new WebAnswer(request.Status, _lastBody, request.Headers);
    }

    private static void Copy(string source, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target);
    }

    // The web.config of an application is what a page of the documentation shows. more.config has the entries for all others.
    // Both are for the integrated pipeline of IIS. This host has the classic one, which reads the same entries from
    // system.web. The binding redirects are those that the build wrote for this test project.
    private static void CompleteConfiguration(string folder)
    {
        var file = Path.Combine(folder, "web.config");
        var configuration = XDocument.Load(file).Root!;

        var more = Path.Combine(folder, "more.config");
        if (File.Exists(more))
        {
            foreach (var entry in XDocument.Load(more).Root!.Descendants().Where(x => !x.HasElements))
            {
                Find(configuration, entry.Ancestors().Reverse().Skip(1).Select(x => x.Name)).Add(new XElement(entry));
            }
        }

        var web = Find(configuration, ["system.web"]);
        var server = Find(configuration, ["system.webServer"]);
        web.Add(new XElement("httpModules", server.Elements("modules").Elements("add").Select(x => new XElement(x))));
        web.Add(new XElement("httpHandlers", server.Elements("handlers").Elements("add").Select(x => new XElement("add", x.Attribute("verb"), x.Attribute("path"), x.Attribute("type")))));
        web.Add(new XElement("customErrors", new XAttribute("mode", "Off")));
        configuration.Add(XDocument.Load(AppDomain.CurrentDomain.SetupInformation.ConfigurationFile).Root!.Element("runtime"));
        configuration.Save(file);
    }

    private static XElement Find(XElement parent, IEnumerable<XName> path)
    {
        foreach (var name in path)
        {
            if (parent.Element(name) is not { } child)
            {
                parent.Add(child = new XElement(name));
            }

            parent = child;
        }

        return parent;
    }

    private sealed class Request(string page, string form, string acceptLanguage, Dictionary<string, string> cookies, TextWriter output)
        : SimpleWorkerRequest(page.Split('?')[0], page.Contains('?') ? page.Split('?')[1] : "", output), IDisposable
    {
        private readonly ManualResetEventSlim _end = new();

        public int Status { get; private set; }

        public Dictionary<string, string> Headers { get; } = [];

        public void Wait() => _end.Wait();

        public void Dispose() => _end.Dispose();

        // The base class takes everything after the first slash for path info.
        public override string GetPathInfo() => "";

        public override string GetFilePath() => HttpRuntime.AppDomainAppVirtualPath + "/" + page.Split('?')[0];

        public override string GetUriPath() => GetFilePath();

        public override string GetFilePathTranslated() => MapPath(GetFilePath());

        public override string GetHttpVerbName() => form == null ? "GET" : "POST";

        public override byte[] GetPreloadedEntityBody() => form == null ? null : Encoding.UTF8.GetBytes(form);

        public override bool IsEntireEntityBodyIsPreloaded() => true;

        public override string GetKnownRequestHeader(int index) => index switch
        {
            HeaderContentType when form != null => "application/x-www-form-urlencoded",
            HeaderContentLength when form != null => Encoding.UTF8.GetByteCount(form).ToString(),
            HeaderAcceptLanguage => acceptLanguage,
            HeaderCookie => string.Join("; ", cookies.Select(x => x.Key + "=" + x.Value)),
            HeaderUserAgent => "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36",
            _ => base.GetKnownRequestHeader(index)
        };

        public override void SendStatus(int statusCode, string statusDescription) => Status = statusCode;

        public override void SendKnownResponseHeader(int index, string value) => SendUnknownResponseHeader(GetKnownResponseHeaderName(index), value);

        public override void SendUnknownResponseHeader(string name, string value)
        {
            Headers[name] = value;
            if (name == "Set-Cookie")
            {
                var cookie = value.Split(';')[0].Split('=');
                cookies[cookie[0]] = cookie[1];
            }
        }

        public override void EndOfRequest() => _end.Set();
    }
}

[Serializable]
public sealed class WebAnswer(int status, string body, Dictionary<string, string> headers)
{
    public int Status { get; } = status;

    public string Body { get; } = body;

    /// <summary>Where a redirect leads.</summary>
    public string Location => Headers.TryGetValue("Location", out var location) ? location : null;

    public Dictionary<string, string> Headers { get; } = headers;

    /// <summary>The text without the tags.</summary>
    public string Text { get; } = Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(body, "<title>.*?</title>|<[^>]*>", " ")), @"\s+", " ").Trim();

    public override string ToString() => $"{Status} {Location} {Text}";
}
