<%@ Page Language="C#" Inherits="Shop.WebScopes.ScopesPage" %>
<html><body>cart <%= Cart.Products.Count %>, totals <%= Totals.Count() %>, keeping <%= KeepingTotals.Count() %>, scanned <%= ScannedCart.Products.Count %>, same visit <%= Visit == SameVisit %>, disposed <%= Shop.WebScopes.Visit.Disposed %></body></html>
