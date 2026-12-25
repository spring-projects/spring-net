<%@ Page Language="C#" Inherits="Shop.WebFormsValidation.SignUp" %>
<!DOCTYPE html>
<html>
<body>
  <form runat="server">
    <spring:ValidationSummary ID="Summary" runat="server" />
    <asp:TextBox ID="NameBox" runat="server" /> <spring:ValidationError ID="NameErrors" runat="server" />
    <asp:TextBox ID="AgeBox" runat="server" />
    <asp:Button ID="SaveButton" Text="Save" OnClick="Save" runat="server" />
  </form>
</body>
</html>
