using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin;

public sealed class SuperAdminAccountsView : UserControl
{
    private readonly ApiService _api;
    private readonly DataGridView _grid = DialogHelper.CreateCenteredGrid();
    private readonly TextBox _search = new() { Width = 250, PlaceholderText = "Search name, username or tenant" };
    private readonly ComboBox _status = new() { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _total = new() { AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
    private readonly Label _active = new() { AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
    private readonly Label _inactive = new() { AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
    private System.Collections.Generic.List<AccountItemClientDto> _accounts = new();

    public SuperAdminAccountsView(ApiService api)
    {
        _api = api;
        Dock = DockStyle.Fill;
        BackColor = DialogHelper.BgColor;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new Panel { Dock = DockStyle.Fill };
        header.Controls.Add(new Label { Text = "Admin Panel", Font = new Font("Segoe UI", 21, FontStyle.Bold), ForeColor = Color.FromArgb(75, 48, 30), AutoSize = true, Location = new Point(0, 4) });
        var add = DialogHelper.CreatePrimaryButton("+ Add Administrator", 190, 38);
        add.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        add.Location = new Point(Width - 220, 0);
        add.Click += async (_, _) => await EditAsync(null);
        header.Resize += (_, _) => add.Location = new Point(header.ClientSize.Width - add.Width, 0);
        header.Controls.Add(add);

        var summary = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 8, 0, 8) };
        summary.Controls.Add(SummaryCard("Total Administrators", _total));
        summary.Controls.Add(SummaryCard("Active", _active));
        summary.Controls.Add(SummaryCard("Inactive", _inactive));

        var content = new Panel { Dock = DockStyle.Fill };
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, WrapContents = false };
        _status.Items.AddRange(new object[] { "All statuses", "Active", "Inactive" });
        _status.SelectedIndex = 0;
        _search.TextChanged += (_, _) => ApplyFilter();
        _status.SelectedIndexChanged += (_, _) => ApplyFilter();
        filters.Controls.Add(_search);
        filters.Controls.Add(_status);
        content.Controls.Add(_grid);
        content.Controls.Add(filters);

        _grid.AutoGenerateColumns = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Administrator", FillWeight = 22 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Username", HeaderText = "Username / Email", FillWeight = 22 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenantCode", HeaderText = "Assigned Tenant", FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Role", HeaderText = "Role", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IsActive", HeaderText = "Account Status", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewButtonColumn { Name = "EditAdmin", HeaderText = "Edit", Text = "Edit", UseColumnTextForButtonValue = true, FillWeight = 7 });
        _grid.Columns.Add(new DataGridViewButtonColumn { Name = "ToggleAdmin", HeaderText = "Activate / Deactivate", Text = "Change", UseColumnTextForButtonValue = true, FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewButtonColumn { Name = "ResetAdmin", HeaderText = "Reset Password", Text = "Reset", UseColumnTextForButtonValue = true, FillWeight = 10 });
        _grid.CellContentClick += async (_, e) =>
        {
            if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].DataBoundItem is not AccountItemClientDto selected) return;
            var action = _grid.Columns[e.ColumnIndex].Name;
            if (action == "EditAdmin") await EditAsync(selected);
            else if (action == "ToggleAdmin") await ToggleStatusAsync(selected);
            else if (action == "ResetAdmin") await ResetPasswordAsync(selected);
        };

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(summary, 0, 1);
        root.Controls.Add(content, 0, 2);
        Controls.Add(root);
    }

