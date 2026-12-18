using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin;

public sealed class AdminOverviewDashboardView : UserControl
{
    private readonly ApiService _api;
    private readonly FlowLayoutPanel _cards;
    private readonly Label _status;
    public AdminOverviewDashboardView(ApiService api)
    {
        _api = api; Dock = DockStyle.Fill; BackColor = DialogHelper.BgColor;
        var root = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24), BackColor = DialogHelper.BgColor };
        var title = new Label { Text = "Business Overview", Dock = DockStyle.Top, Height = 42, Font = new Font("Segoe UI", 19, FontStyle.Bold), ForeColor = Color.FromArgb(75, 48, 30) };
        _status = new Label { Dock = DockStyle.Bottom, Height = 28, ForeColor = Color.DimGray };
        _cards = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 130, WrapContents = true, AutoScroll = false, BackColor = DialogHelper.BgColor };
        root.Controls.Add(_cards); root.Controls.Add(_status); root.Controls.Add(title); Controls.Add(root);
    }
    public async Task ReloadAsync(bool branchFeatureEnabled)
    {
        _status.Text = "Loading business overview...";
        try
        {
            var purchasesTask = _api.GetPurchasesAsync();
            var branchesTask = branchFeatureEnabled ? _api.GetStoreBranchesAsync() : Task.FromResult(new System.Collections.Generic.List<StoreBranchClientDto>());
            await Task.WhenAll(purchasesTask, branchesTask);
            var purchases = await purchasesTask; var branches = await branchesTask;
            var completed = purchases.Where(x => !x.IsArchived && !string.Equals(x.PaymentStatus, "Voided", StringComparison.OrdinalIgnoreCase) && !string.Equals(x.PaymentStatus, "Cancelled", StringComparison.OrdinalIgnoreCase)).ToList();
            decimal sales = completed.Sum(x => x.TotalAmount);
            _cards.Controls.Clear();
            AddCard("TOTAL BRANCHES", branchFeatureEnabled ? branches.Count.ToString("N0") : "Not subscribed", "Physical store locations");
            AddCard("ACTIVE BRANCHES", branchFeatureEnabled ? branches.Count(x => x.IsActive).ToString("N0") : "Not subscribed", "Currently operating locations");
            AddCard("TOTAL SALES", $"₱{sales:N2}", "Based on available purchase records");
            AddCard("PURCHASE RECORDS", completed.Count.ToString("N0"), "Non-voided / non-cancelled purchases");
            _status.Text = $"Updated {DateTime.Now:MMM dd, yyyy h:mm tt}";
        }
        catch (Exception ex) { _status.Text = "Unable to load business overview"; DialogHelper.ShowError(ex.Message); }
    }
    private void AddCard(string heading, string value, string detail)
    {
        var card = new Panel { Width = 245, Height = 100, BackColor = Color.White, Margin = new Padding(0, 0, 14, 12), Padding = new Padding(14), BorderStyle = BorderStyle.FixedSingle };
        card.Controls.Add(new Label { Text = heading, Dock = DockStyle.Top, Height = 22, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.DimGray });
        card.Controls.Add(new Label { Text = value, Dock = DockStyle.Top, Height = 36, Font = new Font("Segoe UI", 19f, FontStyle.Bold), ForeColor = Color.FromArgb(92, 58, 33) });
        card.Controls.Add(new Label { Text = detail, Dock = DockStyle.Bottom, Height = 20, Font = new Font("Segoe UI", 8f), ForeColor = Color.Gray });
        _cards.Controls.Add(card);
    }
}
