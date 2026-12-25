---
title: "Localization and message sources"
description: "Localize pages with resource managers, localizers and culture resolvers."
---

<div id="web-localization"></div>

Although the .NET framework has excellent localization support, the support within ASP.NET 1.x is incomplete. Spring provides support for localization in ASP.NET 1.1 apps in the manner of ASP.NET 2.0. Despite the initial focus on righer localization for ASP.NET 1.1 applications, using Spring's localization features in ASP.NET 2.0 or higher applications does provide some useful additional features with a similar programming model, such as image localization, push mechansims, and built-in support for user culture management via various mechansims.

Every `.aspx` page in an ASP.NET project has a resource file associated with it, but those resources are never used by the current ASP.NET infrastructure). ASP.NET 2.0 changes this and allow application developers to use local resources for pages. In the meantime, the Spring.NET team built in to Spring.Web support for using local pages resources, thus allowing ASP.NET 1.1 application developers to using ASP.NET 2.0-like page resources.

Spring.Web supports several different approaches to localization within a web application, which can be mixed and matched as appropriate. You can use push and pull mechanisms, as well as globally defined resources when a local resource cannot be found. Spring.Web also supports user culture management and image localization, which are described in later sections.

:::tip

For introductory information covering ASP.NET globalization and localization, see [Globalization Architecture for ASP.NET](https://web.archive.org/web/20060617205527/http://msdn.microsoft.com/asp.net/community/authors/mlb/default.aspx?pull=/library/en-us/dnaspp/html/aspnet-globalarchi.asp) and [Localization Practices for ASP.NET 2.0](https://web.archive.org/web/20060423061940/http://www.theserverside.net/articles/showarticle.tss?id=LocalizationPractices) by Michele Leroux Bustamante.

:::

## Working with localizers {#web-localizers}

A localizer is an object that implements the `Spring.Globalization.ILocalizer` interface. `Spring.Globalization.AbstractLocalizer` is a convenient base class for localization: this class has one abstract method, `LoadResources`. This method must load and return a list of all resources that must be automatically applied from the resource store.

To apply resources automatically, a localizer needs to be injected into all pages that require automatic resource application. You typically accomplish configuration using dependency injection of a page base page definition that other page definitions will inherit from. The injected localizer inspects the resource file when the page is first requested, caches the resources that start with the `'$this'` marker string value, and applies the values to the controls that populate the page prior to the page being rendered.

Spring.NET ships with one concrete implementation of a localizer, `Spring.Globalization.Localizers.ResourceSetLocalizer`, that retrieves a list of resources to apply from the local resource file. Future releases of Spring.NET may provide other localizers that read resources from an XML file or even from a flat text file that contains resource name-value pairs that allow application developers to store resources within the files in a web application instead of as embedded resources in an assembly. Of course, if an application developer prefers to store such resources in a database, the developer can write a custom `ILocalizer` implementation that loads a list of resources to apply from a database.

You typically configure the localizer to be used within an abstract base definition for those pages that require localization:

```xml
<object id="localizer" type="Spring.Globalization.Localizers.ResourceSetLocalizer, Spring.Core"/>

<object name="basePage" abstract="true">
    <description>
        Pages that reference this definition as their parent
        (see examples below) will automatically inherit following properties.
    </description>
    <property name="Localizer" ref="localizer"/>
</object>
```

Of course, nothing prevents an application developer from defining a different localizer for each page in the application; in any case, one can always override the localizer defined in a base (page) definition. Alternatively, if one does want any resources to be applied automatically one can completely omit the localizer definition.

One last thing to note is that Spring.NET `UserControl` instances will (by default) inherit the localizer and other localization settings from the page that they are contained within, but one can similarly also override that behavior using explicit dependency injection.

## Automatic localization with localizers ("push" localization) {#web-localization-push}

With push localization, an application developer specifies localization resources in the resource file for the page, and the framework automatically applies those resources to the user controls on the page. For example, an application developer could define a page such as `UserRegistration.aspx`:

```html
<%@ Register TagPrefix="spring" Namespace="Spring.Web.UI.Controls" Assembly="Spring.Web" %>
<%@ Page language="c#" Codebehind="UserRegistration.aspx.cs"
    AutoEventWireup="false" Inherits="ArtFair.Web.UI.Forms.UserRegistration" %>
<html>
    <body>
        <spring:Content id="mainContent" contentPlaceholderId="main" runat="server">
            <div align="right">
                <asp:LinkButton ID="english" Runat="server" CommandArgument="en-US">English</asp:LinkButton>&nbsp;
                <asp:LinkButton ID="serbian" Runat="server" CommandArgument="sr-SP-Latn">Srpski</asp:LinkButton>
            </div>
            <table>
                <tr>
                    <td><asp:Label id="emailLabel" Runat="server"/></td>
                    <td><asp:TextBox id="email" Runat="server" Width="150px"/></td>
                </tr>
                <tr>
                    <td><asp:Label id="passwordLabel" Runat="server"/></td>
                    <td><asp:TextBox id="password" Runat="server" Width="150px"/></td>
                </tr>
                <tr>
                    <td><asp:Label id="passwordConfirmationLabel" Runat="server"/></td>
                    <td><asp:TextBox id="passwordConfirmation" Runat="server" Width="150px"/></td>
                </tr>
                <tr>
                    <td><asp:Label id="nameLabel" Runat="server"/></td>
                    <td><asp:TextBox id="name" Runat="server" Width="150px"/></td>
                </tr>
...

                <tr>
                    <td colspan="2">
                        <asp:Button id="saveButton" Runat="server"/>&nbsp;
                        <asp:Button id="cancelButton" Runat="server"/>
                    </td>
                </tr>
            </table>
        </spring:Content>
    </body>
</html>
```

In the preceding `.aspx` code, none of the `Label` or `Button` controls have had a value assigned to the `Text` property. The values of the `Text` property for these controls are stored in the local resource file (of the page) using the following convention to identify the resource (string).

```text
$this.controlId.propertyName
```

The corresponding local resource file, `UserRegistration.aspx.resx`, is shown below.

```xml
<root>
  <data name="$this.emailLabel.Text">
    <value>Email:</value>
  </data>
  <data name="$this.passwordLabel.Text">
    <value>Password:</value>
  </data>
  <data name="$this.passwordConfirmationLabel.Text">
    <value>Confirm password:</value>
  </data>
  <data name="$this.nameLabel.Text">
    <value>Full name:</value>
  </data>

...

  <data name="$this.countryLabel.Text">
    <value>Country:</value>
  </data>
  <data name="$this.saveButton.Text">
    <value>$messageSource.save</value>
  </data>
  <data name="$this.cancelButton.Text">
    <value>$messageSource.cancel</value>
  </data>
</root>
```

:::tip[Viewing .resx file in Visual Studio 2003]

To view the .resx file for a page, you may need to enable "Project/Show All Files" in Visual Studio. When "Show All Files" is enabled, the .resx file appears like a "child" of the code-behind page.

When Visual Studio creates the .resx file, it includes an `xds:schema` element and several `reshead` elements. Your data elements will follow the `reshead` elements. When working with the .resx files, you may want to choose "Open With" from the context menu and select the "Source Code" text editor.

There is no way to visually edit resources in a RESX file. Lutz Roeder has created a tool named [Resourcer](http://www.lutzroeder.com/dotnet/) that you can use to edit them

:::

:::tip[Creating a .resx file in Visual Studio 2005/8]

To create a resource file in VS 2005, open your control or page in design mode and select "Tools/Generate local resource" from the menu.

:::

You must create a localizer for the page to enable automatic localization:

```xml
<object id="localizer" type="Spring.Globalization.Localizers.ResourceSetLocalizer, Spring.Core"/>

<object type="UserRegistration.aspx">
    <property name="Localizer" ref="localizer"/>
</object>
```

For more information on configuring localizers see [Working with localizers](#web-localizers)

## Global message sources {#web-globalresources}

Two resource definitions from the previous section require some additional explanation:

```xml
<data name="$this.saveButton.Text">
  <value>$messageSource.save</value>
</data>
<data name="$this.cancelButton.Text">
  <value>$messageSource.cancel</value>
</data>
```

In some cases it makes sense to apply a resource that is defined *globally* as opposed to locally. In this example, it makes better sense to define values for the `Save` and `Cancel` buttons globally as they will probably be used throughout the application.

The above example demonstrates how one can achieve that by defining a *resource redirection* expression as the value of a local resource by prefixing a global resource name with the following string.

```text
$messageSource.
```

In the preceding example, this string tells the localizer to use the `save` and `cancel` portions of the resource key as lookup keys to retrieve the actual values from a global message source. You need to define a resource redirect only once, typically in the invariant resource file. Any lookup for a resource redirect falls back to the invariant culture, and results in a global message source lookup using the correct culture.

Global resources are (on a per-context basis) defined as a plain vanilla object definition using the reserved name of `messageSource`, which you can add to your Spring.NET configuration file:

```xml
<object id="messageSource" type="Spring.Context.Support.ResourceSetMessageSource, Spring.Core">
    <property name="ResourceManagers">
        <list>
            <value>MyApp.Web.Resources.Strings, MyApp.Web</value>
        </list>
    </property>
</object>
```

:::note[for .NET 2.0 or higher]

To use resources from your App_GlobalResources folder, specify `App_GlobalResources` as the assembly name:

`<value>Resources.Strings, App_GlobalResources</value>`

:::

See the SpringAir example application for more. The global resources are cached within the Spring.NET `IApplicationContext` and are accessible through the Spring.NET `IMessageSource` interface.

The Spring.Web `Page` and `UserControl` classes have a reference to their owning `IApplicationContext` and its associated `IMessageSource`. As such, they automatically redirect resource lookups to a global message source if a local resource cannot be found.

Currently, the `ResourceSetMessageSource` is the only message source implementation that ships with Spring.NET.

## Applying resources manually ("pull" localization) {#web-pull-localization}

Although automatic localization as described above works well for many form-like pages, it doesn't work nearly as well for controls defined within any iterative controls, because the IDs for such iterative controls are not fixed. Nor does automatic localization work well if you need to display the same resource multiple times within the same page. For example, think of the header columns for outgoing and return flights tables within the SpringAir application (see [SpringAir - Reference Application](../springair.md)).

These situations call for a pull-style mechanism for localization, which is a simple `GetMessage` call:

```html
<asp:Repeater id="outboundFlightList" Runat="server">
<HeaderTemplate>
  <table border="0" width="90%" cellpadding="0" cellspacing="0" align="center" class="suggestedTable">
    <thead>
      <tr class="suggestedTableCaption">
        <th colspan="6">
          <%= GetMessage("outboundFlights") %>
        </th>
      </tr>
      <tr class="suggestedTableColnames">
        <th><%= GetMessage("flightNumber") %></th>
        <th><%= GetMessage("departureDate") %></th>
        <th><%= GetMessage("departureAirport") %></th>
        <th><%= GetMessage("destinationAirport") %></th>
        <th><%= GetMessage("aircraft") %></th>
        <th><%= GetMessage("seatPlan") %></th>
      </tr>
    </thead>
    <tbody>
</HeaderTemplate>
```

The `GetMessage` method is available within both the `Spring.Web.UI.Page` and `Spring.Web.UI.UserControl` classes, and it falls back automatically to a global message source lookup if a local resource is not found.

## Localizing images within a web application {#web-localizing-images}

Unlike text resources, which can be stored within embedded resource files, XML files, or even a database, images in a typical web application are usually stored as files on the file system. Using a combination of directory naming conventions and a custom ASP.NET control, Spring.Web allows you to localize images within the page as easily as you do text resources.

The Spring.Web `Page` class exposes the `ImagesRoot` property, with which you define the root directory where images are stored. The default value is Images, which means that the localizer expects to find an Images directory within the application root. But you can set the property to any value in the definition of the page.

To localize images, you create a directory for each localized culture under the `ImagesRoot` directory:

```text
/MyApp
   /Images
      /en
      /en-US
      /fr
      /fr-CA
      /sr-SP-Cyrl
      /sr-SP-Latn
      ...
```

Once an appropriate folder hierarchy is in place, you put the localized images in the appropriate directories and make sure that different translations of the same image have the same image name within the folders. To place a localized image on a page, you use the `<spring:LocalizedImage>`:

```html
<%@ Page language="c#" Codebehind="StandardTemplate.aspx.cs"
                AutoEventWireup="false" Inherits="SpringAir.Web.StandardTemplate" %>
<%@ Register TagPrefix="spring" Namespace="Spring.Web.UI.Controls" Assembly="Spring.Web" %>
<!DOCTYPE HTML PUBLIC "-//W3C//DTD HTML 4.0 Transitional//EN" >
<html>
  <body>
    <spring:LocalizedImage id="logoImage" imageName="spring-air-logo.jpg" borderWidth="0" runat="server" />
  </body>
</html>
```

This control will find the most specific directory that contains an image with the specified name using standard localization fallback rules and the user's culture. For example, if the user's culture is `'en-US'`, the localizer will look for the `spring-air-logo.jpg` file in `Images/en-US`, then in `Images/en` and finally, if the image file has still not been found, in the root `Images` directory (which for all practical purposes serves as an invariant culture folder).

## User culture management {#web-culture}

In addition to global and local resource management, Spring.Web supports user culture management by exposing the current `CultureInfo` through the `UserCulture` property on the `Page` and `UserControl` classes.

The `UserCulture` property delegates culture resolution to an implementation of the `Spring.Globalization.ICultureResolver` interface. You specify the culture resolver to use by configuring the `CultureResolver` property of the `Page` class in the relevant object definition:

```xml
<object name="BasePage" abstract="true">
    <property name="CultureResolver">
        <object type="Spring.Globalization.Resolvers.CookieCultureResolver, Spring.Web"/>
    </property>
</object>
```

Several useful implementations of `ICultureResolver` ship as part of Spring.Web, so it is unlikely that application developers need to implement their own culture resolver. However, you do need to implement your own culture resolver, the resulting implementation should be fairly straightforward as you need to implement only two methods. The following sections discuss each available implementation of the `ICultureResolver` interface.

### DefaultWebCultureResolver

`DefaultWebCultureResolver`, the default culture resolver implementation, is used if you do not specify a culture resolver for a page, or if you inject a `DefaultWebCultureResolver` into a page definition explicitly. The latter case (explicit injection) is sometimes useful because you can specify a culture that should always be used, by defining the `DefaultCulture` property on the resolver.

The `DefaultWebCultureResolver` looks first at the `DefaultCulture` property and return its value if said property value is not null. If it is null, the `DefaultWebCultureResolver` falls back to request header inspection. If no `'Accept-Lang'` request headers are present , the resolver returns the UI culture of the currently executing thread.

### RequestCultureResolver

The RequestCultureResolver resolver operates similar to the `DefaultWebCultureResolver`, except that it always checks request headers *first*, and only then falls back to the value of the `DefaultCulture` property or the culture code of the current thread.

### SessionCultureResolver

The `SessionCultureResolver` resolver looks for culture information in the user's session and returns the information if it finds it. If not, `SessionCultureResolver` falls back to the behavior of the `DefaultWebCultureResolver`.

### CookieCultureResolver

This resolver looks for culture information in a cookie, and return it if it finds one. If not, it falls back to the behavior of the `DefaultWebCultureResolver`.

:::caution[Warning]

`CookieCultureResolver` does not work if your application uses `localhost` as the server URL, which is a typical setting in a development environment.

To work around this limitation, use `SessionCultureResolver` during development and switch to `CookieCultureResolver` before you deploy the application in a production. This is easily accomplished in Spring.Web (simply change the config file) but is something that you should be aware of.

:::

## Changing cultures {#web-culture-changing}

To change the culture, application developers need to define one of the culture resolvers that support culture changes, such as `SessionCultureResolver` or `CookieCultureResolver` in the Spring application context. For example,

You also can write a custom `ICultureResolver` that persists culture information in a database, as part of a user's profile.

```xml
<object id="cultureResolver" type="Spring.Globalization.Resolvers.SessionCultureResolver, Spring.Web" />
```

Once that requirement is satisfied, you set the `UserCulture` property to a new `CultureInfo` object before the page is rendered. In the following `.aspx` example, two link buttons can be used to change the user's culture. In the code-behind, this is all one need do to set the new culture. A code snippet for the code-behind file (`UserRegistration.aspx.cs`) is shown below.

```csharp
protected override void OnInit(EventArgs e)
{
    InitializeComponent();

    this.english.Command += new CommandEventHandler(this.SetLanguage);
    this.serbian.Command += new CommandEventHandler(this.SetLanguage);

    base.OnInit(e);
}

private void SetLanguage(object sender, CommandEventArgs e)
{
    this.UserCulture = new CultureInfo((string) e.CommandArgument);
}
```
