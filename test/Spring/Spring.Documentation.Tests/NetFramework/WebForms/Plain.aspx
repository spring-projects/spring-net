<%@ Page Language="C#" Inherits="Shop.WebFormsDataBinding.Plain" %>
<html><body><form runat="server">
  <asp:TextBox ID="PriceBox" runat="server" /><asp:TextBox ID="AmountBox" runat="server" /><asp:TextBox ID="DayBox" runat="server" />
  <asp:Button ID="SaveButton" Text="Save" runat="server" />
  <%= ValidationErrors.IsEmpty ? "ok" : "errors" %> <%= Values %>
</form></body></html>
