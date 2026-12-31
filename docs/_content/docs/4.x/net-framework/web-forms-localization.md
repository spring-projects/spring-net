---
title: "Web Forms: localization"
description: Show a page in the language of the visitor, and let them choose another.
---

Derive the page from [`Spring.Web.UI.Page`](api:Spring.Web.UI.Page), give it a localizer, and write the texts into resource files. A culture resolver decides about the language.

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/localization.config#web-forms-localization-xml{1,3 xml}[objects.config]

```html title="Welcome.aspx"
<form runat="server">
  <asp:Label ID="Greeting" runat="server" />
  <asp:Label ID="Orders" runat="server" />
  <asp:Button ID="Finnish" Text="Suomeksi" OnClick="ChooseFinnish" runat="server" />
</form>
```

The resource files are in `App_LocalResources`, one for each language. The one without a language is used when no other fits:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/App_LocalResources/Welcome.aspx.resx.xml#web-forms-localization-resx[App_LocalResources/Welcome.aspx.resx]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/App_LocalResources/Welcome.aspx.fi.resx.xml#web-forms-localization-resx-fi[App_LocalResources/Welcome.aspx.fi.resx]

- `$this.Greeting.Text` sets the property `Text` of the control `Greeting`. The localizer does this before the page is rendered, after `Page_Load`, and overwrites what your code wrote there.
- Other names are messages for your code. A name that no file has is returned as it is.
- A `$this.` text must be in the file without a language too. Otherwise it is ignored.

## Texts from code

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsLocalizationTests.cs#web-forms-localization-page{4,7}[Welcome.aspx.cs]

`GetMessage` fills in the arguments. Call it in `Page_PreRender`: `Page_Load` runs before the click that changes the language, so its texts would still be in the old one.

For texts that several pages share, set the property `MessageSource` of the pages to a [message source](../container/messages.md) of the container. It replaces the resource file of the page, for the `$this.` texts as well, which only a `ResourceSetMessageSource` can supply. A missing name then throws a `NoSuchMessageException`, unless `UseCodeAsDefaultMessage` is `true`.

## Choose the language

Setting `UserCulture` changes the language and the format of numbers and dates. Where it is kept depends on the `CultureResolver`:

| Resolver | Keeps the choice in | Without a choice |
|---|---|---|
| `DefaultWebCultureResolver`, the default | Nowhere: setting `UserCulture` fails with a `NotSupportedException` | First language of the browser |
| `CookieCultureResolver` | A cookie, for as long as the browser allows | First language of the browser |
| `SessionCultureResolver` | The session | First language of the browser |

If you set `DefaultCulture` of a resolver, it is used in place of the language of the browser. All of them are in the namespace `Spring.Globalization.Resolvers`, assembly `Spring.Web`.

To configure all pages at once, put `Localizer` and `CultureResolver` into an abstract definition, and name it as the [parent](../container/definition-inheritance.md) of the pages.

## Images

`<spring:LocalizedImage ImageName="flag.png" runat="server" />` shows `Images/fi/flag.png` to a visitor with Finnish, if the file exists. The prefix `spring` must be [registered in `Web.config`](web-forms.md#register-the-controls) once.

## The way out

ASP.NET Core has request localization, with `.resx` files too. The names with `$this.` don't work there. See [Move a Web Forms or MVC 5 application](../upgrade/web-applications.md).
