---
title: "Dependency injection for ASP.NET pages"
description: "Inject dependencies into pages, controls, modules and providers."
---

<div id="web-di"></div>

An example of how Spring.Web builds on the capabilities of ASP.NET is the way in which Spring.Web has used the code-behind class of the `Page` mechanism to satisfy the `Controller` portion of the MVC architectural pattern. In MVC-based (web) applications, the `Controller` is typically a thin wrapper around one or more service objects. It is important that service object dependencies be easily injected into `Page` `Controller`s. Accordingly, Spring.Web provides first class support for dependency injection in ASP.NET `Page`s. Application developers can inject any required service object dependencies (and indeed any other dependencies) into their `Page`s using the standard Spring.NET configuration instead of having to rely on custom service locators or manual object lookups in a Spring.NET application context.

After an application developer [configures](context-loading.md#web-configuration) the Spring.NET web application context, the developer can easily create object definitions for the pages that compose that web application.

```xml
<objects xmlns="http://www.springframework.net">

  <object name="basePage" abstract="true">
    <property name="MasterPageFile" value="~/Web/StandardTemplate.master"/>
  </object>

  <object type="Login.aspx">
      <property name="Authenticator" ref="authenticationService"/>
  </object>

  <object type="Default.aspx" parent="basePage"/>

</objects>
```

The preceding example contains three definitions:

- An abstract definition for the base page from which many other pages in the application will inherit. In this case, the definition simply specifies which page is to be referenced as the master page, but it typically also configures localization-related dependencies and root folders for images, scripts, and CSS stylesheets.
- A login page that neither inherits from the base page nor references the master page. This page shows how to inject a service object dependency into a page instance (the `authenticationService` is defined elsewhere).
- A default application page that, in this case, simply inherits from the base page in order to inherit the master page dependency, but apart from that it does not need any additional dependency injection configuration.

The configuration of ASP.NET pages differs from the configuration of other .NET classes in the value passed to the `type` attribute. As can be seen in the above configuration snippet, the `type` name is actually the path to the `.aspx` file for the `Page`, relative to its directory context. When configuring other .NET classes one would specify at minimum the fully qualified type name and the partial assembly name.

In the case of the above example, those definitions are in the root context ,so `Login.aspx` and `Default.aspx` files also must be located in the root of the web application's virtual directory. The master page is defined using an absolute path because it could conceivably be referenced from child contexts that are defined within subdirectories of the web application.

The definitions for the `Login` and `Default` pages do not specify either of the `id` and `name` attributes, in marked contrast to typical object definitions in Spring.NET, where the `id` or `name` attributes are usually mandatory (although not always, as in the case of inner object definitions). In the case of Spring.Web manged `Page` instances, one typically wants to use the name of the `.aspx` file name as the identifier. If an `id` is not specified, the Spring.Web infrastructure will simply use the name of the `.aspx` file as the object identifier (minus any leading path information, and minus the file extension too).

Nothing prevents an application developer from specifying an `id` or `name` value explicitly; explicit naming can be useful when, for example, one wants to expose the same page multiple times using a slightly different configuration, such as Add / Edit pages. To use abstract object definitions and have your page inherit from them, use the `name` attribute instead of the `id` attribute on the abstract object definition.

## Injecting dependencies into controls {#web-di-controls}

Spring.Web also allows application developers to inject dependencies into controls (both user controls and standard controls) that are contained within a page. You can accomplish this globally for all controls of a particular `Type` by using the location of the `.ascx` as the object type identifier. This process is similar to injecting into `.aspx` pages, shown above.

```xml
<object type="~/controls/MyControl.ascx" abstract="true">
   <!-- inject dependencies here... -->
</object>
```

:::note

In either case, be sure to mark the object definition as `abstract` (by adding `abstract="true"` to the attribute list of the `<object/>` element).

:::

## Injecting dependencies into custom HTTP modules {#web-di-modules}

You can inject dependencies into custom HTTP modules by using the class `Spring.Context.Support.HttpApplicationConfigurer`. You register your custom HTTP module as you would normally; for example, a module of the type `HtmlCommentAppenderModule`, taken from the Web Quick Start, appends additional comments into the http response. It is registered as follows:

```xml
<httpModules>
  <add name="HtmlCommentAppender" type="HtmlCommentAppenderModule"/>
</httpModules>
```

To configure this module, you use naming conventions to identify the module name with configuration instructions in the Spring configuration file. The `ModuleTemplates` property of `HttpApplicationConfigurer` is a dictionary that takes as a key the name of the HTTP module, in this case `HtmlCommentAppender`, and the Spring object definition that describes how to perform dependency injection. The object definition is in the standard \<object/> style that you are used to normally when configuring an object with Spring. An example is shown below. HttpApplicationConfigurer' that configures the `HtmlCommentAppender's` `AppendText` property.

```xml
<object name="HttpApplicationConfigurer" type="Spring.Context.Support.HttpApplicationConfigurer, Spring.Web">
  <property name="ModuleTemplates">
     <dictionary>
       <entry key="HtmlCommentAppender"> <!-- this name must match the module name -->
         <object>
           <!-- select "view source" in your browser on any page to see the appended html comment -->
           <property name="AppendText" value="My configured comment!" />
         </object>
       </entry>
     </dictionary>
  </property>
</object>
```

You can see this example in action in the Web Quick Start.

## Injecting dependencies into HTTP handlers and handler factories {#web-di-handler}

Performing dependency injection on instances of `IHttpHandlers` and `IHttpHandlerFactory` allows for a fully Spring-managed `<httpHandlers>` configuration section. To perform dependency injection on an `IHttpHandler` or `IHttpHandlerFactory,` register Spring's `MappingHandlerFactory` with a specific path or wildcard string (that is, \*.aspx) using the standard configuration of an `<httpHandler>` in web.config. For example:

```xml
<system.web>
  <httpHandlers>
    <!--
      the lines below map *any* request ending with *.ashx or *.whatever
      to the global(!) MappingHandlerFactory. Further "specialication"
      of which handler to map to is done within MappingHandlerFactory's configuration -
      use MappingHandlerFactoryConfigurer for this (see below)
    -->
    <add verb="*" path="*.ashx" type="Spring.Web.Support.MappingHandlerFactory, Spring.Web" validate="true"/>
    <add verb="*" path="*.whatever" type="Spring.Web.Support.MappingHandlerFactory, Spring.Web" validate="false"/>
  </httpHandlers>
</system.web>
```

Spring's MappingHandlerFactory serves a layer of indirection so that you can configure multiple handler mappings with Spring. You do this by configuring a IDictionary HandlerMap property on the class `MappingHandlerFactoryConfigurer`. The dictionary key is a regular expression that matches the request URL, and the value is a reference to the name of a Spring managed instance of an `IHttpHandler` or `IHttpHandlerFactory` . The Spring managed instance is configured via dependency injection using the standard \<object/> XML configuraiton schema.

The configuration of `MappingHandlerFactoryConfigurer` is shown:

```xml
<objects xmlns="http://www.springframework.net">

    <!-- configures the global GenericHandlerFactory instance -->
    <object name="mappingHandlerFactoryConfigurer" type="Spring.Web.Support.MappingHandlerFactoryConfigurer, Spring.Web">
        <property name="HandlerMap">
            <dictionary>
                <!-- map any request ending with *.whatever to NoOpHandler -->
                <entry key="\.whatever$" value="myCustomHandler" />
                <entry key="\.ashx$" value="standardHandlerFactory" />
            </dictionary>
        </property>
    </object>

    <object name="standardHandlerFactory" type="Spring.Web.Support.DefaultHandlerFactory, Spring.Web" />

    <!-- defines a standard singleton that will handle *.whatever requests -->
    <object name="myCustomHandler" type="MyCustomHttpHandler, App_Code">
        <property name="MessageText" value="This text is injected via Spring" />
    </object>

    <!--
        used for configuring ~/DemoHandler.ashx custom handler
        note, that this is an abstract definition because 'type' is not specified
    -->
    <object name="DemoHandler.ashx">
        <property name="OutputText">
            <value>This text is injected via Spring</value>
        </property>
    </object>
</objects>
```

Spring's `DefaultHandlerFactory` uses the .NET class `System.Web.UI.SimpleHandlerFactory` to create handler instances and configures each instance by using an object definition whose name matches the request URL's filename. The abstract object definition of `DemoHandler.ashx` is an example of this approach. You can also configure standard classes that implement the `IHttpHandler` interface as demonstrated in the example above for the class `MyCustomHttpHandler`.

Refer to the Web Quick Start application too see this in action.

## Injecting dependencies in custom ASP.NET providers

Custom providers can be configured via dependency injection with Spring. The approach to configuration for providers is to use a family of adapters that correspond 1-to-1 with the standard ASP.NET providers that are registered via the standard ASP.NET mechanism. The adapters inherit from their correspondingly named provider class in the .NET class library.

- MembershipProviderAdapter
- ProfileProviderAdapter
- RoleProviderAdapter
- SiteMapProviderAdapter

Here is an example of how to register the adapter for membership providers.

```xml
<membership defaultProvider="mySqlMembershipProvider">
    <providers>
        <clear/>
        <add connectionStringName="" name="mySqlMembershipProvider" type="Spring.Web.Providers.MembershipProviderAdapter, Spring.Web"/>
    </providers>
</membership>
```

The name of the provider must match the name of the object in the Spring configuration that will serve as the actual provider implementation. Configurable versions of the providers are found in ASP.NET so that you can use the full functionality of Spring to configure these standard provider implementations, by using property placeholders, and so on. The providers are:

- ConfigurableActiveDirectoryMembershipProvider
- ConfigurableSqlMembershipProvider
- ConfigurableSqlProfileProvider
- ConfigurableSqlRoleProvider
- ConfigurableXmlSiteMapProvider

This example configuration taken from the Web Quick Start application sets the description property and connection string.

```xml
<object id="mySqlMembershipProvider" type="Spring.Web.Providers.ConfigurableSqlMembershipProvider">
    <property name="connectionStringName" value="MyLocalSQLServer" />
    <property name="parameters">
        <name-values>
            <add key="description" value="membershipprovider description" />
        </name-values>
    </property>
</object>
```

Your own custom providers of course will contain additional configuration specific to your implementation.

## Customizing control dependency injection {#web-controlling-di}

You may need to customize Spring.Web's dependency injection processing, such as when using GridViews or other complex 3rd party custom controls. Often these controls are not configured using dependency injection but Spring considers each control and its nested child controls as candidates for DI. With very large (>1000) nested controls that candidate evaluation process can unecessarily slow down your page. To address this problem, you can tell Spring to not attempt to configure via DI the sections of your page that contain these controls or implementing the interface `ISupportsWebDependencyInjection` and explicitly ask Spring to inject dependencies on a particular contorol. These approaches are shown below

```csharp
[C#]
class MyControl : Control, ISupportsWebDependencyInjection
{
  private IApplicationContext _defaultApplicationContext;

  public IApplicationContext DefaultApplicationContext
  {
    get { return _defaultApplicationContext; }
    set { _defaultApplicationContext = value; }
  }

  override protected AddedControl( Control control, int index )
  {
    // handle DI for children ourselves -
    // defaults to a call to InjectDependenciesRecursive
    WebUtils.InjectDependenciesRecursive( _defaultApplicationContext, control );
    base.AddedControl( control, index );
  }
}
```

A Spring server control, `Panel`, provides an easier way to turn off dependency injection for parts of your page:

```html
<spring:Panel runat="server"
   suppressDependencyInjection="true"
   renderContainerTag="false">

   .. put your heavy controls here - they won't be touched by DI

</spring:Panel>
```

By wrapping the performance-sensitive parts of your page within this panel, you can easily turn off DI by setting the attribute `suppressDependencyInjection` to true. By default `<spring:Panel/>` will not render a container tag (\<div>, \<span>, and so on). You can modify this behavior by setting the `attribute renderContainerTag` accordingly.
