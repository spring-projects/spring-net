<%@ Page Language="C#" MasterPageFile="~/Shop.master" %>
<%@ Register TagPrefix="shop" TagName="OrderCount" Src="~/OrderCount.ascx" %>
<asp:Content ContentPlaceHolderID="Content" runat="server">
  <shop:OrderCount runat="server" />
  <asp:TextBox ID="Search" runat="server" />
  <asp:TextBox ID="PostCode" MaxLength="5" runat="server" />
</asp:Content>
