#region hibernate-template-dao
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
#endregion
