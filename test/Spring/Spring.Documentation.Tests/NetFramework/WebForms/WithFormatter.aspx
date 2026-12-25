<%@ Page Language="C#" Inherits="Shop.WebFormsDataBinding.WithFormatter" %>
<html><body><form runat="server">
  <asp:TextBox ID="FirstVisitorBox" runat="server" /><asp:TextBox ID="PriceBox" runat="server" /><asp:TextBox ID="ReadOnlyBox" runat="server" />
  <asp:CheckBox ID="PaidBox" runat="server" />
  <asp:DropDownList ID="CountryList" runat="server"><asp:ListItem>SE</asp:ListItem><asp:ListItem>FI</asp:ListItem></asp:DropDownList>
  <asp:ListBox ID="SizeList" SelectionMode="Multiple" runat="server"><asp:ListItem>1</asp:ListItem><asp:ListItem>2</asp:ListItem><asp:ListItem>3</asp:ListItem></asp:ListBox>
  <asp:Button ID="SaveButton" Text="Save" runat="server" />
  <%= ValidationErrors.IsEmpty ? "ok" : "errors" %> <%= Values %>
</form></body></html>
