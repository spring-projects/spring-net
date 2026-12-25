---
title: HibernateTemplate
description: Read and maintain data access classes that use HibernateTemplate.
---

`HibernateTemplate` runs an operation in the session of the current transaction, or in one of its own, and turns exceptions of NHibernate into [database exceptions](exceptions.md). Existing applications use it. For new code, use [`GetCurrentSession()`](nhibernate.md), which keeps your classes free of it.

<!-- snippet: hibernate-template-dao title="CustomerDao.cs" -->
```csharp title="CustomerDao.cs"
using NHibernate.Linq;
using Spring.Data.NHibernate.Generic;

namespace Shop.Hibernate;

public class CustomerTemplateDao(HibernateTemplate template)
{
    public void Add(Customer customer) => template.Save(customer);

    public IList<Customer> WithName(string name) =>
        template.FindByNamedParam<Customer>("from Customer c where c.Name = :name", "name", name);

    public int Count() => template.Execute(session => session.Query<Customer>().Count());
}
```
<!-- endsnippet -->

Create it with the session factory, once:

```xml
<object id="hibernateTemplate"
        type="Spring.Data.NHibernate.Generic.HibernateTemplate, Spring.Data.NHibernate5">
  <constructor-arg ref="sessionFactory" />
</object>
```

- `Execute` gives you the session, for everything that has no method of its own.
- Without a transaction, each call opens a session, saves, and closes it. Two calls are then not all or nothing, and the objects can't load anything later.
- Some classes derive from `HibernateDaoSupport`, which has a `SessionFactory` property and creates the template.
- `Spring.Data.NHibernate.HibernateTemplate` is the older class, without type parameters.

To move away from it, replace `template.Save(…)` with `sessionFactory.GetCurrentSession().Save(…)`, and make sure that every caller has a transaction. Both ways can share one.
