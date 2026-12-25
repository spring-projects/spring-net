#region nhibernate-dao
using NHibernate;
using Spring.Stereotype;
using Spring.Transaction.Interceptor;

namespace Shop.Hibernate;

public class Customer
{
    public virtual int Id { get; set; }
    public virtual string Name { get; set; }
}

public interface ICustomerDao
{
    void Add(Customer customer);
    Customer ById(int id);
}

[Repository]
public class CustomerDao(ISessionFactory sessionFactory) : ICustomerDao
{
    [Transaction]
    public void Add(Customer customer) => sessionFactory.GetCurrentSession().Save(customer);

    [Transaction(ReadOnly = true)]
    public Customer ById(int id) => sessionFactory.GetCurrentSession().Get<Customer>(id);
}
#endregion
