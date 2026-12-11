using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI;

namespace ManagerUI
{
    public partial class StaffForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;
        private readonly string _tenant;
        private Panel? pnlMainContent, pnlPurchases, pnlPayments, pnlCustomers, pnlSupport;
        private PaymentsViewControl? _paymentsControl;
        private DataGridView? gridPurchases, gridCustomers, gridSupport;
        private Label? lblSyncBadge;

        private readonly Color bgColor = Color.FromArgb(245, 247, 250);
        private readonly Color sidebarColor = Color.FromArgb(92, 58, 33);
        private readonly Color primaryColor = Color.FromArgb(245, 158, 11);
        private readonly Color textColor = Color.FromArgb(30, 41, 59);
        private readonly Color sidebarTextColor = Color.FromArgb(245, 235, 225);

        public StaffForm() : this("staff_a", "TenantA") { }

        public StaffForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            _tenant = apiService.TenantCode;
            SetupUI();
            _ = RefreshAllAsync();
        }

        public StaffForm(string username, string tenantCode = "TenantA")
        {
            _user = username;
            _tenant = tenantCode;
            _apiService = new ApiService(_tenant, _user, "Staff");
            SetupUI();
            _ = RefreshAllAsync();
        }

        private async Task RefreshAllAsync()
        {
            if (gridPurchases != null) gridPurchases.DataSource = await _apiService.GetPurchasesAsync();
            if (_paymentsControl != null) await _paymentsControl.ReloadAsync();
            if (gridCustomers != null) gridCustomers.DataSource = await _apiService.GetCustomersAsync();
            if (gridSupport != null) gridSupport.DataSource = await _apiService.GetSupportListAsync();

            var sync = await _apiService.GetSyncStatusAsync();
            if (lblSyncBadge != null)
            {
                lblSyncBadge.Text = sync.IsCloudReachable ? "● Online (Backup Synced)" : "● Local DB Active";
                lblSyncBadge.ForeColor = sync.IsCloudReachable ? Color.LightGreen : Color.Gold;
            }
        }

        private void SetupUI()
        {
            Text = $"Kopi & Co - Staff Front-Desk Portal ({_user} | {_tenant})";
            DialogHelper.ApplyStandardWindowSize(this);
            BackColor = bgColor;
            Font = new Font("Segoe UI", 10f);

            var pnlSidebar = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = sidebarColor };
            Controls.Add(pnlSidebar);

            var pnlLogoBg = new Panel { Location = new Point(20, 20), Size = new Size(50, 50), BackColor = Color.White };
            try { pnlLogoBg.Controls.Add(new PictureBox { Image = Image.FromFile("Resources/logo.png"), SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, Padding = new Padding(2) }); }
            catch { pnlLogoBg.Controls.Add(new Label { Text = "☕", Font = new Font("Segoe UI", 20f), ForeColor = primaryColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter }); }
            pnlSidebar.Controls.Add(pnlLogoBg);

            pnlSidebar.Controls.Add(new Label { Text = "Kopi & Co", Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.White, Location = new Point(80, 22), Width = 160, Height = 30, UseMnemonic = false });
            pnlSidebar.Controls.Add(new Label { Text = $"STAFF • {_tenant.ToUpper()}", Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = primaryColor, Location = new Point(82, 56), AutoSize = true });

            AddSidebarButton(pnlSidebar, "🛒  Customer Purchases", 120, async (_, _) => { ShowPanel(pnlPurchases); await RefreshAllAsync(); });
            AddSidebarButton(pnlSidebar, "💳  Payments", 175, async (_, _) => { ShowPanel(pnlPayments); if (_paymentsControl != null) await _paymentsControl.ReloadAsync(); });
            AddSidebarButton(pnlSidebar, "👥  Customer Records", 230, async (_, _) => { ShowPanel(pnlCustomers); await RefreshAllAsync(); });
            AddSidebarButton(pnlSidebar, "💬  Customer Support", 285, async (_, _) => { ShowPanel(pnlSupport); await RefreshAllAsync(); });

            lblSyncBadge = new Label { Text = "● Local DB Active", Dock = DockStyle.Bottom, Height = 36, ForeColor = Color.LightGreen, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
            pnlSidebar.Controls.Add(lblSyncBadge);

            var btnLogout = new Button { Text = "🚪 Logout", Dock = DockStyle.Bottom, Height = 48, FlatStyle = FlatStyle.Flat, BackColor = sidebarColor, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(30, 0, 0, 0) };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.Click += (_, _) => Close();
            pnlSidebar.Controls.Add(btnLogout);

            pnlMainContent = new Panel { Dock = DockStyle.Fill };
            Controls.Add(pnlMainContent);
            pnlMainContent.BringToFront();

            pnlPurchases = CreatePurchasesView();
            pnlPayments = CreatePaymentsView();
            pnlCustomers = CreateCustomersView();
            pnlSupport = CreateSupportView();

            pnlMainContent.Controls.AddRange(new Control[] { pnlPurchases, pnlPayments, pnlCustomers, pnlSupport });
            ShowPanel(pnlPurchases);
        }

        private void AddSidebarButton(Panel parent, string text, int yPos, EventHandler clickEvent)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(0, yPos),
                Size = new Size(250, 50),
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(28, 0, 0, 0),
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
            foreach (var p in new[] { pnlPurchases, pnlPayments, pnlCustomers, pnlSupport })
                if (p != null) p.Visible = false;
            if (target != null) target.Visible = true;
        }

        private Panel CreatePurchasesView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            tlp.Controls.Add(new Label { Text = "Customer Purchases", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill }, 0, 0);

            var toolbar = new Panel { Dock = DockStyle.Fill };
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add New Purchase", 190, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += async (_, _) =>
            {
                if (await PurchaseEntryModal.ShowAsync(_apiService, null))
                    await RefreshAllAsync();
            };
            toolbar.Controls.Add(btnAdd);
            tlp.Controls.Add(toolbar, 0, 1);

            gridPurchases = DialogHelper.CreateCenteredGrid();
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseId", HeaderText = "ID", FillWeight = 7 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TransactionId", HeaderText = "Transaction ID", FillWeight = 18 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 19 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentMethod", HeaderText = "Payment", FillWeight = 11 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ItemsSummary", HeaderText = "Items", FillWeight = 22 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalAmount", HeaderText = "Total", FillWeight = 10, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseDate", HeaderText = "Date", FillWeight = 13, DefaultCellStyle = new DataGridViewCellStyle { Format = "g" } });

            tlp.Controls.Add(gridPurchases, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private Panel CreatePaymentsView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            _paymentsControl = new PaymentsViewControl(_apiService);
            pnl.Controls.Add(_paymentsControl);
            return pnl;
        }

        private Panel CreateCustomersView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            tlp.Controls.Add(new Label { Text = "Customer Records", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill }, 0, 0);

            var toolbar = new Panel { Dock = DockStyle.Fill };
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Register Customer", 190, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowCustomerModal(null);
            toolbar.Controls.Add(btnAdd);
            tlp.Controls.Add(toolbar, 0, 1);

            gridCustomers = DialogHelper.CreateCenteredGrid();
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerId", HeaderText = "ID", FillWeight = 7 });
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Full Name", FillWeight = 26 });
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EmailAddress", HeaderText = "Email", FillWeight = 26 });
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "LoyaltyPoints", HeaderText = "Loyalty Pts", FillWeight = 12 });
            gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colPayments", HeaderText = "Payments", Text = "💳 History", UseColumnTextForButtonValue = true, FillWeight = 13 });
            gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 8 });
            gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colDelete", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 8, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

            gridCustomers.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= gridCustomers.Rows.Count) return;
                if (gridCustomers.Rows[e.RowIndex].DataBoundItem is not Customer cust) return;

                string colName = gridCustomers.Columns[e.ColumnIndex].Name;
                if (colName == "colPayments")
                {
                    await CustomerPaymentHistoryModal.ShowAsync(_apiService, cust.CustomerId, cust.FullName);
                }
                else if (colName == "colEdit")
                {
                    ShowCustomerModal(cust);
                }
                else if (colName == "colDelete")
                {
                    string? reason = DialogHelper.ShowArchiveReasonPrompt("Customer", cust.FullName);
                    if (string.IsNullOrWhiteSpace(reason)) return;
                    var (success, error) = await _apiService.ArchiveCustomerWithDetailsAsync(cust.CustomerId, reason);
                    if (success)
                    {
                        DialogHelper.ShowSuccess("Customer archived and logged in the audit trail.");
                        await RefreshAllAsync();
                    }
                    else
                    {
                        DialogHelper.ShowError(error ?? "Failed to archive customer.");
                    }
                }
            };

            tlp.Controls.Add(gridCustomers, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private void ShowCustomerModal(Customer? existing)
        {
            bool isEdit = existing != null;
            using var modal = DialogHelper.CreateStandardModal(isEdit ? "Edit Customer Details" : "Register New Customer", 420, 370);

            var lblFirst = new Label { Text = "First Name *:", Location = new Point(20, 60), AutoSize = true };
            var txtFirst = new TextBox { Location = new Point(20, 82), Width = 380, Text = existing?.FirstName ?? "" };
            var lblMid = new Label { Text = "Middle Name:", Location = new Point(20, 115), AutoSize = true };
            var txtMid = new TextBox { Location = new Point(20, 137), Width = 380, Text = existing?.MiddleName ?? "" };
            var lblLast = new Label { Text = "Last Name *:", Location = new Point(20, 170), AutoSize = true };
            var txtLast = new TextBox { Location = new Point(20, 192), Width = 380, Text = existing?.LastName ?? "" };
            var lblEmail = new Label { Text = "Email Address *:", Location = new Point(20, 225), AutoSize = true };
            var txtEmail = new TextBox { Location = new Point(20, 247), Width = 380, Text = existing?.EmailAddress ?? "" };

            var btnSave = DialogHelper.CreatePrimaryButton(isEdit ? "Save Changes" : "Save Customer", 380, 40);
            btnSave.Location = new Point(20, 300);
            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtFirst.Text) || string.IsNullOrWhiteSpace(txtLast.Text) || string.IsNullOrWhiteSpace(txtEmail.Text))
                {
                    DialogHelper.ShowError("Please fill in all required fields.");
                    return;
                }
                if (!txtEmail.Text.Contains('@'))
                {
                    DialogHelper.ShowError("Please enter a valid email address.");
                    return;
                }

                btnSave.Enabled = false;
                var cust = new Customer
                {
                    CustomerId = existing?.CustomerId ?? 0,
                    FirstName = txtFirst.Text.Trim(),
                    MiddleName = txtMid.Text.Trim(),
                    LastName = txtLast.Text.Trim(),
                    EmailAddress = txtEmail.Text.Trim()
                };

                var (success, error) = isEdit
                    ? await _apiService.UpdateCustomerWithDetailsAsync(cust)
                    : await _apiService.AddCustomerWithDetailsAsync(cust);
                btnSave.Enabled = true;

                if (success)
                {
                    DialogHelper.ShowSuccess(isEdit ? "Customer details successfully updated." : "Customer successfully added.");
                    modal.DialogResult = DialogResult.OK;
                    await RefreshAllAsync();
                }
                else
                {
                    DialogHelper.ShowError(error ?? "Failed to save customer.");
                }
            };

            modal.Controls.AddRange(new Control[] { lblFirst, txtFirst, lblMid, txtMid, lblLast, txtLast, lblEmail, txtEmail, btnSave });
            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
        }

        private Panel CreateSupportView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            tlp.Controls.Add(new Label { Text = "Customer Support (Inquiries, Complaints & Feedback)", Font = new Font("Segoe UI", 20f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill, UseMnemonic = false }, 0, 0);

            var toolbar = new Panel { Dock = DockStyle.Fill };
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Log Customer Support", 210, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += async (_, _) => await ShowSupportModal(null);
            toolbar.Controls.Add(btnAdd);
            tlp.Controls.Add(toolbar, 0, 1);

            gridSupport = DialogHelper.CreateCenteredGrid();
            gridSupport.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerSupportId", HeaderText = "ID", FillWeight = 8 });
            gridSupport.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 22 });
            gridSupport.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 14 });
            gridSupport.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Message", FillWeight = 36 });
            gridSupport.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 12 });
            gridSupport.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 8 });

            gridSupport.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < gridSupport.Rows.Count && gridSupport.Columns[e.ColumnIndex].Name == "colEdit")
                {
                    if (gridSupport.Rows[e.RowIndex].DataBoundItem is CustomerSupport s &&
                        string.Equals(s.Status, "Resolved", StringComparison.OrdinalIgnoreCase))
                    {
                        e.Value = "Locked";
                        e.CellStyle!.ForeColor = Color.Gray;
                    }
                }
            };

            gridSupport.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= gridSupport.Rows.Count || gridSupport.Columns[e.ColumnIndex].Name != "colEdit") return;
                if (gridSupport.Rows[e.RowIndex].DataBoundItem is not CustomerSupport support) return;
                if (string.Equals(support.Status, "Resolved", StringComparison.OrdinalIgnoreCase))
                {
                    DialogHelper.ShowError("Resolved customer support records are read-only for Staff.");
                    return;
                }
                await ShowSupportModal(support);
            };

            tlp.Controls.Add(gridSupport, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private async Task ShowSupportModal(CustomerSupport? existing)
        {
            bool isEdit = existing != null;
            if (isEdit && string.Equals(existing!.Status, "Resolved", StringComparison.OrdinalIgnoreCase))
            {
                DialogHelper.ShowError("Resolved customer support records are read-only for Staff.");
                return;
            }

            var customers = await _apiService.GetCustomersAsync();
            if (customers.Count == 0 && !isEdit)
            {
                DialogHelper.ShowError("Please register a customer before logging customer support.");
                return;
            }

            using var modal = DialogHelper.CreateStandardModal(
                isEdit ? $"Edit Customer Support #{existing!.CustomerSupportId}" : "Log Customer Support",
                420,
                360);

            var lblCust = new Label { Text = "Customer *:", Location = new Point(20, 60), AutoSize = true };
            var cmbCust = new ComboBox
            {
                Location = new Point(20, 82),
                Width = 380,
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            var lblType = new Label { Text = "Support Type *:", Location = new Point(20, 118), AutoSize = true };
            var cmbType = new ComboBox
            {
                Location = new Point(20, 140),
                Width = 380,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbType.Items.AddRange(new object[] { "Inquiry", "Complaint", "Feedback" });

            var lblMsg = new Label { Text = "Description / Message *:", Location = new Point(20, 176), AutoSize = true };
            var txtMsg = new TextBox
            {
                Location = new Point(20, 198),
                Width = 380,
                Height = 75,
                Multiline = true,
                Text = existing?.Message ?? ""
            };

            var btnSave = DialogHelper.CreatePrimaryButton(isEdit ? "Save Changes" : "Submit", 380, 40);
            btnSave.Location = new Point(20, 288);

            modal.Controls.AddRange(new Control[] { lblCust, cmbCust, lblType, cmbType, lblMsg, txtMsg, btnSave });

            var customerNames = customers.Select(c => c.FullName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (isEdit && !string.IsNullOrWhiteSpace(existing!.CustomerName) &&
                !customerNames.Any(n => n.Equals(existing.CustomerName, StringComparison.OrdinalIgnoreCase)))
            {
                customerNames.Insert(0, existing.CustomerName);
            }

            foreach (var name in customerNames)
                cmbCust.Items.Add(name);

            if (cmbCust.Items.Count > 0)
            {
                int custIdx = isEdit
                    ? customerNames.FindIndex(n => n.Equals(existing!.CustomerName, StringComparison.OrdinalIgnoreCase))
                    : 0;
                cmbCust.SelectedIndex = custIdx >= 0 && custIdx < cmbCust.Items.Count ? custIdx : 0;
            }

            if (cmbType.Items.Count > 0)
            {
                int typeIdx = isEdit ? cmbType.Items.IndexOf(existing!.Type) : 0;
                cmbType.SelectedIndex = typeIdx >= 0 && typeIdx < cmbType.Items.Count ? typeIdx : 0;
            }

            btnSave.Click += async (_, _) =>
            {
                string selectedCustomerName = cmbCust.SelectedItem?.ToString() ?? existing?.CustomerName ?? string.Empty;
                if (string.IsNullOrWhiteSpace(selectedCustomerName) || string.IsNullOrWhiteSpace(txtMsg.Text))
                {
                    DialogHelper.ShowError("Please fill in all required fields.");
                    return;
                }

                btnSave.Enabled = false;
                var support = new CustomerSupport
                {
                    CustomerSupportId = existing?.CustomerSupportId ?? 0,
                    CustomerName = selectedCustomerName,
                    Type = cmbType.SelectedItem?.ToString() ?? "Inquiry",
                    Message = txtMsg.Text.Trim(),
                    Status = existing?.Status ?? "Pending"
                };

                var (success, error) = isEdit
                    ? await _apiService.UpdateSupportWithDetailsAsync(support)
                    : await _apiService.AddSupportWithDetailsAsync(support);
                btnSave.Enabled = true;

                if (success)
                {
                    DialogHelper.ShowSuccess(isEdit
                        ? "Customer support record updated and logged."
                        : "Customer support record successfully added.");
                    modal.DialogResult = DialogResult.OK;
                    await RefreshAllAsync();
                }
                else
                {
                    DialogHelper.ShowError(error ?? "Failed to save customer support record.");
                }
            };

            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
        }
    }
}