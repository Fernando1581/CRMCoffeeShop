using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin;

public sealed class AdminBusinessOverviewView : UserControl
{
    private readonly ApiService _api;
    private bool _hasBranchFeature;
    private readonly FlowLayoutPanel _cards = new() { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true, Padding = new Padding(4) };
    private readonly Label _updated = new() { Dock = DockStyle.Fill, AutoSize = true, ForeColor = Color.DimGray, TextAlign = ContentAlignment.MiddleLeft };
    private readonly DataGridView _branches = DialogHelper.CreateCenteredGrid();

    public AdminBusinessOverviewView(ApiService api, bool hasBranchFeature)
    {
        _api = api;
        _hasBranchFeature = hasBranchFeature;
        Dock = DockStyle.Fill;
        BackColor = DialogHelper.BgColor;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 145));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        var title = new Label { Text = "Business Overview", Font = new Font("Segoe UI", 22, FontStyle.Bold), ForeColor = Color.FromArgb(75, 48, 30), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _branches.Dock = DockStyle.Fill;
        _branches.ReadOnly = true;
        _branches.AllowUserToAddRows = false;
        _branches.AutoGenerateColumns = false;
        _branches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "BranchCode", HeaderText = "Branch Code", FillWeight = 15 });
        _branches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "BranchName", HeaderText = "Branch Name", FillWeight = 25 });
        _branches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Address", HeaderText = "Address", FillWeight = 40 });
        _branches.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 10 });

        root.Controls.Add(title, 0, 0);
        root.Controls.Add(_cards, 0, 1);
        root.Controls.Add(_branches, 0, 2);
        root.Controls.Add(_updated, 0, 3);
        Controls.Add(root);
    }

    public void SetBranchFeatureEnabled(bool enabled)
    {
        _hasBranchFeature = enabled;
        _branches.Visible = enabled;
    }

    public async Task ReloadAsync()
    {
        try
        {
            var purchasesTask = _api.GetPurchasesAsync();
            var branchesTask = _hasBranchFeature
                ? _api.GetPhysicalBranchesAsync()
                : Task.FromResult(new System.Collections.Generic.List<PhysicalBranchClientDto>());
            await Task.WhenAll(purchasesTask, branchesTask);
            var purchases = (await purchasesTask).Where(x => !x.IsArchived).ToList();
            var branches = await branchesTask;

            _cards.Controls.Clear();
            AddCard("Total Branches", _hasBranchFeature ? branches.Count.ToString("N0") : "Not subscribed");
            AddCard("Active Branches", _hasBranchFeature ? branches.Count(x => x.IsActive).ToString("N0") : "Not subscribed");
            AddCard("Total Sales", purchases.Sum(x => x.TotalAmount).ToString("C"));
            AddCard("Customer Purchases", purchases.Count.ToString("N0"));

            _branches.DataSource = null;
            _branches.DataSource = branches;
            _branches.Visible = _hasBranchFeature;
            _updated.Text = $"Updated {DateTime.Now:g}";
        }
        catch (Exception ex)
        {
            _updated.Text = "Unable to load business overview: " + ex.Message;
        }
    }

    private void AddCard(string title, string value)
    {
        var card = new Panel { Width = 235, Height = 112, BackColor = Color.White, Margin = new Padding(0, 0, 14, 14), Padding = new Padding(16), BorderStyle = BorderStyle.FixedSingle };
        card.Controls.Add(new Label { Text = title.ToUpperInvariant(), Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.DimGray, Location = new Point(14, 14), AutoSize = true });
        card.Controls.Add(new Label { Text = value, Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Color.FromArgb(75, 48, 30), Location = new Point(14, 43), AutoSize = true, MaximumSize = new Size(200, 45) });
        _cards.Controls.Add(card);
    }
}
