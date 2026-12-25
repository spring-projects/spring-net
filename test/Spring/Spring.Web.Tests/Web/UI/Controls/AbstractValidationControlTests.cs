/*
 * Copyright © 2002-2011 the original author or authors.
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

using System.Globalization;
using System.Web;
using System.Web.UI;
using FakeItEasy;
using NUnit.Framework;
using Spring.Context;
using Spring.Context.Support;
using Spring.TestSupport;
using Spring.Validation;
using Spring.Web.UI.Validation;

namespace Spring.Web.UI.Controls;

/// <summary>
///
/// </summary>
/// <author>Erich Eichinger</author>
[TestFixture]
public class AbstractValidationControlTests
{
    [Test]
    public void DefaultsToControlIDOrStringEmptyAsProviderName()
    {
        TestValidationControl vc;

        vc = new TestValidationControl(null);
        Assert.That(vc.Provider, Is.Empty);

        vc = new TestValidationControl(null);
        vc.ID = "TestControl";
        Assert.That(vc.Provider, Is.EqualTo(vc.ID));

        vc = new TestValidationControl(null);
        vc.ID = "TestControl";
        vc.Provider = "TestProvider";

        Assert.That(vc.Provider, Is.EqualTo("TestProvider"));
    }

    [Test]
    public void ResolvesAndRendersValidationErrorsUsingValidationContainer()
    {
        TestValidationControl vc = new TestValidationControl();
        vc.ID = "TestControl";

        Page page = new Page();
        page.Controls.Add(vc);
        page.ValidationErrors.AddError(vc.Provider, new ErrorMessage("msgId"));
        StaticMessageSource msgSrc = new StaticMessageSource();
        msgSrc.AddMessage("msgId", CultureInfo.CurrentUICulture, "Resolved Message Text");
        page.MessageSource = msgSrc;

        vc.TestRender(null);
        Assert.That(vc.LastErrorsRendered[0], Is.EqualTo("Resolved Message Text"));
    }

    [Test]
    public void ResolvesAndRendersValidationErrorsUsingExplicitlySpecifiedErrorsAndMessageSource()
    {
        TestValidationControl vc = new TestValidationControl();
        vc.ID = "TestControl";

        Page page = new Page();
        page.Controls.Add(vc);

        ValidationErrors errors = new ValidationErrors();
        errors.AddError(vc.Provider, new ErrorMessage("msgId"));
        vc.ValidationErrors = errors;

        StaticMessageSource msgSrc = new StaticMessageSource();
        msgSrc.AddMessage("msgId", CultureInfo.CurrentUICulture, "Resolved Message Text");
        vc.MessageSource = msgSrc;

        vc.TestRender(null);
        Assert.That(vc.LastErrorsRendered[0], Is.EqualTo("Resolved Message Text"));
    }

    [Test]
    public void ThrowsIfCreateValidationErrorsRendererReturnsNull()
    {
        TestValidationControl vc = new TestValidationControl(null);
        vc.ID = "TestControl";

        Page page = new Page();
        page.Controls.Add(vc);
        page.ValidationErrors.AddError(vc.Provider, new ErrorMessage("msgId"));

        try
        {
            vc.TestRender(null);
            Assert.Fail();
        }
        catch (ArgumentNullException ane)
        {
            Assert.That(ane.ParamName, Is.EqualTo("Renderer"));
        }
    }

    [Test]
    public void NoExceptionWhenNoValidationContainer()
    {
        TestValidationControl vc = new TestValidationControl();
        Assert.That(vc.TheDesignMode, Is.False);
        Assert.That(vc.TheMessageSource, Is.Null);
        Assert.That(vc.TheValidationContainer, Is.Null);

        vc.TestRender(null);
    }

    [Test]
    public void NoExceptionWhenNoErrors()
    {
        Page page = new Page();
        page.MessageSource = new StaticMessageSource();
        TestValidationControl vc = new TestValidationControl();
        page.Controls.Add(vc);

        // assert assumptions
        Assert.That(vc.TheDesignMode, Is.False);
        Assert.That(vc.TheValidationContainer, Is.SameAs(page));
        Assert.That(vc.TheMessageSource, Is.SameAs(page.MessageSource));
        Assert.That(page.ValidationErrors.GetResolvedErrors(vc.Provider, vc.TheMessageSource).Count, Is.EqualTo(0));

        vc.TestRender(null);
    }

    [Test]
    public void ResolveValidationContainerToEnclosingParentRecursively()
    {
        // direct containment
        UserControl uc = new UserControl();
        TestValidationControl vc = new TestValidationControl();
        uc.Controls.Add(vc);
        Assert.That(vc.TheValidationContainer, Is.SameAs(uc));

        // indirect containment
        uc = new UserControl();
        vc = new TestValidationControl();
        Control inBetweenControl = new Panel();
        inBetweenControl.Controls.Add(vc);
        uc.Controls.Add(inBetweenControl);
        Assert.That(vc.TheValidationContainer, Is.SameAs(uc));
    }

    [Test]
    public void ResolveValidationContainerToEnclosingPageRecursively()
    {
        // direct containment
        Page page = new Page();
        TestValidationControl vc = new TestValidationControl();
        page.Controls.Add(vc);
        Assert.That(vc.TheValidationContainer, Is.SameAs(page));

        // indirect containment
        page = new Page();
        vc = new TestValidationControl();
        Control inBetweenControl = new System.Web.UI.WebControls.Panel();
        inBetweenControl.Controls.Add(vc);
        page.Controls.Add(inBetweenControl);
        Assert.That(vc.TheValidationContainer, Is.SameAs(page));
    }

    [Test]
    public void DefaultsToValidationContainerMessageSource()
    {
        IMessageSource messageSource = A.Fake<IMessageSource>();
        //            IValidationContainer container = (IValidationContainer)mocks.DynamicMock(typeof(IValidationContainer));

        Page page = new Page();
        page.MessageSource = messageSource;
        TestValidationControl ctl = new TestValidationControl();
        page.Controls.Add(ctl);

        Assert.That(ctl.TheMessageSource, Is.EqualTo(messageSource));
    }

    [Test]
    public void ReadsErrorsFromClosestValidationContainerByDefault()
    {
        // indirect containment
        Spring.Web.UI.Page page = new Spring.Web.UI.Page();
        TestValidationControl vc = new TestValidationControl();
        Spring.Web.UI.UserControl inBetweenControl = new Spring.Web.UI.UserControl();
        inBetweenControl.Controls.Add(vc);
        page.Controls.Add(inBetweenControl);
        Assert.That(vc.TheValidationContainer, Is.SameAs(inBetweenControl));
    }

    [Test]
    public void DoesNotReadErrorsFromCrossValidationContainerByDefault()
    {
        // containment tree:
        //
        // Page : IValidationContainer
        //   - outerVC
        //   - inBetweenControl1 : IValidationContainer
        //         - innerVC

        Spring.Web.UI.Page page = new Spring.Web.UI.Page();
        Spring.Web.UI.UserControl inBetweenControl1 = new Spring.Web.UI.UserControl();
        inBetweenControl1.ID = "InBetweenControl1";
        TestValidationControl innerVC = new TestValidationControl();
        inBetweenControl1.Controls.Add(innerVC);
        page.Controls.Add(inBetweenControl1);
        TestValidationControl outerVC = new TestValidationControl();
        page.Controls.Add(outerVC);

        inBetweenControl1.ValidationErrors.AddError("provider", new ErrorMessage("msg"));

        Assert.That(innerVC.TheValidationContainer, Is.SameAs(inBetweenControl1));
        Assert.That(outerVC.TheValidationContainer, Is.SameAs(page));
        Assert.That(innerVC.TheValidationContainer.ValidationErrors.GetErrors("provider").Count, Is.EqualTo(1));
        Assert.That(outerVC.TheValidationContainer.ValidationErrors.GetErrors("provider").Count, Is.EqualTo(0));
    }

    [Test]
    public void CanReadErrorsFromCrossValidationContainerByDefault()
    {
        // containment tree:
        //
        // Page : IValidationContainer
        //   - outerVC
        //   - inBetweenControl1 : IValidationContainer
        //         - innerVC

        Spring.Web.UI.Page page = new Spring.Web.UI.Page();
        Spring.Web.UI.UserControl userControl = new Spring.Web.UI.UserControl();
        userControl.ID = "userControl";
        TestValidationControl innerVC = new TestValidationControl();
        userControl.Controls.Add(innerVC);
        page.Controls.Add(userControl);
        TestValidationControl outerVC = new TestValidationControl();
        page.Controls.Add(outerVC);

        userControl.ValidationErrors.AddError("provider", new ErrorMessage("msg"));

        Assert.That(innerVC.TheValidationContainer, Is.SameAs(userControl));
        Assert.That(outerVC.TheValidationContainer, Is.SameAs(page));
        Assert.That(innerVC.TheValidationContainer.ValidationErrors.GetErrors("provider").Count, Is.EqualTo(1));
        Assert.That(outerVC.TheValidationContainer.ValidationErrors.GetErrors("provider").Count, Is.EqualTo(0));

        // test local-relative name resolution
        outerVC.ValidationContainerName = "userControl";
        Assert.That(outerVC.TheValidationContainer.ValidationErrors.GetErrors("provider").Count, Is.EqualTo(1));

        // test global name resolution
        outerVC.ValidationContainerName = "::userControl";
        Assert.That(outerVC.TheValidationContainer.ValidationErrors.GetErrors("provider").Count, Is.EqualTo(1));
    }

    private static readonly object[] Parameters =
    {
        new object[] { "<b>{0}</b>", "<i title='C'>A & B</i>", "<b>&lt;i title=&#39;C&#39;&gt;A &amp; B&lt;/i&gt;</b>" },
        new object[] { "{0}", '<', "&lt;" },
        new object[] { "{0}", new Customer("<i>Ada</i>"), "&lt;i&gt;Ada&lt;/i&gt;" },
        new object[] { "{0}", new DefaultMessageSourceResolvable(new[] { "nested" }, new object[] { "<i>" }), "<u>&lt;i&gt;</u>" },
        new object[] { "{0}", new HtmlString("<i>Ada</i>"), "<i>Ada</i>" },
        new object[] { "{0:000}", 7, "007" },
        new object[] { "{0:yyyy}", new DateTime(2004, 8, 14), "2004" },
        new object[] { "{0:hh\\-mm}", new TimeSpan(3, 20, 0), "03-20" },
        new object[] { "{0}", DayOfWeek.Friday, "Friday" },
        new object[] { "[{0}]", null, "[]" }
    };

    [TestCaseSource(nameof(Parameters))]
    public void ParametersAreEncodedAndTheTextIsNot(string text, object parameter, string expected)
    {
        TestValidationControl vc = new TestValidationControl();
        SetMessage(vc, text, parameter);

        vc.TestRender(null);

        Assert.That(vc.LastErrorsRendered, Is.EqualTo(new[] { expected }));
    }

    [Test]
    public void ControlsRenderAParameterAsText()
    {
        Assert.That(Render(new ValidationSummary(), "<b>{0}</b>", "A & <i>B</i>"), Does.Contain("<b>A &amp; &lt;i&gt;B&lt;/i&gt;</b>"));
        Assert.That(Render(new ValidationError(), "<b>{0}</b>", "A & <i>B</i>"), Does.Contain("<b>A &amp; &lt;i&gt;B&lt;/i&gt;</b>"));
    }

    [Test]
    public void IconShowsInputAsItIs()
    {
        ValidationError control = new ValidationError { Renderer = new IconValidationErrorsRenderer { IconSrc = "error.gif" } };
        string html = Render(control, "{0} & Co.", "A & \"B\" &amp; <C>");

        string title = html.Split(new[] { "title=\"" }, StringSplitOptions.None)[1].Split('"')[0];
        Assert.That(HttpUtility.HtmlDecode(title), Is.EqualTo("A & \"B\" &amp; <C> & Co."));
    }

    private static string Render(AbstractValidationControl control, string text, object parameter)
    {
        SetMessage(control, text, parameter);
        using (new TestWebContext("/shop", "SignUp.aspx"))
        {
            new TestPage(HttpContext.Current).Controls.Add(control);
            StringWriter html = new StringWriter();
            control.RenderControl(new HtmlTextWriter(html));
            return html.ToString();
        }
    }

    private static void SetMessage(AbstractValidationControl control, string text, object parameter)
    {
        StaticMessageSource messages = new StaticMessageSource();
        messages.AddMessage("msgId", CultureInfo.CurrentUICulture, text);
        messages.AddMessage("nested", CultureInfo.CurrentUICulture, "<u>{0}</u>");
        control.MessageSource = messages;
        control.ValidationErrors = new ValidationErrors();
        control.ValidationErrors.AddError(control.Provider, new ErrorMessage("msgId", parameter));
    }

    private sealed class Customer
    {
        private readonly string _name;

        public Customer(string name)
        {
            _name = name;
        }

        public override string ToString() => _name;
    }

    private class TestValidationControl : AbstractValidationControl
    {
        public class CapturingRenderer : IValidationErrorsRenderer
        {
            public IList<string> LastErrorsRendered;
            private readonly IValidationErrorsRenderer _inner;

            public CapturingRenderer(IValidationErrorsRenderer inner)
            {
                _inner = inner;
            }

            public void RenderErrors(Page page, HtmlTextWriter writer, IList<string> errors)
            {
                LastErrorsRendered = errors;
                if (_inner != null)
                {
                    _inner.RenderErrors(page, writer, errors);
                }
            }
        }

        private readonly IValidationErrorsRenderer _ver;

        public TestValidationControl()
            : this(new CapturingRenderer(null))
        {
        }

        public TestValidationControl(IValidationErrorsRenderer renderer)
        {
            _ver = renderer;
        }

        public void TestRender(HtmlTextWriter writer)
        {
            base.Render(writer);
        }

        protected override IValidationErrorsRenderer CreateValidationErrorsRenderer()
        {
            return _ver;
        }

        public IList<string> LastErrorsRendered
        {
            get { return ((CapturingRenderer) _ver).LastErrorsRendered; }
        }

        public IMessageSource TheMessageSource
        {
            get { return base.ResolveMessageSource(); }
        }

        public IValidationContainer TheValidationContainer
        {
            get { return base.FindValidationContainer(); }
        }

        public bool TheDesignMode
        {
            get { return base.DesignMode; }
        }
    }
}
