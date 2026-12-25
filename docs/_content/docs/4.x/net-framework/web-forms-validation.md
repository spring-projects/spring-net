---
title: "Web Forms: show validation errors"
description: Check the input of a page with a validator from the container, and show each message in its place.
---

Inject a [validator](../container/validation.md) into the page and call `Validate`. It returns whether the object is valid, and hands the messages to the controls of the page.

<!-- snippet: web-forms-validation-page title="SignUp.aspx.cs" {5} -->
```csharp title="SignUp.aspx.cs" {5}
public IValidator SignUpValidator { get; set; }

protected void Save(object sender, EventArgs e)
{
    if (Validate(Customer, SignUpValidator) && ValidationErrors.IsEmpty)
    {
        Response.Write("saved");
    }
}
```
<!-- endsnippet -->

<!-- snippet: web-forms-validation-xml title="objects.config" {5,8} -->
```xml title="objects.config" {5,8}
<objects xmlns="http://www.springframework.net" xmlns:v="http://www.springframework.net/validation">

  <v:group id="signUpValidator">
    <v:required test="Name">
      <v:message id="name.required" providers="NameErrors,Summary" />
    </v:required>
    <v:condition test="Age >= 18" when="Age != null">
      <v:message id="age.low" providers="Summary">
        <v:param value="Age" />
      </v:message>
    </v:condition>
  </v:group>

  <object type="SignUp.aspx">
    <property name="SignUpValidator" ref="signUpValidator" />
  </object>

</objects>
```
<!-- endsnippet -->

A provider is the `ID` of a control: `ValidationError` for one place, `ValidationSummary` for a list. The prefix `spring` must be [registered in `Web.config`](web-forms.md#register-the-controls) once.

```html title="SignUp.aspx" {2,3}
<form runat="server">
  <spring:ValidationSummary ID="Summary" runat="server" />
  <asp:TextBox ID="NameBox" runat="server" /> <spring:ValidationError ID="NameErrors" runat="server" />
  <asp:TextBox ID="AgeBox" runat="server" />
  <asp:Button ID="SaveButton" Text="Save" OnClick="Save" runat="server" />
</form>
```

The page derives from `Spring.Web.UI.Page` and fills `Customer` by [data binding](web-forms-data-binding.md). The validator doesn't see input that couldn't be converted, so check `ValidationErrors.IsEmpty` too. The texts are in the resource file `App_LocalResources/SignUp.aspx.resx`, under the `id` of the message. A provider without a control is ignored.

## HTML in messages

The controls write the text of a message as HTML, so `<b>{0}</b> is taken.` works. The value of a `<v:param>` is plain text, and the controls encode it: the name `A & B` appears as it was entered.

- Bring input into a message only as a parameter. Never build the text of a message from it.
- A parameter that is HTML on purpose must be an `IHtmlString`, such as a `System.Web.HtmlString`.
- A class of your own for the property `Renderer` gets the messages with encoded parameters. Don't encode them again.

On modern .NET, a controller can call [the same validator](../container/validation.md).
