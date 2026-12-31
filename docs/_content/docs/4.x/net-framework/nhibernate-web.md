---
title: NHibernate sessions in web applications
description: Keep one NHibernate session for a request, or for a conversation of several requests.
---

`OpenSessionInViewModule` keeps one session open for the whole request. A page can then load lazy collections while it is rendered. Set up the [container and the page handler](web-forms.md) first: without the handler, the properties of the pages stay `null`. Then register the module in `Web.config`, with the name of the session factory object:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/NHibernateWeb/web.config#nhibernate-web-config{2,9-10 xml}[Web.config]

The session factory is described in [NHibernate](../data/nhibernate.md). Set its `ExposeTransactionAwareSessionFactory` to `true` for `GetCurrentSession()`.

:::caution[Save in a transaction]
The session doesn't write by itself. A change outside a [transaction](../data/transactions.md) is lost without an error, unless a later transaction of the same request writes: that one saves it too. So don't change a loaded object before you have checked the input.
:::

The session belongs to the request. After `ConfigureAwait(false)` or in `Task.Run`, `GetCurrentSession()` fails. Never use the session from two threads at once.

## One session over several requests

A conversation keeps the session, with all objects it has loaded, until you end it. That suits a form of several pages which is saved at the end. It needs the package `Spring.Web.Conversation.NHibernate5` beside `Spring.Web`:

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/NHibernateWeb/more.config#nhibernate-web-conversation-config{xml}[Web.config, below the module Spring]

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/NHibernateWeb/objects.config#nhibernate-web-conversation-xml{7,15,21,23 xml}[objects.config]

`conversationSessionFactory` is a second `LocalSessionFactoryObject` with the same settings as the first, also `ExposeTransactionAwareSessionFactory`. `dbProvider` is the [database provider](../data/nhibernate.md) of both.

<<< @/test/Spring/Spring.Documentation.Tests/NetFramework/NHibernateWebTests.cs#nhibernate-web-conversation-page{9,23-25,29}[EditCustomer.aspx.cs]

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
