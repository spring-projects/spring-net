<%@ Page Language="C#" Inherits="Shop.NHibernateWeb.CustomerPage" %>
<html><body><%= Customer.Name %>: <%= Customer.Orders.Count %> orders</body></html>
