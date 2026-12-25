---
title: "Configuration of IApplicationContext"
description: "Register parsers, resource handlers, type aliases and type converters in the application configuration file."
---

<div id="context-configuration"></div>

Well known locations in the .NET application configuration file are used to register resource handlers, custom parsers, type alias, and custom type converts in addition to the context and objects sections mentioned previously. A sample .NET application configuration file showing all these features is shown below. Each section requires the use of a custom configuration section handler. Note that the types shown for resource handlers and parsers are fictional.

```xml
<configuration>

  <configSections>
    <sectionGroup name="spring">

      <section name="context" type="Spring.Context.Support.ContextHandler, Spring.Core"/>
      <section name="objects" type="Spring.Context.Support.DefaultSectionHandler, Spring.Core" />

      <section name="parsers" type="Spring.Context.Support.NamespaceParsersSectionHandler, Spring.Core"/>
      <section name="resourceHandlers" type="Spring.Context.Support.ResourceHandlersSectionHandler, Spring.Core"/>
      <section name="typeAliases" type="Spring.Context.Support.TypeAliasesSectionHandler, Spring.Core"/>
      <section name="typeConverters" type="Spring.Context.Support.TypeConvertersSectionHandler, Spring.Core"/>

     </sectionGroup>
  </configSections>

  <spring>
    <parsers>
      <parser type="Spring.Aop.Config.AopNamespaceParser, Spring.Aop" />
      <parser type="Spring.Data.Config.DatabaseNamespaceParser, Spring.Data" />
    </parsers>

    <resourceHandlers>
      <handler protocol="db" type="MyCompany.MyApp.Resources.MyDbResource"/>
    </resourceHandlers>

    <context caseSensitive="false">
      <resource uri="config://spring/objects"/>
      <resource uri="db://user:pass@dbName/MyDefinitionsTable"/>
    </context>

    <typeAliases>
       <alias name="WebServiceExporter" type="Spring.Web.Services.WebServiceExporter, Spring.Web"/>
       <alias name="DefaultPointcutAdvisor" type="Spring.Aop.Support.DefaultPointcutAdvisor, Spring.Aop"/>
       <alias name="AttributePointcut" type="Spring.Aop.Support.AttributeMatchMethodPointcut, Spring.Aop"/>
       <alias name="CacheAttribute" type="Spring.Attributes.CacheAttribute, Spring.Core"/>
       <alias name="MyType" type="MyCompany.MyProject.MyNamespace.MyType, MyAssembly"/>
     </typeAliases>

    <typeConverters>
      <converter for="Spring.Expressions.IExpression, Spring.Core" type="Spring.Objects.TypeConverters.ExpressionConverter, Spring.Core"/>
      <converter for="MyTypeAlias" type="MyCompany.MyProject.Converters.MyTypeConverter, MyAssembly"/>
    </typeConverters>

    <objects xmlns="http://www.springframework.net">
        ...
    </objects>

  </spring>

</configuration>
```

The new sections are described below. The attribute `caseSensitive` allows the for both `IObjectFactory` and `IApplicationContext` implementations to not pay attention to the case of the object names. This is important in web applications so that ASP.NET pages can be resolved in a case independent manner. The default value is true.

## Registering custom parsers {#context-custom-parsers}

Instead of using the default XML schema that is generic in nature to define an object's properties and dependencies, you can create your own XML schema specific to an application domain. This has the benefit of being easier to type and getting XML intellisense for the schema being used. The downside is that you need to write code that will transform this XML into Spring object definitions. One would typically implement a custom parser by deriving from the class `ObjectsNamespaceParser` and overriding the methods `int ParseRootElement(XmlElement root, XmlResourceReader reader)` and `int ParseElement(XmlElement element, XmlResourceReader reader)`. Registering custom parsers outside of App.config will be addressed in a future release.

To register a custom parser register a section handler of the type `Spring.Context.Support.NamespaceParsersSectionHandler` in the configSecitons section of App.config. The parser configuration section contains one or more \<parser> elements each with a type attribute. Below is an example that registers all the namespaces provided in Spring.

:::note

As of Spring.NET 1.2.0 it is no longer necessary to explicitly configure the namespace parsers that come with Spring via a custom section in App.config. You will still need to register custom namespace parsers if you are writing your own.

:::

```xml
<configuration>

  <configSections>
    <sectionGroup name="spring">
      <!-- other configuration section handler defined here -->
      <section name="parsers" type="Spring.Context.Support.NamespaceParsersSectionHandler, Spring.Core"/>
     </sectionGroup>
  </configSections>

  <spring>
    <parsers>
      <parser type="Spring.Aop.Config.AopNamespaceParser, Spring.Aop" />
      <parser type="Spring.Data.Config.DatabaseNamespaceParser, Spring.Data" />
      <parser type="Spring.Transaction.Config.TxNamespaceParser, Spring.Data" />
      <parser type="Spring.Validation.Config.ValidationNamespaceParser, Spring.Core" />
      <parser type="Spring.Remoting.Config.RemotingNamespaceParser, Spring.Services" />
    </parsers>
  </spring>

</configuration>
```

You can also register custom parser programmatically using the NamespaceParserRegistry. Here is an example taken from the code used in the Transactions Quickstart application.

