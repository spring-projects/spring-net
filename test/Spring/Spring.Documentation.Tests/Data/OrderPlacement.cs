#region transactions-service
using System.Data;
using Spring.Data.Generic;
using Spring.Transaction.Interceptor;

namespace Shop.Purchases;

public interface IOrderService
{
    void Place(string product);
}

public class OrderService(AdoTemplate ado) : IOrderService
{
    [Transaction]
    public void Place(string product)
    {
        ado.ExecuteNonQuery(CommandType.Text,
            "insert into orders(product) values (:product)", "product", DbType.String, 0, product);

        // Fails when nothing is left: the table has "check (stock >= 0)".
        ado.ExecuteNonQuery(CommandType.Text,
            "update product set stock = stock - 1 where name = :product", "product", DbType.String, 0, product);
    }
}
#endregion