    private static Control SummaryCard(string title, Label value)
    {
        var card = new Panel { Width = 230, Height = 78, BackColor = Color.White, Margin = new Padding(0, 0, 12, 0), Padding = new Padding(12), BorderStyle = BorderStyle.FixedSingle };
        card.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = Color.DimGray, Location = new Point(10, 8) });
        value.Location = new Point(10, 31);
        card.Controls.Add(value);
        return card;
    }

    public async Task ReloadAsync()
    {
        _accounts = await _api.GetAccountsListAsync();
        _total.Text = _accounts.Count.ToString("N0");
        _active.Text = _accounts.Count(x => x.IsActive).ToString("N0");
        _inactive.Text = _accounts.Count(x => !x.IsActive).ToString("N0");
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var term = _search.Text.Trim();
        var rows = _accounts.Where(x =>
            (string.IsNullOrWhiteSpace(term) ||
             x.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             x.Username.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             (x.TenantCode ?? "").Contains(term, StringComparison.OrdinalIgnoreCase)) &&
            (_status.SelectedIndex == 0 ||
             (_status.SelectedIndex == 1 && x.IsActive) ||
             (_status.SelectedIndex == 2 && !x.IsActive))).ToList();
        _grid.DataSource = null;
        _grid.DataSource = rows;
    }

    private async Task EditAsync(AccountItemClientDto? account)
    {
        var tenants = await _api.GetBranchesListAsync();
        using var modal = DialogHelper.CreateStandardModal(account == null ? "Add Administrator" : "Edit Administrator", 460, 390);
        var fullName = new TextBox { Location = new Point(25, 65), Width = 390, Text = account?.FullName ?? "" };
        var username = new TextBox { Location = new Point(25, 125), Width = 390, Text = account?.Username ?? "", ReadOnly = account != null };
        var tenant = new ComboBox { Location = new Point(25, 185), Width = 390, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var item in tenants) tenant.Items.Add(item.CompanyCode);
        if (!string.IsNullOrWhiteSpace(account?.TenantCode) && !tenant.Items.Contains(account.TenantCode)) tenant.Items.Add(account.TenantCode);
        if (tenant.Items.Count > 0) tenant.SelectedItem = account?.TenantCode ?? tenant.Items[0];
        var password = new TextBox { Location = new Point(25, 245), Width = 390, UseSystemPasswordChar = true };
        modal.Controls.AddRange(new Control[] {
            new Label { Text = "Full Name", Location = new Point(25, 42), AutoSize = true }, fullName,
            new Label { Text = "Username / Email", Location = new Point(25, 102), AutoSize = true }, username,
            new Label { Text = "Assigned Tenant", Location = new Point(25, 162), AutoSize = true }, tenant,
            new Label { Text = account == null ? "Initial Password" : "New Password (optional)", Location = new Point(25, 222), AutoSize = true }, password
        });
        var save = DialogHelper.CreatePrimaryButton(account == null ? "Create Administrator" : "Save Changes", 390, 40);
        save.Location = new Point(25, 290);
        save.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(fullName.Text) || string.IsNullOrWhiteSpace(username.Text) || tenant.SelectedItem == null)
            {
                DialogHelper.ShowError("Full name, username, and tenant are required.");
                return;
            }
            if (account == null && string.IsNullOrWhiteSpace(password.Text))
            {
                DialogHelper.ShowError("An initial password is required.");
                return;
            }
            save.Enabled = false;
            try
            {
                if (account == null)
                {
                    await _api.CreateAccountItemAsync(new AccountSaveClientRequest { Username = username.Text.Trim(), FullName = fullName.Text.Trim(), Password = password.Text, Role = "Admin", TenantCode = tenant.Text, IsActive = true });
                }
                else
                {
                    await _api.UpdateAccountItemAsync(account.AppUserId, new AccountSaveClientRequest { Username = account.Username, FullName = fullName.Text.Trim(), Role = "Admin", TenantCode = tenant.Text, IsActive = account.IsActive, NewPassword = string.IsNullOrWhiteSpace(password.Text) ? null : password.Text });
                }
                DialogHelper.ShowSuccess(account == null ? "Administrator created." : "Administrator updated.");
                modal.DialogResult = DialogResult.OK;
                await ReloadAsync();
            }
            catch (Exception ex) { DialogHelper.ShowError(ex.Message); }
            finally { save.Enabled = true; }
        };
        modal.Controls.Add(save);
        modal.ShowDialog();
    }

    private async Task ToggleStatusAsync(AccountItemClientDto account)
    {
        var action = account.IsActive ? "deactivate" : "activate";
        var details = $"{account.FullName}\n{account.Username}\nTenant: {account.TenantCode}\nCurrent status: {(account.IsActive ? "Active" : "Inactive")}\n\nDo you want to {action} this administrator?";
        if (MessageBox.Show(details, $"Confirm {action}", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            await _api.UpdateAccountItemAsync(account.AppUserId, new AccountSaveClientRequest { Username = account.Username, FullName = account.FullName, Role = "Admin", TenantCode = account.TenantCode, IsActive = !account.IsActive });
            DialogHelper.ShowSuccess($"Administrator {action}d.");
            await ReloadAsync();
        }
        catch (Exception ex) { DialogHelper.ShowError(ex.Message); }
    }

    private async Task ResetPasswordAsync(AccountItemClientDto account)
    {
        using var modal = DialogHelper.CreateStandardModal("Reset Administrator Password", 420, 220);
        var password = new TextBox { Location = new Point(20, 75), Width = 370, UseSystemPasswordChar = true };
        var save = DialogHelper.CreatePrimaryButton("Reset Password", 370, 40);
        save.Location = new Point(20, 120);
        modal.Controls.Add(new Label { Text = $"New password for {account.Username}", Location = new Point(20, 48), AutoSize = true });
        modal.Controls.Add(password);
        save.Click += async (_, _) =>
        {
            if (password.Text.Length < 6) { DialogHelper.ShowError("Password must contain at least 6 characters."); return; }
            try
            {
                await _api.ResetAccountPasswordAsync(account.AppUserId, password.Text);
                DialogHelper.ShowSuccess("Password reset successfully.");
                modal.DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { DialogHelper.ShowError(ex.Message); }
        };
        modal.Controls.Add(save);
        modal.ShowDialog();
    }
}
