---
title: "Web Forms: data binding"
description: Move values between the controls of a page and an object, in both directions, and report input that can't be converted.
---

Derive the page from [`Spring.Web.UI.Page`](api:Spring.Web.UI.Page), and pair the property of a control with a property of your object. The page then writes the values into the controls, and reads the input back after a postback.

If the page uses its property `Master`, or `<%@ MasterType %>`, derive the master page from `Spring.Web.UI.MasterPage` too. Otherwise the property fails with an `InvalidCastException`, and `MasterType` doesn't compile.

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsDataBindingTests.cs#web-forms-data-binding-page{13-15}[EditCustomer.aspx.cs]

The prefix `spring` of the next sample must be [registered in `Web.config`](web-forms.md#register-the-controls) once.

```html title="EditCustomer.aspx" {4}
<form runat="server">
  Name: <asp:TextBox ID="NameBox" runat="server" />
  Limit: <asp:TextBox ID="LimitBox" runat="server" />
  <spring:ValidationError ID="LimitErrors" runat="server" />
  <asp:Button ID="SaveButton" Text="Save" OnClick="Save" runat="server" />
</form>
```

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/data-binding.config#web-forms-data-binding-xml{xml}[objects.config]

Both sides are [expressions](../container/expressions.md) on the page: `Customer.Name` is the name of the page's `Customer`. The methods run in this order:

| When | What happens |
|---|---|
| `Init`, first request | `InitializeModel` gets the object |
| `Init`, postback | `LoadModel` gets back what `SaveModel` returned |
| Before `Page_Load`, postback | The input goes into the object |
| Event handlers of buttons | Work with the object, not with the controls |
| `PreRender` | The object goes into the controls, then `SaveModel` is called |

## The object between two requests

`SaveModel` puts it into the session, under the path of the page.

- Two tabs with the same page share one object, so the input of one can end up in the customer of the other. To prevent that, load the object again in `LoadModel`, by a number in the address: `Request.QueryString["id"]`. `ViewState` and hidden fields are still empty at that point. Check that the visitor may edit this customer.
- After a lost session, `LoadModel` gets `null`. The sample then loads the customer again, and the input still goes in.
- If the session isn't kept in the process, the class must be `[Serializable]`.

To store it elsewhere, set `ModelPersistenceMedium` of the page.

## Input that can't be converted

The text `much` for a number changes nothing in the object. It stays in the control, for the user to correct, and `ValidationErrors` gets an error. Always check `ValidationErrors.IsEmpty` before you save.

`SetErrorMessage` names the message, and the `spring:ValidationError` control that shows it. Without it, the user sees nothing. The text comes from the resource file of the page:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/App_LocalResources/EditCustomer.aspx.resx.xml#web-forms-data-binding-resx[App_LocalResources/EditCustomer.aspx.resx]

If there is none, the page shows the name of the message. To check what the values mean, such as a limit that is too high, use [validation](web-forms-validation.md).

## Numbers and dates

They are written and read in the culture of the visitor: `1234,5` in Germany, `1234.5` in the United States. An empty text becomes `null` in a property such as `int?`, and is an error in one such as `int`.

A formatter changes the form:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsDataBindingTests.cs#web-forms-data-binding-formatter[In InitializeDataBindings]

There are `CurrencyFormatter`, `DateTimeFormatter`, `FloatFormatter`, `IntegerFormatter`, `NumberFormatter`, `PercentFormatter` and `BooleanFormatter`. For your own, implement [`IFormatter`](api:Spring.Globalization.IFormatter).

:::caution[Pass a culture to the formatter]
Bindings are created once for all visitors. A formatter without a culture keeps the one of the first visitor, and reads the input of all others wrongly.
:::

## Other controls and directions

Any property works, such as `PaidBox.Checked` or `CountryList.SelectedValue`. For a list with several choices, bind the control itself to a list:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsDataBindingTests.cs#web-forms-data-binding-list[In InitializeDataBindings]

To show a value without reading it back:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebFormsDataBindingTests.cs#web-forms-data-binding-direction[In InitializeDataBindings]

The control is the source, so `TargetToSource` means from the object to the control, and `SourceToTarget` the other way.

## Bindings in the markup

`spring:DataBindingPanel` reads them from attributes of the controls. It does the same as the first sample, without `InitializeDataBindings`:

```html title="EditCustomer.aspx" {2-4}
<spring:DataBindingPanel runat="server">
  <asp:TextBox ID="NameBox" BindingTarget="Customer.Name" runat="server" />
  <asp:TextBox ID="LimitBox" BindingTarget="Customer.CreditLimit" BindingFormatter="limitFormatter"
               MessageId="limit.invalid" ErrorProviders="LimitErrors" runat="server" />
  <spring:ValidationError ID="LimitErrors" runat="server" />
</spring:DataBindingPanel>
```

`BindingFormatter` is the name of an object:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/WebForms/data-binding.config#web-forms-data-binding-formatter-xml{xml}[objects.config]

A user control binds its own controls when it derives from `Spring.Web.UI.UserControl`, with the same methods. The page must derive from `Spring.Web.UI.Page`. The control has its own `ValidationErrors`: check those before you save as well, because the ones of the page don't contain them.

## The way out

In ASP.NET Core, model binding does this work, and `ModelState` holds the errors. See [Move a Web Forms or MVC 5 application](../upgrade/web-applications.md).
