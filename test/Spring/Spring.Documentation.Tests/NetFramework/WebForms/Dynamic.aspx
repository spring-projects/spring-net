<%@ Page Language="C#" %>
<script runat="server">
  protected void Page_Load(object sender, EventArgs e)
  {
    Place.Controls.Add(LoadControl("~/OrderCount.ascx"));
  }
</script>
<html><body><form runat="server"><asp:PlaceHolder ID="Place" runat="server" /></form></body></html>
