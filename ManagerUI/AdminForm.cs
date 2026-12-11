using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI;

namespace ManagerUI
{
    public partial class AdminForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;
        private readonly string _tenant;
        private Panel? pnlMainContent, pnlCustomers, pnlPurchases, pnlPayments, pnlPromotions, pnlBranches, pnlRooms, pnlAccounts, pnlReports, pnlAudit;
        private PaymentsViewControl? _paymentsControl;
        private DataGridView? gridCustomers, gridPurchases, gridPromotions, gridBranches, gridRooms, gridAccounts, gridAudit;
        private TextBox? txtAdminReport;
        private ComboBox? cmbAdminReportType;

        private readonly Color bgColor = Color.FromArgb(245, 247, 250);
        private readonly Color sidebarColor = Color.FromArgb(92, 58, 33);
        private readonly Color primaryColor = Color.FromArgb(245, 158, 11);
        private readonly Color textColor = Color.FromArgb(30, 41, 59);
        private readonly Color sidebarTextColor = Color.FromArgb(245, 235, 225);

        public AdminForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            _tenant = apiService.TenantCode;
            SetupUI();
            _ = LoadAllAsync();
        }

        public AdminForm(string username, string tenantCode = "TenantA")
        {
            _user = username;
            _tenant = tenantCode;
            _apiService = new ApiService(_tenant, _user, "Admin");
            SetupUI();
            _ = LoadAllAsync();
        }

        private async Task LoadAllAsync()
        {
            if (gridCustomers != null) gridCustomers.DataSource = await _apiService.GetCustomersAsync();
            if (gridPurchases != null) gridPurchases.DataSource = await _apiService.GetPurchasesAsync();
            if (_paymentsControl != null) await _paymentsControl.ReloadAsync();
            if (gridPromotions != null) gridPromotions.DataSource = await _apiService.GetSegmentPromotionsAsync();
            if (gridBranches != null) gridBranches.DataSource = await _apiService.GetBranchesAsync();
            if (gridRooms != null) gridRooms.DataSource = await _apiService.GetRoomsAsync();
            if (gridAccounts != null) gridAccounts.DataSource = await _apiService.GetAccountsAsync();
            if (gridAudit != null)
            {
                var dash = await _apiService.GetComprehensiveBiDashboardAsync();
                gridAudit.DataSource = dash.SupportRecords;
            }
        }

        private void SetupUI()
        {
            Text = $"Kopi & Co - Admin Portal ({_user} | {_tenant})";
            Size = new Size(1280, 820);
            BackColor = bgColor;
            Font = new Font("Segoe UI", 10f);
            StartPosition = FormStartPosition.CenterScreen;

            var pnlSidebar = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = sidebarColor };
            Controls.Add(pnlSidebar);
            pnlSidebar.Controls.Add(new Label { Text = "Kopi & Co", Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.White, Location = new Point(25, 22), AutoSize = true });
            pnlSidebar.Controls.Add(new Label { Text = $"ADMIN • {_tenant.ToUpper()}", Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = primaryColor, Location = new Point(27, 56), AutoSize = true });

            AddSidebarButton(pnlSidebar, "👥  Customer Records", 100, async (_, _) => { ShowPanel(pnlCustomers); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "🛒  Customer Purchases", 148, async (_, _) => { ShowPanel(pnlPurchases); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "💳  Payments", 196, async (_, _) => { ShowPanel(pnlPayments); if (_paymentsControl != null) await _paymentsControl.ReloadAsync(); });
            AddSidebarButton(pnlSidebar, "🏷️  Promotions & Rewards", 244, async (_, _) => { ShowPanel(pnlPromotions); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "🏢  Branch Management", 292, async (_, _) => { ShowPanel(pnlBranches); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "🚪  Function Rooms", 340, async (_, _) => { ShowPanel(pnlRooms); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "👤  Manage Accounts", 388, async (_, _) => { ShowPanel(pnlAccounts); await LoadAllAsync(); });
            AddSidebarButton(pnlSidebar, "📈  Reports Center", 436, async (_, _) =>
            {
                ShowPanel(pnlReports);
                if (txtAdminReport != null)
                {
                    var rep = await _apiService.GetStructuredReportAsync(cmbAdminReportType?.Text ?? "Purchase and Sales Report");
                    txtAdminReport.Text = rep.SummaryText;
                }
            });
            AddSidebarButton(pnlSidebar, "📋  Audit Logs", 484, async (_, _) => { ShowPanel(pnlAudit); await LoadAllAsync(); });

            var btnLogout = new Button { Text = "🚪 Logout", Dock = DockStyle.Bottom, Height = 48, FlatStyle = FlatStyle.Flat, BackColor = sidebarColor, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(30, 0, 0, 0) };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.Click += (_, _) => Close();
            pnlSidebar.Controls.Add(btnLogout);

            pnlMainContent = new Panel { Dock = DockStyle.Fill };
            Controls.Add(pnlMainContent);
            pnlMainContent.BringToFront();

            pnlCustomers = CreateCustomersView();
            pnlPurchases = CreatePurchasesView();
            pnlPayments = CreatePaymentsView();
            pnlPromotions = CreatePromotionsView();
            pnlBranches = CreateBranchesView();
            pnlRooms = CreateRoomsView();
            pnlAccounts = CreateAccountsView();
            pnlReports = CreateReportsView();
            pnlAudit = CreateAuditView();

            pnlMainContent.Controls.AddRange(new Control[] { pnlCustomers, pnlPurchases, pnlPayments, pnlPromotions, pnlBranches, pnlRooms, pnlAccounts, pnlReports, pnlAudit });
            ShowPanel(pnlCustomers);
        }

        private void AddSidebarButton(Panel parent, string text, int yPos, EventHandler clickEvent)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(0, yPos),
                Size = new Size(250, 44),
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
            foreach (var p in new[] { pnlCustomers, pnlPurchases, pnlPayments, pnlPromotions, pnlBranches, pnlRooms, pnlAccounts, pnlReports, pnlAudit })
                if (p != null) p.Visible = false;
            if (target != null) target.Visible = true;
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
            var tlp = CreatePageLayout("Customer Records", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Register Customer", 190, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowCustomerModal(null);
            toolbar.Controls.Add(btnAdd);

            gridCustomers = CreateClassicGrid();
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerId", HeaderText = "ID", FillWeight = 7 });
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Full Name", FillWeight = 26 });
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EmailAddress", HeaderText = "Email", FillWeight = 26 });
            gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "LoyaltyPoints", HeaderText = "Loyalty Pts", FillWeight = 12 });
            gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colPayments", HeaderText = "Payments", Text = "💳 History", UseColumnTextForButtonValue = true, FillWeight = 13 });
            gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 8 });
            gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colArchive", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 8, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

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
                else if (colName == "colArchive")
                {
                    string? reason = DialogHelper.ShowArchiveReasonPrompt("Customer", cust.FullName);
                    if (string.IsNullOrWhiteSpace(reason)) return;
                    var (success, error) = await _apiService.ArchiveCustomerWithDetailsAsync(cust.CustomerId, reason);
                    if (success)
                    {
                        DialogHelper.ShowSuccess("Customer archived successfully.");
                        await LoadAllAsync();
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
                    await LoadAllAsync();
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

        private Panel CreatePurchasesView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Customer Purchases", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Record New Purchase", 200, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += async (_, _) =>
            {
                if (await PurchaseEntryModal.ShowAsync(_apiService, null))
                    await LoadAllAsync();
            };
            toolbar.Controls.Add(btnAdd);

            gridPurchases = CreateClassicGrid();
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseId", HeaderText = "ID", FillWeight = 7 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TransactionId", HeaderText = "Transaction ID", FillWeight = 17 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 18 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentMethod", HeaderText = "Payment", FillWeight = 10 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ItemsSummary", HeaderText = "Items Ordered", FillWeight = 22 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalAmount", HeaderText = "Total", FillWeight = 10, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseDate", HeaderText = "Date & Time", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Format = "g" } });
            gridPurchases.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 6 });
            gridPurchases.Columns.Add(new DataGridViewButtonColumn { Name = "colArchive", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 6, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

            gridPurchases.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= gridPurchases.Rows.Count) return;
                if (gridPurchases.Rows[e.RowIndex].DataBoundItem is not PurchaseDto purchase) return;
                string colName = gridPurchases.Columns[e.ColumnIndex].Name;
                if (colName == "colEdit")
                {
                    if (await PurchaseEntryModal.ShowAsync(_apiService, purchase))
                        await LoadAllAsync();
                }
                else if (colName == "colArchive")
                {
                    string? reason = DialogHelper.ShowArchiveReasonPrompt("Purchase", $"Purchase #{purchase.PurchaseId}");
                    if (string.IsNullOrWhiteSpace(reason)) return;
                    if (await _apiService.ArchivePurchaseAsync(purchase.PurchaseId, reason))
                    {
                        DialogHelper.ShowSuccess("Purchase archived successfully.");
                        await LoadAllAsync();
                    }
                    else
                    {
                        DialogHelper.ShowError("Failed to archive purchase.");
                    }
                }
            };

            tlp.Controls.Add(gridPurchases, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private Panel CreatePromotionsView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Promotions & Rewards", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add Promotion", 180, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddPromotionModal();
            toolbar.Controls.Add(btnAdd);

            gridPromotions = CreateClassicGrid();
            gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PromoName", HeaderText = "Promotion Name", FillWeight = 30 });
            gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TargetSegment", HeaderText = "Segment", FillWeight = 16 });
            gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DiscountDisplay", HeaderText = "Discount", FillWeight = 20 });
            gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ComputedStatus", HeaderText = "Status", FillWeight = 14 });
            gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TargetedCustomerCount", HeaderText = "Targeted", FillWeight = 10 });
            gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ConversionRatePercent", HeaderText = "Conv %", FillWeight = 10 });

            tlp.Controls.Add(gridPromotions, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private void ShowAddPromotionModal()
        {
            using var modal = DialogHelper.CreateStandardModal("Add New Promotion", 400, 340);
            var lblName = new Label { Text = "Promotion Name:", Location = new Point(20, 60), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 82), Width = 360 };
            var lblSeg = new Label { Text = "Target Segment:", Location = new Point(20, 118), AutoSize = true };
            var cmbSeg = new ComboBox { Location = new Point(20, 140), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSeg.Items.AddRange(new object[] { "All", "VIP", "Frequent", "Inactive", "New" });
            cmbSeg.SelectedIndex = 0;
            var lblDisc = new Label { Text = "Discount Label (e.g., 20% OFF):", Location = new Point(20, 176), AutoSize = true };
            var txtDisc = new TextBox { Location = new Point(20, 198), Width = 360 };
            var btnSave = DialogHelper.CreatePrimaryButton("Save Promotion", 360, 40);
            btnSave.Location = new Point(20, 250);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtDisc.Text))
                {
                    DialogHelper.ShowError("Promotion name and discount label are required.");
                    return;
                }
                btnSave.Enabled = false;
                try
                {
                    await _apiService.CreateSegmentPromotionAsync(new SegmentPromotionRequestDto
                    {
                        PromoName = txtName.Text.Trim(),
                        Description = txtName.Text.Trim(),
                        DiscountDisplay = txtDisc.Text.Trim(),
                        DiscountPercent = 0,
                        TargetSegment = cmbSeg.Text,
                        StartDate = DateTime.Today,
                        EndDate = DateTime.Today.AddDays(30),
                        IsActive = true
                    });
                    DialogHelper.ShowSuccess("Promotion created.");
                    modal.DialogResult = DialogResult.OK;
                    await LoadAllAsync();
                }
                catch (Exception ex)
                {
                    DialogHelper.ShowError(ex.Message);
                }
                finally
                {
                    btnSave.Enabled = true;
                }
            };

            modal.Controls.AddRange(new Control[] { lblName, txtName, lblSeg, cmbSeg, lblDisc, txtDisc, btnSave });
            modal.ShowDialog();
        }

        private Panel CreateBranchesView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Branch / Tenant Management", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add Branch", 180, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddBranchModal();
            toolbar.Controls.Add(btnAdd);

            gridBranches = CreateClassicGrid();
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyCode", HeaderText = "Tenant Code", FillWeight = 25 });
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyName", HeaderText = "Branch Name", FillWeight = 55 });
            gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 20 });

            tlp.Controls.Add(gridBranches, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private void ShowAddBranchModal()
        {
            using var modal = DialogHelper.CreateStandardModal("Register Branch", 400, 290);
            var lblCode = new Label { Text = "Branch / Tenant Code:", Location = new Point(20, 60), AutoSize = true };
            var txtCode = new TextBox { Location = new Point(20, 82), Width = 360 };
            var lblName = new Label { Text = "Branch Name:", Location = new Point(20, 120), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 142), Width = 360 };
            var btnSave = DialogHelper.CreatePrimaryButton("Save Branch", 360, 40);
            btnSave.Location = new Point(20, 195);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtCode.Text) || string.IsNullOrWhiteSpace(txtName.Text))
                {
                    DialogHelper.ShowError("Branch code and name are required.");
                    return;
                }
                if (await _apiService.SaveBranchAsync(new Company { CompanyCode = txtCode.Text.Trim(), CompanyName = txtName.Text.Trim(), IsActive = true }))
                {
                    DialogHelper.ShowSuccess("Branch saved to Master Database.");
                    modal.DialogResult = DialogResult.OK;
                    await LoadAllAsync();
                }
            };

            modal.Controls.AddRange(new Control[] { lblCode, txtCode, lblName, txtName, btnSave });
            modal.ShowDialog();
        }

        private Panel CreateRoomsView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Function Room Management", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add Function Room", 190, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddRoomModal();
            toolbar.Controls.Add(btnAdd);

            gridRooms = CreateClassicGrid();
            gridRooms.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RoomName", HeaderText = "Room Name", FillWeight = 45 });
            gridRooms.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Capacity", HeaderText = "Capacity (Pax)", FillWeight = 25 });
            gridRooms.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 30 });

            tlp.Controls.Add(gridRooms, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private void ShowAddRoomModal()
        {
            using var modal = DialogHelper.CreateStandardModal("Add Function Room", 400, 290);
            var lblName = new Label { Text = "Room Name:", Location = new Point(20, 60), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 82), Width = 360 };
            var lblCap = new Label { Text = "Capacity:", Location = new Point(20, 120), AutoSize = true };
            var numCap = new NumericUpDown { Location = new Point(20, 142), Width = 360, Minimum = 2, Maximum = 200, Value = 10 };
            var btnSave = DialogHelper.CreatePrimaryButton("Save Room", 360, 40);
            btnSave.Location = new Point(20, 195);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text)) { DialogHelper.ShowError("Room name required."); return; }
                if (await _apiService.SaveRoomAsync(new FunctionRoom { RoomName = txtName.Text.Trim(), Capacity = (int)numCap.Value, Status = "Available" }))
                {
                    DialogHelper.ShowSuccess("Function room saved.");
                    modal.DialogResult = DialogResult.OK;
                    await LoadAllAsync();
                }
            };

            modal.Controls.AddRange(new Control[] { lblName, txtName, lblCap, numCap, btnSave });
            modal.ShowDialog();
        }

        private Panel CreateAccountsView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Manage User Accounts", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add Account", 180, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddAccountModal();
            toolbar.Controls.Add(btnAdd);

            gridAccounts = CreateClassicGrid();
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Username", HeaderText = "Username", FillWeight = 28 });
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Full Name", FillWeight = 32 });
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Role", HeaderText = "Role", FillWeight = 20 });
            gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenantCode", HeaderText = "Tenant", FillWeight = 20 });

            tlp.Controls.Add(gridAccounts, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private void ShowAddAccountModal()
        {
            using var modal = DialogHelper.CreateStandardModal("Create User Account", 400, 340);
            var lblUser = new Label { Text = "Username:", Location = new Point(20, 60), AutoSize = true };
            var txtUser = new TextBox { Location = new Point(20, 82), Width = 360 };
            var lblFull = new Label { Text = "Full Name:", Location = new Point(20, 118), AutoSize = true };
            var txtFull = new TextBox { Location = new Point(20, 140), Width = 360 };
            var lblRole = new Label { Text = "Role:", Location = new Point(20, 176), AutoSize = true };
            var cmbRole = new ComboBox { Location = new Point(20, 198), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbRole.Items.AddRange(new object[] { "Staff", "Manager", "Admin" });
            var btnSave = DialogHelper.CreatePrimaryButton("Create Account", 360, 40);
            btnSave.Location = new Point(20, 250);
            modal.Controls.AddRange(new Control[] { lblUser, txtUser, lblFull, txtFull, lblRole, cmbRole, btnSave });
            if (cmbRole.Items.Count > 0) cmbRole.SelectedIndex = 0;

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtUser.Text)) { DialogHelper.ShowError("Username is required."); return; }
                if (await _apiService.SaveAccountAsync(new AppUser { Username = txtUser.Text.Trim(), FullName = txtFull.Text.Trim(), Role = cmbRole.Text, TenantCode = _tenant, IsActive = true }))
                {
                    DialogHelper.ShowSuccess("Account created.");
                    modal.DialogResult = DialogResult.OK;
                    await LoadAllAsync();
                }
            };
            modal.ShowDialog();
        }

        private Panel CreateReportsView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Administrative CRM Reports", out var toolbar);
            cmbAdminReportType = new ComboBox { Location = new Point(0, 6), Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbAdminReportType.Items.AddRange(new object[]
            {
                "Purchase and Sales Report",
                "Customer Activity Report",
                "Product Preference Report",
                "Customer Retention Report",
                "Customer Support Report",
                "Promotions & Campaigns Report"
            });
            cmbAdminReportType.SelectedIndex = 0;
            cmbAdminReportType.SelectedIndexChanged += async (_, _) =>
            {
                if (txtAdminReport != null)
                {
                    var rep = await _apiService.GetStructuredReportAsync(cmbAdminReportType.Text);
                    txtAdminReport.Text = rep.SummaryText;
                }
            };
            toolbar.Controls.Add(cmbAdminReportType);

            txtAdminReport = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, Font = new Font("Consolas", 10.5f), BackColor = Color.White, ScrollBars = ScrollBars.Vertical };
            tlp.Controls.Add(txtAdminReport, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private Panel CreateAuditView()
        {
            var pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = CreatePageLayout("Branch Support & Activity Logs", out _);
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