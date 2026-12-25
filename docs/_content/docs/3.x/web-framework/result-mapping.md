---
title: "Result mapping"
description: "Map the results of page actions to target pages in the configuration."
---

<div id="web-resultmapping"></div>

In many ASP.NET applications, no built-in way exists to externalize the flow of the application. The most common way of defining application flow is by hardcoding calls to the `Response.Redirect` and `Server.Transfer` methods within event handlers.

This approach is problematic because any changes to the flow of an application necessitates code changes (with the attendant recompilation, testing, redeployment, and so on). A better way, which works in many MVC ( [Model-View-Controller](https://web.archive.org/web/20050209084059/http://msdn.microsoft.com/library/en-us/dnpatterns/html/DesMVC.asp)) web frameworks, is to enable you to externalize the mapping of action results to target pages.

Spring.Web adds this functionality to ASP.NET by allowing you to define result mappings within the definition of a page, and to then simply use logical result names within event handlers to control application flow.

In Spring.Web, a logical result is encapsulated and defined by the `Result` class; thus you can configure results like any other object:

```xml
<objects xmlns="http://www.springframework.net">

    <object id="homePageResult" type="Spring.Web.Support.Result, Spring.Web">
        <property name="TargetPage" value="~/Default.aspx"/>
        <property name="Mode" value="Transfer"/>
        <property name="Parameters">
            <dictionary>
                <entry key="literal" value="My Text"/>
                <entry key="name" value="%{UserInfo.FullName}"/>
                <entry key="host" value="%{Request.UserHostName}"/>
            </dictionary>
        </property>
    </object>

    <object id="loginPageResult" type="Spring.Web.Support.Result, Spring.Web">
        <property name="TargetPage" value="Login.aspx"/>
        <property name="Mode" value="Redirect"/>
    </object>

    <object type="UserRegistration.aspx" parent="basePage">
        <property name="UserManager" ref="userManager"/>
        <property name="Results">
            <dictionary>
                <entry key="userSaved" value-ref="homePageResult"/>
                <entry key="cancel" value-ref="loginPageResult"/>
            </dictionary>
        </property>
    </object>

</objects>
```

The only property for which you *must* supply a value for each result is the `TargetPage` property. The value of the `Mode` property can be `Transfer`, `TransferNoPreserve`, or `Redirect`, and defaults to `Transfer` if none is specified. `TransferNoPreserve` issues a server-side transfer with 'preserveForm=false', so that QueryString and Form data are not preserved.

If your target page requires parameters, you can define them with the `Parameters` dictionary property. You specify literal values or [object navigation expressions](../expressions/index.md) for such parameter values. An expression is evaluated in the context of the page in which the result is being referenced. In the preceding example, any page that uses the `homePageResult` needs to expose a `UserInfo` property on the page class itself.

:::note

In Spring.NET 1.1.0 and earlier, the prefix indicated an object navigation expression in the `Parameters` dictionary property was the dollar sign, for example, `${UserInfo.FullName}`. This convention conflicted with the prefix used to perform property replacement, the dollar sign, as described in the section [PropertyPlaceholderConfigurer](../ioc-container/container-extension-points.md#objects-factory-placeholderconfigurer). As a workaround you can differentiate the prefix and suffix used in `PropertyPlaceholderConfigurer`, for example prefix = $${ and suffix = }. In Spring. NET 1.1.1, a new prefix character, the percent sign (i.e.`%{UserInfo.FullName}`.) can be used in the `Parameters` dictionary to avoid this conflict , so you can keep the familiar NAnt style PropertyPlaceholderConfigurer defaults.

:::

Parameters are handled differently depending on the result mode. For redirect results, every parameter is converted to a string, then URL encoded, and finally appended to a redirect query string. Parameters for transfer results are added to the `HttpContext.Items` collection before the request is transferred to the target page. Transfers are more flexible because any object can be passed as a parameter between pages. They are also more efficient because they don't require a round-trip to the client and back to the server, so transfer mode is recommended as the preferred result mode (it is also the current default).

:::tip

If you need to customize how a redirect request is generated, for example, to encrypt the request parameters, subclass the Request object and override one or more protected methods, for example `string BuildUrl( string resolvedPath, IDictionary resolvedParameters )`. See the API documentation for additional information.

:::

The preceding example shows independent result object definitions, which are useful for global results such as a home- and login- page. `Result` definitions are only used by one page should be simply embedded within the definition of a page, either as inner object definitions or using a special shortcut notation for defining a result definition:

```xml
<object type="~/UI/Forms/UserRegistration.aspx" parent="basePage">
  <property name="UserManager">
    <ref object="userManager"/>
  </property>

  <property name="Results">
    <dictionary>
      <entry key="userSaved" value="redirect:UserRegistered.aspx?status=Registration Successful,user=${UserInfo}"/>
      <entry key="cancel" value-ref="homePageResult"/>
    </dictionary>
  </property>
</object>
```

The short notation for the result must adhere to the following format...

```text
[<mode>:]<targetPage>[?param1,param2,...,paramN]
```

Possible values for the `mode` value referred to in the preceding notation snippet:

- `redirect`: calls Response.Redirect(string)
- `redirectNoAbort`: calls Response.Redirect(string, false)
- `transfer`: calls Server.Transfer(string)
- `TransferNoPreserve`: calls Server.Transfer(string, false)

These values correspond to the values of the ResultMode enumeration. A comma separates parameters instead of an ampersand; this avoids laborious ampersand escaping within an XML object definition. The use of the ampersand character is still supported if required, but you then have to specify the ampersand character using the well known & entity reference.

After you define your results, you can use them within the event handlers of your pages (`UserRegistration.apsx.cs`):

```csharp
private void SaveUser(object sender, EventArgs e)
{
    UserManager.SaveUser(UserInfo);
    SetResult("userSaved");
}

public void Cancel(object sender, EventArgs e)
{
    SetResult("cancel");
}

protected override void OnInit(EventArgs e)
{
    InitializeComponent();

    this.saveButton.Click += new EventHandler(this.SaveUser);
    this.cancelButton.Click += new EventHandler(this.Cancel);

    base.OnInit(e);
}
```

You can further refactor the preceding example and use defined constants, which is advisable when a logical result name such as "home" is likely to be referenced by many pages.

## Registering user defined transfer modes {#web-resultmapping-custom}

You can also register a custom interpreter that can parse the shorthand string representation that creates a Result object. To do this you should view the result mapping string representation as consisting of two parts:

```text
<resultmode>:<textual result representation>
```

The interface `IResultFactory` is responsible for creating an IResult object from these two pieces:

```csharp
public interface IResultFactory
{
    IResult CreateResult( string resultMode, string resultText );
}
```

You use a `ResultFactoryRegistry` to associate a given resultmode string with an `IResultFactory` implementation:

```csharp
class MySpecialResultLogic : IResult
{
  ...
}

class MySpecialResultLogicFactory : IResultFactory
{
   IResult Create( string mode, string expression ) {
     /* ... convert 'expression' into MySpecialResultLogic */
   }
}

// register with global factory
ResultFactoryRegistry.RegisterResultFactory( "mySpecialMode", new MySpecialResultLogicFactory );
```

You then use the custom `continue` mode in your page:

```xml
<-- configure your Results -->
<object type="mypage.aspx">
   <property name="Results">
      <dictionary>
         <entry key="continue" value="mySpecialMode:<some MySpecialResultLogic string representation>" />
      </dictionary>
   </property>
</object>
```

The result redirection is done as before, by calling `myPage.SetResult("cancel");`
