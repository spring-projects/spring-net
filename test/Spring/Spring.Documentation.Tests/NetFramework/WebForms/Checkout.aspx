<%@ Page Language="C#" Inherits="Shop.WebFormsNavigation.Checkout" %>
<!DOCTYPE html>
<html>
<head runat="server"><title>Checkout</title><spring:Head runat="server" DefaultStyleType="text/css" /></head>
<body>
  <form runat="server">
    <asp:Button ID="PayButton" Text="Pay" OnClick="Pay" runat="server" />
    <asp:Button ID="EmptyButton" Text="Empty" OnClick="Empty" runat="server" />
    <asp:Button ID="UnknownButton" Text="Unknown" OnClick="Unknown" runat="server" />
    <asp:HyperLink ID="ReceiptLink" Text="Receipt" runat="server" />
  </form>
</body>
</html>
