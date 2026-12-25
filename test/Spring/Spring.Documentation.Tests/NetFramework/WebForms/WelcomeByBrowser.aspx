<%@ Page Language="C#" Inherits="Shop.WebFormsLocalization.Welcome" %>
<!DOCTYPE html>
<html><body><form runat="server">
    <asp:Label ID="Greeting" runat="server" />
    <asp:Label ID="Orders" runat="server" />
    <asp:Label ID="Cultures" runat="server" />
    <spring:LocalizedImage ID="Flag" ImageName="flag.png" runat="server" />
    <asp:Button ID="Finnish" Text="Suomeksi" OnClick="ChooseFinnish" runat="server" />
</form></body></html>
