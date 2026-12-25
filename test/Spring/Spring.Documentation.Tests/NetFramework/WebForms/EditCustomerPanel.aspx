<%@ Page Language="C#" Inherits="Shop.WebFormsDataBinding.EditCustomerPanel" %>
<!DOCTYPE html>
<html>
<body>
  <form runat="server">
    <spring:DataBindingPanel runat="server">
      <asp:TextBox ID="NameBox" BindingTarget="Customer.Name" runat="server" />
      <asp:TextBox ID="LimitBox" BindingTarget="Customer.CreditLimit" BindingFormatter="limitFormatter"
                   MessageId="limit.invalid" ErrorProviders="LimitErrors" runat="server" />
      <spring:ValidationError ID="LimitErrors" runat="server" />
    </spring:DataBindingPanel>
    <asp:Button ID="SaveButton" Text="Save" OnClick="Save" runat="server" />
  </form>
</body>
</html>
