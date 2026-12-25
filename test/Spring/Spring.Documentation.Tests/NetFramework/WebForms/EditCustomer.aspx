<%@ Page Language="C#" Inherits="Shop.WebFormsDataBinding.EditCustomer" %>
<!DOCTYPE html>
<html>
<body>
  <form runat="server">
    Name: <asp:TextBox ID="NameBox" runat="server" />
    Limit: <asp:TextBox ID="LimitBox" runat="server" />
    <spring:ValidationError ID="LimitErrors" runat="server" />
    <asp:Button ID="SaveButton" Text="Save" OnClick="Save" runat="server" />
  </form>
</body>
</html>
