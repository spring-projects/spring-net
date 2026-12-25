---
title: NHibernate sessions in web applications
description: Keep one NHibernate session for a request, or for a conversation of several requests.
---

`OpenSessionInViewModule` keeps one session open for the whole request. A page can then load lazy collections while it is rendered. Set up the [container and the page handler](web-forms.md) first: without the handler, the properties of the pages stay `null`. Then register the module in `Web.config`, with the name of the session factory object:

<!-- snippet: nhibernate-web-config title="Web.config" {2,9-10} -->
```xml title="Web.config" {2,9-10}
<appSettings>
  <add key="Spring.Data.NHibernate.Support.OpenSessionInViewModule.SessionFactoryObjectName"
       value="sessionFactory" />
</appSettings>

<system.webServer>
  <modules>
    <add name="Spring" type="Spring.Context.Support.WebSupportModule, Spring.Web" />
    <add name="OpenSessionInView"
         type="Spring.Data.NHibernate.Support.OpenSessionInViewModule, Spring.Data.NHibernate5" />
  </modules>
</system.webServer>
```
<!-- endsnippet -->

The session factory is described in [NHibernate](../data/nhibernate.md). Set its `ExposeTransactionAwareSessionFactory` to `true` for `GetCurrentSession()`.

:::caution[Save in a transaction]
The session doesn't write by itself. A change outside a [transaction](../data/transactions.md) is lost without an error, unless a later transaction of the same request writes: that one saves it too. So don't change a loaded object before you have checked the input.
:::

The session belongs to the request. After `ConfigureAwait(false)` or in `Task.Run`, `GetCurrentSession()` fails. Never use the session from two threads at once.

## One session over several requests

A conversation keeps the session, with all objects it has loaded, until you end it. That suits a form of several pages which is saved at the end. It needs the package `Spring.Web.Conversation.NHibernate5` beside `Spring.Web`:

<!-- snippet: nhibernate-web-conversation-config title="Web.config, below the module Spring" -->
```xml title="Web.config, below the module Spring"
<add name="ConversationModule"
     type="Spring.Web.Conversation.HttpModule.ConversationModule, Spring.Web.Conversation.NHibernate5" />
```
<!-- endsnippet -->

<!-- snippet: nhibernate-web-conversation-xml title="objects.config" {7,15,21,23} -->
```xml title="objects.config" {7,15,21,23}
<object type="Spring.Context.Support.HttpApplicationConfigurer, Spring.Web">
  <property name="ModuleTemplates">
    <dictionary>
      <entry key="ConversationModule">
        <object>
          <property name="ConversationManagerNameList">
            <list element-type="string"><value>conversationManager</value></list>
          </property>
        </object>
      </entry>
    </dictionary>
  </property>
</object>

<object id="conversationManager" scope="session"
        type="Spring.Web.Conversation.WebConversationManager, Spring.Web.Conversation.NHibernate5">
  <property name="SessionFactoryName" value="conversationSessionFactory" />
  <property name="EndPaused" value="true" />
</object>

<object id="editing" scope="session"
        type="Spring.Web.Conversation.WebConversationSpringState, Spring.Web.Conversation.NHibernate5">
  <property name="Id" value="editing" />
  <property name="ConversationManager" ref="conversationManager" />
  <property name="SessionFactoryName" value="conversationSessionFactory" />
  <property name="DbProviderName" value="dbProvider" />
</object>

<object type="EditCustomer.aspx">
  <property name="Conversation" ref="editing" />
</object>
```
<!-- endsnippet -->

`conversationSessionFactory` is a second `LocalSessionFactoryObject` with the same settings as the first, also `ExposeTransactionAwareSessionFactory`. `dbProvider` is the [database provider](../data/nhibernate.md) of both.

<!-- snippet: nhibernate-web-conversation-page title="EditCustomer.aspx.cs" {9,23-25,29} -->
```csharp title="EditCustomer.aspx.cs" {9,23-25,29}
public class EditCustomer : System.Web.UI.Page
{
    public IConversationState Conversation { get; set; }

    public Customer Customer { get; private set; }

    protected override void OnInit(EventArgs e)
    {
        Conversation.StartResumeConversation();

        var session = Conversation.SessionFactory.GetCurrentSession();
        Customer = session.Get<Customer>(1); // read once, then the same object in each request

        if (Request.QueryString["name"] is { } name)
        {
            Customer.Name = name;
        }

        if (Request.QueryString["save"] != null)
        {
            try
            {
                using var transaction = session.BeginTransaction();
                session.Flush();
                transaction.Commit();
            }
            finally
            {
                Conversation.EndConversation();
            }
        }
    }
}
```
<!-- endsnippet -->

- The page asks for an [`IConversationState`](api:Spring.Web.Conversation.IConversationState). Its `Id` must be the name of the object.
- `ConversationManagerNameList` needs its `element-type`.
- Nothing is written before `Flush`. Call it in a transaction, or an error leaves half of the changes in the database. End the conversation afterwards, also after an error: the session can't be used any more.
- `EndPaused` ends the other conversations of the same manager when one starts.
- `TimeOut` is in milliseconds. The default is three minutes: who needs longer for a page loses all changes, without an error. Set it on the conversation to at least the timeout of the ASP.NET session, for example `<property name="TimeOut" value="1200000" />` for 20 minutes. `0` means never.
- The session factory can't be the one of `OpenSessionInViewModule`: starting the conversation then fails. Use one of the two, or two factories.
- The objects stay in memory for each visitor. If the session of ASP.NET is kept outside the process, they must be `[Serializable]`.

The example [Spring.Data.NHibernate.Northwind](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.Data.NHibernate.Northwind) has a web project for each way.

## The way out

NHibernate works on modern .NET, but neither of these does. Load what a page needs in the service method, and keep the state of a long form in the database. See [Move a Web Forms or MVC 5 application](../upgrade/web-applications.md).
