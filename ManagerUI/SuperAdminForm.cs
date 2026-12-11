using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI;

namespace ManagerUI
{
    public partial class SuperAdminForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;
        private readonly string _tenant;
        private Panel? pnlMainContent, pnlSettings, pnlAccounts, pnlBranches, pnlAudit;
        private DataGridView? gridSettings, gridAccounts, gridBranches, gridAudit;
        private Label? lblCloudStatus;

        private readonly Color bgColor = Color.FromArgb(245, 247, 250);
        private readonly Color sidebarColor = Color.FromArgb(30, 41, 59);
        private readonly Color primaryColor = Color.FromArgb(239, 68, 68);
        private readonly Color textColor = Color.FromArgb(30, 41, 59);
        private readonly Color sidebarTextColor = Color.FromArgb(245, 235, 225);

        public SuperAdminForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            _tenant = apiService.TenantCode;
            SetupUI();
            _ = LoadAllAsync();
        }

        public SuperAdminForm(string username, string tenantCode = "TenantA")
        {
            _user = username;
            _tenant = tenantCode;
            _apiService = new ApiService(_tenant, _user, "Super Admin");
            SetupUI();
            _ = LoadAllAsync();
        }

        private async Task LoadAllAsync()
        {
            if (gridSettings != null) gridSettings.DataSource = await _apiService.GetSettingsAsync();
            if (gridAccounts != null) gridAccounts.DataSource = await _apiService.GetAccountsAsync();
            if (gridBranches != null) gridBranches.DataSource = await _apiService.GetBranchesAsync();
            if (gridAudit != null)
            {
                var dash = await _apiService.GetComprehensiveBiDashboardAsync();
                gridAudit.DataSource = dash.SupportRecords;
            }
            var sync = await _apiService.GetSyncStatusAsync();
            if (lblCloudStatus != null) lblCloudStatus.Text = $"Sync Status ({_tenant}): {sync.Message}";
        }

        private void SetupUI()
        {
            Text = $"Kopi & Co - Super Admin System Control ({_user})";
            Size = new Size(1280, 820);
            BackColor = bgColor;
            Font = new Font("Segoe UI", 10f);
            StartPosition = FormStartPosition.CenterScreen;

            var pnlSidebar = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = sidebarColor };
            Controls.Add(pnlSidebar);
            pnlSidebar.Controls.Add(new Label { Text = "Kopi & Co", Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.White, Location = new Point(25, 22), AutoSize = true });
            pnlSidebar.Controls.Add(new Label { Text = "SUPER ADMIN CONTROL", Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = primaryColor, Location = new Point(27, 56), AutoSize = true });

            AddSidebarButton(pnlSidebar, "⚙️  System & Sync Settings", 120, async (_, _) => { ShowPanel(pnlSettings); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "👤  Manage Accounts", 175, async (_, _) => { ShowPanel(pnlAccounts); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "🏢  Tenant Databases", 230, async (_, _) => { ShowPanel(pnlBranches); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "📋  Audit Logs", 285, async (_, _) => { ShowPanel(pnlAudit); await LoadAllAsync(); });

            var btnLogout = new Button { Text = "🚪 Logout", Dock = DockStyle.Bottom, Height = 48, FlatStyle = FlatStyle.Flat, BackColor = sidebarColor, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(30, 0, 0, 0) };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.Click += (_, _) => Close();
            pnlSidebar.Controls.Add(btnLogout);

            pnlMainContent = new Panel { Dock = DockStyle.Fill };
            Controls.Add(pnlMainContent);
            pnlMainContent.BringToFront();

            pnlSettings = CreateSettingsView();
            pnlAccounts = CreateAccountsView();
            pnlBranches = CreateBranchesView();
            pnlAudit = CreateAuditView();

            pnlMainContent.Controls.AddRange(new Control[] { pnlSettings, pnlAccounts, pnlBranches, pnlAudit });
            ShowPanel(pnlSettings);
        }

        private void AddSidebarButton(Panel parent, string text, int yPos, EventHandler clickEvent)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(0, yPos),
                Size = new Size(250, 48),
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(25, 0, 0, 0),
                Font = new Font("Segoe UI", 10.5f),
                ForeColor = sidebarTextColor,
                BackColor = sidebarColor,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, e) =>
            {
                foreach (Control c in parent.Controls)
                    if (c is Button b && b.Dock == DockStyle.None) { b.BackColor = sidebarColor; b.ForeColor = sidebarTextColor; b.Font = new Font("Segoe UI", 10.5f); }
                btn.BackColor = primaryColor; btn.ForeColor = Color.White; btn.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                clickEvent(s, e);
            };
            parent.Controls.Add(btn);
        }

        private void ShowPanel(Panel? target)
        {
            foreach (var p in new[] { pnlSettings, pnlAccounts, pnlBranches, pnlAudit })
                if (p != null) p.Visible = false;
            if (target != null) target.Visible = true;
        }

        private Panel CreateSettingsView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("System Settings & Cloud Synchronization", out var toolbar);
            lblCloudStatus = new Label { Text = "Checking local & cloud status...", Location = new Point(0, 10), AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = textColor };
            var btnSyncNow = DialogHelper.CreatePrimaryButton("☁ Sync Local DB to Cloud", 210, 38);
            btnSyncNow.Dock = DockStyle.Right;
            btnSyncNow.Click += async (_, _) =>
            {
                btnSyncNow.Enabled = false;
                Cursor = Cursors.WaitCursor;
                if (lblCloudStatus != null) lblCloudStatus.Text = "Syncing Master & all local branch databases to MonsterASP Cloud...";
                try
                {
                    var res = await _apiService.RunSyncAsync();
                    if (res.IsCloudReachable)
                        DialogHelper.ShowSuccess(res.Message, "Cloud Sync Completed");
                    else
                        DialogHelper.ShowError(res.Message, "Cloud Sync Failed");

                    await LoadAllAsync();
                }
                catch (Exception ex)
                {
                    DialogHelper.ShowError($"Cloud sync failed: {ex.Message}", "Cloud Sync Error");
                }
                finally
                {
                    Cursor = Cursors.Default;
                    btnSyncNow.Enabled = true;
                }
            };
            toolbar.Controls.AddRange(new Control[] { lblCloudStatus, btnSyncNow });

            gridSettings = CreateClassicGrid();
            gridSettings.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SettingKey", HeaderText = "Parameter Key", FillWeight = 28 });
            gridSettings.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SettingValue", HeaderText = "Current Value", FillWeight = 18 });
            gridSettings.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Description", HeaderText = "Description", FillWeight = 44 });
            gridSettings.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 10 });

            gridSettings.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0 && gridSettings.Columns[e.ColumnIndex].Name == "colEdit")
                {
                    if (gridSettings.Rows[e.RowIndex].DataBoundItem is SystemSetting setting)
                    {
                        using var modal = DialogHelper.CreateStandardModal($"Edit {setting.SettingKey}", 400, 230);
                        var lbl = new Label { Text = setting.Description, Location = new Point(20, 60), Size = new Size(360, 40) };
                        var txtVal = new TextBox { Location = new Point(20, 105), Width = 360, Text = setting.SettingValue };
                        var btnSave = DialogHelper.CreatePrimaryButton("Update Setting", 360, 38);
                        btnSave.Location = new Point(20, 150);
                        btnSave.Click += async (_, _) =>
                        {
                            setting.SettingValue = txtVal.Text.Trim();
                            if (await _apiService.SaveSettingAsync(setting))
                            {
                                DialogHelper.ShowSuccess("System setting updated.");
                                modal.DialogResult = DialogResult.OK;
                                await LoadAllAsync();
                            }
                        };
                        modal.Controls.AddRange(new Control[] { lbl, txtVal, btnSave });
                        modal.ShowDialog();
                    }
                }
            };

            tlp.Controls.Add(gridSettings, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private Panel CreateAccountsView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Global User Accounts (Master DB)", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add System Account", 200, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) =>
            {
                using var modal = DialogHelper.CreateStandardModal("Add System Account", 400, 360);
                var txtUser = new TextBox { PlaceholderText = "Username", Location = new Point(20, 65), Width = 360 };
                var txtFull = new TextBox { PlaceholderText = "Full Name", Location = new Point(20, 105), Width = 360 };
                var cmbRole = new ComboBox { Location = new Point(20, 145), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
                cmbRole.Items.AddRange(new object[] { "Super Admin", "Admin", "Manager", "Staff" });
                cmbRole.SelectedIndex = 1;
                var cmbTenant = new ComboBox { Location = new Point(20, 185), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
                cmbTenant.Items.AddRange(new object[] { "TenantA", "TenantB", "TenantC" });
                cmbTenant.SelectedIndex = 0;
                var btnSave = DialogHelper.CreatePrimaryButton("Save Account", 360, 40);
                btnSave.Location = new Point(20, 240);

                btnSave.Click += async (_, _) =>
                {
                    if (string.IsNullOrWhiteSpace(txtUser.Text)) { DialogHelper.ShowError("Username required."); return; }
                    if (await _apiService.SaveAccountAsync(new AppUser { Username = txtUser.Text.Trim(), FullName = txtFull.Text.Trim(), Role = cmbRole.Text, TenantCode = cmbTenant.Text, IsActive = true }))
                    {
                        DialogHelper.ShowSuccess("User account saved to Master Database.");
                        modal.DialogResult = DialogResult.OK;
                        await LoadAllAsync();
                    }
                };
                modal.Controls.AddRange(new Control[] { txtUser, txtFull, cmbRole, cmbTenant, btnSave });
                modal.ShowDialog();
            };
            toolbar.Controls.Add(btnAdd);

            gridAccounts = CreateClassicGrid();
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Username", HeaderText = "Username", FillWeight = 25 });
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Full Name", FillWeight = 30 });
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Role", HeaderText = "Assigned Role", FillWeight = 25 });
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenantCode", HeaderText = "Tenant DB", FillWeight = 20 });

            tlp.Controls.Add(gridAccounts, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private Panel CreateBranchesView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Registered Multi-Tenant Databases (Master DB)", out _);
            gridBranches = CreateClassicGrid();
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyCode", HeaderText = "Tenant Code", FillWeight = 25 });
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyName", HeaderText = "Tenant / Branch Name", FillWeight = 55 });
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 20 });
            tlp.Controls.Add(gridBranches, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private Panel CreateAuditView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("System & Tenant Support Logs", out _);
            gridAudit = CreateClassicGrid();
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerSupportId", HeaderText = "ID", FillWeight = 10 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 24 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 16 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Details", FillWeight = 36 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 14 });
            tlp.Controls.Add(gridAudit, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private TableLayoutPanel CreatePageLayout(string title, out Panel toolbar)
        {
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tlp.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill }, 0, 0);
            toolbar = new Panel { Dock = DockStyle.Fill };
            tlp.Controls.Add(toolbar, 0, 1);
            return tlp;
        }

        private DataGridView CreateClassicGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowTemplate = { Height = 34 },
                ColumnHeadersHeight = 38,
                AutoGenerateColumns = false
            };
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            return grid;
        }
    }
}