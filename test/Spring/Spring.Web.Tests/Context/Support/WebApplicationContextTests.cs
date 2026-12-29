/*
 * Copyright � 2002-2011 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System.Web;
using System.Web.Hosting;
using System.Xml;
using NUnit.Framework;
using NUnitAspEx;
using Spring.Objects.Factory;
using Spring.TestSupport;
using Spring.Threading;
using Spring.Util;

namespace Spring.Context.Support;

/// <summary>
///
/// </summary>
/// <author>Erich Eichinger</author>
[TestFixture]
public class WebApplicationContextTests : WebFormTestCase
{
    public WebApplicationContextTests()
        : base("/Test", "/Spring/Context/Support/WebApplicationContextTests/")
    {
    }

    [Test]
    public void FolderWithItsOwnWebConfigHasItsOwnContext()
    {
        Host.Execute(new TestAction(FolderWithItsOwnWebConfigHasItsOwnContextImpl));
    }

    public static void FolderWithItsOwnWebConfigHasItsOwnContextImpl()
    {
        using var request = new Request();
        IApplicationContext root = WebApplicationContext.GetRootContext();
        IApplicationContext folder = WebApplicationContext.GetContext("/Test/Folder/page.aspx");
        IApplicationContext otherFolder = WebApplicationContext.GetContext("/Test/OtherFolder/page.aspx");
        IApplicationContext folderWithoutWebConfig = WebApplicationContext.GetContext("/Test/Plain/page.aspx");

        Assert.That(folder.ParentContext, Is.SameAs(root));
        Assert.That(otherFolder.ParentContext, Is.SameAs(root));
        Assert.That(folderWithoutWebConfig, Is.SameAs(root));

        Assert.That(folder.ContainsObject("objectOfTheFolder"), Is.True);
        Assert.That(folder.ContainsObject("singletonObject"), Is.True);
        Assert.That(folder.ContainsObject("objectOfTheOtherFolder"), Is.False);
        Assert.That(otherFolder.ContainsObject("objectOfTheOtherFolder"), Is.True);
        Assert.That(otherFolder.ContainsObject("objectOfTheFolder"), Is.False);
        Assert.That(root.ContainsObject("objectOfTheFolder"), Is.False);
    }

    [Test]
    public void SectionOfAFolderIsNotTakenForAnotherFolder()
    {
        Host.Execute(new TestAction(SectionOfAFolderIsNotTakenForAnotherFolderImpl));
    }

    public static void SectionOfAFolderIsNotTakenForAnotherFolderImpl()
    {
        using var request = new Request();
        Assert.That(ObjectsSectionOf("/Test/"), Does.Contain("singletonObject"));
        Assert.That(ObjectsSectionOf("/Test/Folder/"), Does.Contain("objectOfTheFolder"));
        Assert.That(ObjectsSectionOf("/Test/OtherFolder/"), Does.Contain("objectOfTheOtherFolder"));
        Assert.That(ObjectsSectionOf("/Test/"), Does.Contain("singletonObject"));
    }

    private static string ObjectsSectionOf(string virtualDirectory)
    {
        using (new HttpContextSwitch(virtualDirectory))
        {
            return ((XmlElement) ConfigurationUtils.GetSection("spring/objects")).InnerXml;
        }
    }

    [Test]
    public void FolderAskedForWithoutARequestStillGetsItsOwnContext()
    {
        Host.Execute(new TestAction(FolderAskedForWithoutARequestStillGetsItsOwnContextImpl));
    }

    public static void FolderAskedForWithoutARequestStillGetsItsOwnContextImpl()
    {
        ContextRegistry.Clear();
        WebApplicationContext.GetContext("/Test/Folder/page.aspx");

        using var request = new Request();
        IApplicationContext folder = WebApplicationContext.GetContext("/Test/Folder/page.aspx");

        Assert.That(folder.ContainsObject("objectOfTheFolder"), Is.True);
    }

    [Test]
    public void FirstRequestForAFolderCreatesTheContextOfTheApplicationFirst()
    {
        Host.Execute(new TestAction(FirstRequestForAFolderCreatesTheContextOfTheApplicationFirstImpl));
    }

    public static void FirstRequestForAFolderCreatesTheContextOfTheApplicationFirstImpl()
    {
        ContextRegistry.Clear();

        using var request = new Request();
        IApplicationContext folder = WebApplicationContext.GetContext("/Test/Folder/page.aspx");

        Assert.That(folder.ContainsObject("objectOfTheFolder"), Is.True);
        Assert.That(folder.ParentContext.ContainsObject("singletonObject"), Is.True);
        Assert.That(folder.ParentContext.ContainsObject("objectOfTheFolder"), Is.False);
    }

    // Host.Execute runs the code in the web application, but not in a request
    private sealed class Request : IDisposable
    {
        public Request()
        {
            HttpContext.Current = new HttpContext(new SimpleWorkerRequest("dummy.aspx", string.Empty, new StringWriter()));
        }

        public void Dispose() => HttpContext.Current = null;
    }

    [Test]
    public void CanAccessContextFromNonWebThread()
    {
        Host.Execute(new TestAction(CanAccessContextFromNonWebThreadImpl));
    }

    public static void CanAccessContextFromNonWebThreadImpl()
    {
        IApplicationContext ctx;

        ctx = WebApplicationContext.GetRootContext();

        AsyncTestMethod testMethod = new AsyncTestMethod(1, new AsyncTestMethod.TestMethod(DoBackgroundWork), ctx);
        testMethod.Start();
        testMethod.AssertNoException();
    }

    private static object DoBackgroundWork(object[] args)
    {
        IApplicationContext ctx = (IApplicationContext) args[0];

        object o;
        o = ctx.GetObject("singletonObject");
        Assert.That(o, Is.Not.Null);
        o = ctx.GetObject("prototypeObject");
        Assert.That(o, Is.Not.Null);
        o = ctx.GetObject("applicationScopedObject");
        Assert.That(o, Is.Not.Null);
        try
        {
            o = ctx.GetObject("requestScopedObject");
            Assert.That(o, Is.Not.Null);
            Assert.Fail("shouldn't be allowed");
        }
        catch (ObjectCreationException oce1)
        {
            Assert.That(-1 < oce1.Message.IndexOf("'request' scoped web singleton object 'requestScopedObject' requires a valid Request"), Is.True);
        }

        try
        {
            o = ctx.GetObject("sessionScopedObject");
            Assert.That(o, Is.Not.Null);
            Assert.Fail("shouldn't be allowed");
        }
        catch (ObjectCreationException oce1)
        {
            Assert.That(-1 < oce1.Message.IndexOf("'session' scoped web singleton object 'sessionScopedObject' requires a valid Session"), Is.True);
        }

        return null;
    }
}
