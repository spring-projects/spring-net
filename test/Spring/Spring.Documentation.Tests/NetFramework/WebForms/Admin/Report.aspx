<%@ Page Language="C#" Inherits="Shop.WebForms.Report" %>
<html><body><%= Repository.OpenOrders().Count %> orders, <%= Spring.Context.Support.WebApplicationContext.Current.ContainsObject("ofTheFolder") %></body></html>