```csharp
NamespaceParserRegistry.RegisterParser(typeof(DatabaseNamespaceParser));
NamespaceParserRegistry.RegisterParser(typeof(TxNamespaceParser));
NamespaceParserRegistry.RegisterParser(typeof(AopNamespaceParser));

IApplicationContext context =
      new XmlApplicationContext("assembly://Spring.TxQuickStart.Tests/Spring.TxQuickStart/system-test-local-config.xml");
```

## Registering custom resource handlers {#context-custom-resourcehandler}

Creating a custom resource handler means implementing the `IResource` interface. The base class `AbstractResource` is a useful starting point. Look at the Spring source for classes such as `FileSystemResource` or `AssemblyResource` for implementation tips. You can register your custom resource handler either within App.config, as shown in the program listing at the start of this section using a .`ResourceHandlersSectionHandler` or define an object of the type `Spring.Objects.Factory.Config.ResourceHandlerConfigurer` as you would any other Spring managed object. An example of the latter is shown below:

```xml
<object id="myResourceHandlers" type="Spring.Objects.Factory.Config.ResourceHandlerConfigurer, Spring.Core">
      <property name="ResourceHandlers">
          <dictionary>
              <entry key="db" value="MyCompany.MyApp.Resources.MyDbResource, MyAssembly"/>
          </dictionary>
      </property>
</object>
```

## Registering Type Aliases {#context-type-alias}

Type aliases allow you to simplify Spring configuration file by replacing fully qualified type name with an alias for frequently used types. Aliases can be registered both within a config file and programatically and can be used anywhere in the context config file where a fully qualified type name is expected. Type aliases can also be defined for generic types.

One way to configure a type alias is to define them in a custom config section in the Web/App.config file for your application, as well as the custom configuration section handler. See the previous XML configuration listing for an example that makes an alias for the WebServiceExporter type. Once you have aliases defined, you can simply use them anywhere where you would normally specify a fully qualified type name:

```xml
<object id="MyWebService" type="WebServiceExporter">
    ...
</object>

<object id="cacheAspect" type="DefaultPointcutAdvisor">
    <property name="Pointcut">
        <object type="AttributePointcut">
            <property name="Attribute" value="CacheAttribute"/>
        </object>
    </property>
    <property name="Advice" ref="aspNetCacheAdvice"/>
</object>
```

To register a type alias register a section handler of the type `Spring.Context.Support.TypeAliasesSectionHandler` in the configSecitons section of App.config. The type alias configuration section contains one or more \<alias> elements each with a name and a type attribute. Below is an example that registers the alias for WebServiceExporter

```xml
<configuration>

  <configSections>
    <sectionGroup name="spring">
      <!-- other configuration section handler defined here -->
      <section name="typeAliases" type="Spring.Context.Support.TypeAliasesSectionHandler, Spring.Core"/>
     </sectionGroup>
  </configSections>

  <spring>
    <typeAliases>
       <alias name="WebServiceExporter" type="Spring.Web.Services.WebServiceExporter, Spring.Web"/>
    </typeAliases>
  </spring>

</configuration>
```

For an example showing type aliases for generic types see [Object creation of generic types](container-overview.md#objects-creation-generic-types).

Another way is to define an object of the type `Spring.Objects.Factory.Config.TypeAliasConfigurer` within the regular \<objects> section of any standard Spring configuration file. This approach allows for more modularity in defining type aliases, for example if you can't access App.config/Web.config. An example of registration using a `TypeAliasConfigurer` is shown below

```xml
<object id="myTypeAlias" type="Spring.Objects.Factory.Config.TypeAliasConfigurer, Spring.Core">
      <property name="TypeAliases">
          <dictionary>
              <entry key="WebServiceExporter" value="Spring.Web.Services.WebServiceExporter, Spring.Web"/>
              <entry key="DefaultPointcutAdvisor" value="Spring.Aop.Support.DefaultPointcutAdvisor, Spring.Aop"/>
              <entry key="MyType" value="MyCompany.MyProject.MyNamespace.MyType, MyAssembly"/>
          </dictionary>
      </property>
</object>
```

## Registering Type Converters {#context-type-converters}

The standard .NET mechanism for specifying a type converter is to add a `TypeConverter` attribute to a type definition to specify the type of the Converter. This is the preferred way of defining type converters if you control the source code for the type that you want to define a converter for. However, this configuration section allows you to specify converters for the types that you don't control, and it also allows you to override some of the standard type converters, such as the ones that are defined for some of the types in the .NET Base Class Library.

You can specify the type converters in App.config by using Spring.Context.Support.TypeConvertersSectionHandler as shown before or define an object of the type `Spring.Objects.Factory.Config.CustomConverterConfigurer`. An example of registration using a `CustomConverterConfigurer` is shown below

```xml
<object id="myTypeConverters" type="Spring.Objects.Factory.Config.CustomConverterConfigurer, Spring.Core">
      <property name="CustomConverters">
          <dictionary>
              <entry key="System.Date" value="MyCompany.MyProject.MyNamespace.MyCustomDateConverter, MyAssembly"/>
          </dictionary>
      </property>
</object>
```
