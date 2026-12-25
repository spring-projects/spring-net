<%@ Page Language="C#" AutoEventWireup="true" Inherits="Shop.WebForms.Orders" %>
<!DOCTYPE html>
<html>
<body>
  <asp:Repeater ID="OrderList" runat="server">
    <ItemTemplate><p><%# Container.DataItem %></p></ItemTemplate>
  </asp:Repeater>
</body>
</html>
