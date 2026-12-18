using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Manager
{
    public class ManagerRetentionViewControl : UserControl
    {
        private readonly ApiService _apiService;
        private readonly Button _btnTabLoyal;
        private readonly Button _btnTabInactive;
        private readonly Button _btnRewardAudit;
        private readonly Button _btnBulkAction;

        private readonly Label _lblUpperTitle;
        private readonly Label _lblCustomerEmpty;
        private readonly Label _lblCatalogEmpty;
        private readonly Label _lblStatusInfo;

        private readonly DataGridView _gridCustomers;
        private readonly DataGridView _gridCatalog;

        private readonly TextBox _txtSearchCustomers;
        private readonly CheckBox _chkOnlyEligible;
        private readonly ComboBox _cmbCatalogStatusFilter;

        private bool _showingLoyalPage = true;
        private List<CustomerSimpleDto> _customers = new();
        private List<RetentionCatalogItemDto> _catalog = new();

        private readonly Color _activeTabColor = Color.FromArgb(245, 158, 11);
        private readonly Color _inactiveTabColor = Color.FromArgb(92, 58, 33);

        public ManagerRetentionViewControl(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Customer Retention", out var toolbar);

            _btnTabLoyal = new Button
            {
                Text = "Frequent / High-Value",
                Width = 185,
                Height = 38,
                Dock = DockStyle.Left,
                FlatStyle = FlatStyle.Flat,
                BackColor = _activeTabColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnTabLoyal.FlatAppearance.BorderSize = 0;
            _btnTabLoyal.Click += (_, _) => SwitchCustomerSegmentPage(showLoyal: true);

            var spLeft1 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };

            _btnTabInactive = new Button
            {
                Text = "💤 Inactive (30+ Days)",
                Width = 185,
                Height = 38,
                Dock = DockStyle.Left,
                FlatStyle = FlatStyle.Flat,
                BackColor = _inactiveTabColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnTabInactive.FlatAppearance.BorderSize = 0;
            _btnTabInactive.Click += (_, _) => SwitchCustomerSegmentPage(showLoyal: false);

            var spLeft2 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };

            _btnRewardAudit = new Button
            {
                Text = "📋 Reward Audit",
                Width = 150,
                Height = 38,
                Dock = DockStyle.Left,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnRewardAudit.FlatAppearance.BorderSize = 0;
            _btnRewardAudit.Click += async (_, _) => await ShowRewardAuditModalAsync();

            _btnBulkAction = DialogHelper.CreatePrimaryButton("🎁 Send Reward to All Loyal", 225, 38);
            _btnBulkAction.Dock = DockStyle.Right;
            _btnBulkAction.UseMnemonic = false;
            _btnBulkAction.Click += async (_, _) => await ShowSendRewardModalAsync(preselectedCustomer: null);

            _lblStatusInfo = new Label
            {
                Text = string.Empty,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = DialogHelper.TextMuted,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 12, 0),
                UseMnemonic = false
            };

            toolbar.Controls.Add(_lblStatusInfo);
            _btnBulkAction.Visible = false;
            _btnRewardAudit.Visible = false;
            toolbar.Controls.Add(spLeft2);
            toolbar.Controls.Add(_btnTabInactive);
            toolbar.Controls.Add(spLeft1);
            toolbar.Controls.Add(_btnTabLoyal);

            var balancedLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            balancedLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            balancedLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            balancedLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            // ==================== UPPER SECTION: CUSTOMERS ====================
            var pnlUpper = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 6) };

            var pnlFilters = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = DialogHelper.BgColor, Padding = new Padding(0, 2, 0, 4) };
            _txtSearchCustomers = new TextBox
            {
                Width = 240,
                Dock = DockStyle.Left,
                Font = new Font("Segoe UI", 9.5f),
                PlaceholderText = "🔍 Search customer name or email..."
            };
            _txtSearchCustomers.TextChanged += (_, _) => BindCustomerPage();

            _chkOnlyEligible = new CheckBox
            {
                Text = "Show Only Segment Eligible",
                Dock = DockStyle.Left,
                AutoSize = true,
                Checked = true,
                Padding = new Padding(12, 4, 0, 0),
                Font = new Font("Segoe UI", 9f),
                ForeColor = DialogHelper.TextColor
            };
            _chkOnlyEligible.CheckedChanged += (_, _) => BindCustomerPage();

            pnlFilters.Controls.Add(_chkOnlyEligible);
            pnlFilters.Controls.Add(_txtSearchCustomers);

            _lblUpperTitle = new Label
            {
                Text = "Frequent / High-Value Customers",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor,
                Dock = DockStyle.Top,
                Height = 28,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            var pnlCustGridHost = new Panel { Dock = DockStyle.Fill };

            _gridCustomers = DialogHelper.CreateCenteredGrid();
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Customer Name", FillWeight = 28 });
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "VisitCount", HeaderText = "Purchases", FillWeight = 12 });
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalSpent", HeaderText = "Total Spent", FillWeight = 16, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SegmentTag", HeaderText = "Segment", FillWeight = 16 });
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "LastActivityDisplay", HeaderText = "Last Purchase", FillWeight = 18 });

            _lblCustomerEmpty = new Label
            {
                Text = "No matching customers found in this segment.",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10f, FontStyle.Italic),
                ForeColor = DialogHelper.TextMuted,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false,
                UseMnemonic = false
            };

            pnlCustGridHost.Controls.Add(_gridCustomers);
            pnlCustGridHost.Controls.Add(_lblCustomerEmpty);

            pnlUpper.Controls.Add(pnlCustGridHost);
            pnlUpper.Controls.Add(pnlFilters);
            pnlUpper.Controls.Add(_lblUpperTitle);

            // ==================== LOWER SECTION: EXISTING PROMOTIONS & REWARDS ====================
            var pnlLower = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            var pnlLowerHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(0, 2, 0, 6),
                BackColor = DialogHelper.BgColor
            };

            var lblPromoHeader = new Label
            {
                Text = "Targeted Promotions",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 4, 12, 0),
                UseMnemonic = false
            };

            _cmbCatalogStatusFilter = new ComboBox
            {
                Dock = DockStyle.Left,
                Width = 145,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f)
            };
            _cmbCatalogStatusFilter.Items.AddRange(new object[] { "All Statuses", "Active", "Inactive", "Scheduled", "Expired" });
            _cmbCatalogStatusFilter.SelectedIndex = 0;
            _cmbCatalogStatusFilter.SelectedIndexChanged += (_, _) => BindCatalogGrid();

            var btnAddPromo = DialogHelper.CreatePrimaryButton("+ Add Promotion", 145, 34);
            btnAddPromo.Dock = DockStyle.Right;
            btnAddPromo.UseMnemonic = false;
            btnAddPromo.Click += async (_, _) => await ShowSavePromotionModalAsync(existingItem: null);

            var spAddButtons = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };

            var btnAddReward = DialogHelper.CreateSecondaryButton("+ Add Reward", 130, 34);
            btnAddReward.Dock = DockStyle.Right;
            btnAddReward.UseMnemonic = false;
            btnAddReward.Click += async (_, _) => await ShowSaveLoyaltyRewardModalAsync(existingItem: null);

            pnlLowerHeader.Controls.Add(_cmbCatalogStatusFilter);
            pnlLowerHeader.Controls.Add(lblPromoHeader);
            btnAddReward.Visible = false;
            pnlLowerHeader.Controls.Add(spAddButtons);
            pnlLowerHeader.Controls.Add(btnAddPromo);

            var pnlCatalogGridHost = new Panel { Dock = DockStyle.Fill };

            _gridCatalog = DialogHelper.CreateCenteredGrid();
            _gridCatalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TypeLabel", HeaderText = "Type", FillWeight = 12 });
            _gridCatalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Name", HeaderText = "Promotion", FillWeight = 22 });
            _gridCatalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "OfferDisplay", HeaderText = "Offer / Value", FillWeight = 18 });
            _gridCatalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TargetSegment", HeaderText = "Segment", FillWeight = 12 });
            _gridCatalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ValidityDisplay", HeaderText = "Validity", FillWeight = 16 });
            _gridCatalog.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCatalogStatus", DataPropertyName = "ComputedStatus", HeaderText = "Status", FillWeight = 10 });
            _gridCatalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IssuedCount", HeaderText = "Issued", FillWeight = 7 });
            _gridCatalog.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colEditCatalog",
                HeaderText = "Edit",
                Text = "✏️ Edit",
                UseColumnTextForButtonValue = true,
                FillWeight = 9
            });

            _gridCatalog.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && _gridCatalog.Columns[e.ColumnIndex].Name == "colCatalogStatus")
                {
                    string status = e.Value?.ToString() ?? string.Empty;
                    e.CellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                    if (status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(21, 128, 61);
                        e.CellStyle.BackColor = Color.FromArgb(220, 252, 231);
                    }
                    else if (status.Equals("Expired", StringComparison.OrdinalIgnoreCase))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(185, 28, 28);
                        e.CellStyle.BackColor = Color.FromArgb(254, 226, 226);
                    }
                    else if (status.Equals("Scheduled", StringComparison.OrdinalIgnoreCase))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(29, 78, 216);
                        e.CellStyle.BackColor = Color.FromArgb(219, 234, 254);
                    }
                    else
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(71, 85, 105);
                        e.CellStyle.BackColor = Color.FromArgb(241, 245, 249);
                    }
                }
            };

            _gridCatalog.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0 &&
                    _gridCatalog.Columns[e.ColumnIndex].Name == "colEditCatalog" &&
                    _gridCatalog.Rows[e.RowIndex].DataBoundItem is RetentionCatalogItemDto item)
                {
                    if (item.SourceType.Equals("LoyaltyReward", StringComparison.OrdinalIgnoreCase))
                        await ShowSaveLoyaltyRewardModalAsync(item);
                    else
                        await ShowSavePromotionModalAsync(item);
                }
            };

            _lblCatalogEmpty = new Label
            {
                Text = "No promotions or loyalty rewards match the selected status filter.",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10f, FontStyle.Italic),
                ForeColor = DialogHelper.TextMuted,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false,
                UseMnemonic = false
            };

            pnlCatalogGridHost.Controls.Add(_gridCatalog);
            pnlCatalogGridHost.Controls.Add(_lblCatalogEmpty);

            pnlLower.Controls.Add(pnlCatalogGridHost);
            pnlLower.Controls.Add(pnlLowerHeader);

            balancedLayout.Controls.Add(pnlUpper, 0, 0);
            balancedLayout.Controls.Add(pnlLower, 0, 1);

            tlp.Controls.Add(balancedLayout, 0, 2);
            Controls.Add(tlp);
        }

        public void SelectSegmentTab(int tabIndex)
        {
            SwitchCustomerSegmentPage(showLoyal: tabIndex == 0);
        }

        public async Task ReloadAsync()
        {
            _lblStatusInfo.ForeColor = DialogHelper.TextMuted;
            _lblStatusInfo.Text = "Loading customer retention data...";
            try
            {
                var customersTask = _apiService.GetCustomersListAsync();
                var catalogTask = _apiService.GetRetentionCatalogAsync();
                await Task.WhenAll(customersTask, catalogTask);

                _customers = await customersTask;
                _catalog = await catalogTask;

                BindCustomerPage();
                BindCatalogGrid();

                int activeCount = _catalog.Count(x => x.IsUsable);
                _lblStatusInfo.ForeColor = DialogHelper.SuccessColor;
                _lblStatusInfo.Text = $"{activeCount} active promotion(s) • {_customers.Count} customer(s)";
            }
            catch (Exception ex)
            {
                _lblStatusInfo.ForeColor = DialogHelper.DangerColor;
                _lblStatusInfo.Text = "Failed to load retention data";
                DialogHelper.ShowError($"Unable to load loyalty and retention data: {ex.Message}");
            }
        }

        private void SwitchCustomerSegmentPage(bool showLoyal)
        {
            _showingLoyalPage = showLoyal;
            _btnTabLoyal.BackColor = showLoyal ? _activeTabColor : _inactiveTabColor;
            _btnTabInactive.BackColor = showLoyal ? _inactiveTabColor : _activeTabColor;

            _lblUpperTitle.Text = showLoyal
                ? "Frequent / High-Value Customers"
                : "Inactive Customers (No purchase in 30+ days)";

            _btnBulkAction.Text = showLoyal
                ? "🎁 Send Reward to All Loyal"
                : "🎁 Send Reward to All Inactive";

            BindCustomerPage();
        }

        private void BindCustomerPage()
        {
            IEnumerable<CustomerSimpleDto> filtered = _customers;

            if (_chkOnlyEligible.Checked)
                filtered = _showingLoyalPage
                    ? filtered.Where(c => c.IsLoyalVip)
                    : filtered.Where(c => c.IsInactive || c.SegmentTag.Equals("At-Risk", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(_txtSearchCustomers.Text))
            {
                string q = _txtSearchCustomers.Text.Trim();
                filtered = filtered.Where(c =>
                    c.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    c.Email.Contains(q, StringComparison.OrdinalIgnoreCase));
            }

            var rows = filtered
                .OrderByDescending(c => _showingLoyalPage ? c.TotalSpent : c.DaysSinceLastPurchase)
                .ThenBy(c => c.FullName)
                .ToList();

            _gridCustomers.DataSource = null;
            _gridCustomers.DataSource = rows;

            bool hasRows = rows.Count > 0;
            _gridCustomers.Visible = hasRows;
            _lblCustomerEmpty.Visible = !hasRows;
            if (!hasRows) _lblCustomerEmpty.BringToFront();
        }

        private void BindCatalogGrid()
        {
            string selectedStatus = _cmbCatalogStatusFilter.SelectedItem?.ToString() ?? "All Statuses";
            IEnumerable<RetentionCatalogItemDto> filtered = _catalog;

            if (!selectedStatus.Equals("All Statuses", StringComparison.OrdinalIgnoreCase))
                filtered = filtered.Where(x => x.ComputedStatus.Equals(selectedStatus, StringComparison.OrdinalIgnoreCase));

            var rows = filtered.ToList();

            _gridCatalog.DataSource = null;
            _gridCatalog.DataSource = rows;

            bool hasRows = rows.Count > 0;
            _gridCatalog.Visible = hasRows;
            _lblCatalogEmpty.Visible = !hasRows;
            if (!hasRows) _lblCatalogEmpty.BringToFront();
        }

        // ============================================================
        // A. SIMPLIFIED SEND REWARD POPUP (Choose Reward + Reason ONLY)
        // ============================================================

        private async Task ShowSendRewardModalAsync(CustomerSimpleDto? preselectedCustomer)
        {
            var targets = preselectedCustomer != null
                ? new List<CustomerSimpleDto> { preselectedCustomer }
                : _customers.Where(c => _showingLoyalPage
                ? (c.IsLoyalVip || c.SegmentTag.Equals("Frequent", StringComparison.OrdinalIgnoreCase))
                : (c.IsInactive || c.SegmentTag.Equals("At-Risk", StringComparison.OrdinalIgnoreCase))).ToList();

            if (targets.Count == 0)
            {
                DialogHelper.ShowError("No eligible customers found in this segment.");
                return;
            }

            // Refresh catalog to guarantee only currently active & usable database rewards/promotions appear
            try
            {
                _catalog = (await _apiService.GetRetentionCatalogAsync())
                    .Where(x => x.SourceType.Equals("Promotion", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                BindCatalogGrid();
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError($"Unable to load active rewards: {ex.Message}");
                return;
            }

            var usableRewards = _catalog
                .Where(x => x.IsUsable && x.ComputedStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.TypeLabel)
                .ThenBy(x => x.Name)
                .ToList();

            if (usableRewards.Count == 0)
            {
                DialogHelper.ShowError(
                    "There are no active rewards or promotions available to issue.\n" +
                    "Inactive, scheduled, and expired rewards cannot be sent.");
                return;
            }

            using var modal = DialogHelper.CreateStandardModal("Send Reward", 460, 320);

            var lblRecipient = new Label
            {
                Text = targets.Count == 1
                    ? $"Recipient: {targets[0].FullName}"
                    : $"Recipients: {targets.Count} {(_showingLoyalPage ? "Frequent / High-Value" : "At-Risk / Inactive")} customer(s)",
                Location = new Point(20, 56),
                Size = new Size(420, 22),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = DialogHelper.HeaderColor,
                UseMnemonic = false
            };

            var lblChooseReward = new Label
            {
                Text = "Choose Reward:",
                Location = new Point(20, 88),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor
            };

            var cmbReward = new ComboBox
            {
                Location = new Point(20, 110),
                Width = 420,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                DisplayMember = nameof(RetentionCatalogItemDto.DropdownDisplay),
                DataSource = usableRewards
            };

            var lblReason = new Label
            {
                Text = "Reason (Required):",
                Location = new Point(20, 148),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor
            };

            var txtReason = new TextBox
            {
                Location = new Point(20, 170),
                Size = new Size(420, 72),
                Multiline = true,
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Explain why this reward is being issued..."
            };

            var btnCancel = DialogHelper.CreateSecondaryButton("Cancel", 110, 38);
            btnCancel.Location = new Point(20, 256);
            btnCancel.Click += (_, _) => modal.DialogResult = DialogResult.Cancel;

            var btnSend = DialogHelper.CreatePrimaryButton("Send Reward", 298, 38);
            btnSend.Location = new Point(142, 256);
            btnSend.UseMnemonic = false;

            btnSend.Click += async (_, _) =>
            {
                if (cmbReward.SelectedItem is not RetentionCatalogItemDto selectedReward || !selectedReward.IsUsable)
                {
                    DialogHelper.ShowError("Please choose an active reward or promotion.");
                    return;
                }

                string reason = txtReason.Text.Trim();
                if (string.IsNullOrWhiteSpace(reason))
                {
                    DialogHelper.ShowError("Reason is required before sending a reward.");
                    txtReason.Focus();
                    return;
                }

                btnSend.Enabled = false;
                btnCancel.Enabled = false;
                btnSend.Text = "Sending...";

                try
                {
                    var result = await _apiService.IssueRewardAsync(new IssueRewardRequestDto
                    {
                        CustomerIds = targets.Select(c => c.CustomerId).ToList(),
                        SourceType = selectedReward.SourceType,
                        ItemId = selectedReward.ItemId,
                        Reason = reason
                    });

                    DialogHelper.ShowSuccess(
                        string.IsNullOrWhiteSpace(result.Message)
                            ? $"Reward '{selectedReward.Name}' issued to {targets.Count} customer(s)."
                            : result.Message,
                        "Reward Sent");

                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                }
                catch (Exception ex)
                {
                    DialogHelper.ShowError(ex.Message, "Failed to Send Reward");
                }
                finally
                {
                    btnSend.Enabled = true;
                    btnCancel.Enabled = true;
                    btnSend.Text = "Send Reward";
                }
            };

            modal.Controls.AddRange(new Control[]
            {
                lblRecipient, lblChooseReward, cmbReward, lblReason, txtReason, btnCancel, btnSend
            });
            DialogHelper.FitModalHeightToContent(modal, 22);
            modal.ShowDialog();
        }

        // ============================================================
        // B. REWARD AUDIT MODAL (Read-Only, Searchable & Filterable)
        // ============================================================

        private async Task ShowRewardAuditModalAsync()
        {
            using var modal = DialogHelper.CreateStandardModal("Reward Issuance Audit History", 1040, 640);
            modal.FormBorderStyle = FormBorderStyle.Sizable;
            modal.MinimumSize = new Size(920, 560);
            modal.MaximizeBox = true;

            var root = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 12, 16, 14),
                BackColor = DialogHelper.BgColor
            };

            var filterPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = Color.White,
                Padding = new Padding(12, 8, 12, 8)
            };
            filterPanel.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, filterPanel.ClientRectangle, Color.FromArgb(226, 232, 240), ButtonBorderStyle.Solid);

            var lblSearch = new Label { Text = "Search:", Location = new Point(12, 12), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = DialogHelper.TextMuted };
            var txtSearch = new TextBox { Location = new Point(64, 9), Width = 220, Font = new Font("Segoe UI", 9f), PlaceholderText = "Customer, reward, reason, issuer..." };

            var lblRewardFilter = new Label { Text = "Reward:", Location = new Point(298, 12), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = DialogHelper.TextMuted };
            var cmbRewardFilter = new ComboBox { Location = new Point(352, 9), Width = 195, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9f) };
            cmbRewardFilter.Items.Add("All Rewards");
            cmbRewardFilter.SelectedIndex = 0;

            var lblIssuerFilter = new Label { Text = "Issued By:", Location = new Point(560, 12), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = DialogHelper.TextMuted };
            var cmbIssuerFilter = new ComboBox { Location = new Point(628, 9), Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9f) };
            cmbIssuerFilter.Items.Add("All Issuers");
            cmbIssuerFilter.SelectedIndex = 0;

            var lblFrom = new Label { Text = "From:", Location = new Point(12, 48), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = DialogHelper.TextMuted };
            var dtpFrom = new DateTimePicker { Location = new Point(64, 44), Width = 135, Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, Value = DateTime.Today.AddMonths(-1) };

            var lblTo = new Label { Text = "To:", Location = new Point(212, 48), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = DialogHelper.TextMuted };
            var dtpTo = new DateTimePicker { Location = new Point(240, 44), Width = 135, Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false, Value = DateTime.Today };

            var btnApply = DialogHelper.CreatePrimaryButton("Apply Filters", 115, 30);
            btnApply.Location = new Point(395, 42);

            var btnClear = DialogHelper.CreateSecondaryButton("Reset", 85, 30);
            btnClear.Location = new Point(518, 42);

            var lblReadOnlyNote = new Label
            {
                Text = "🔒 Audit records are permanent and read-only.",
                Location = new Point(620, 48),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = DialogHelper.TextMuted,
                UseMnemonic = false
            };

            filterPanel.Controls.AddRange(new Control[]
            {
                lblSearch, txtSearch, lblRewardFilter, cmbRewardFilter, lblIssuerFilter, cmbIssuerFilter,
                lblFrom, dtpFrom, lblTo, dtpTo, btnApply, btnClear, lblReadOnlyNote
            });

            var summaryBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 34,
                BackColor = Color.FromArgb(254, 243, 199),
                Padding = new Padding(12, 0, 12, 0)
            };
            var lblSummary = new Label
            {
                Text = "Loading reward audit history...",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 53, 15),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            summaryBar.Controls.Add(lblSummary);

            var gridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 8) };

            var gridAudit = DialogHelper.CreateCenteredGrid();
            gridAudit.ReadOnly = true;
            gridAudit.AllowUserToAddRows = false;
            gridAudit.AllowUserToDeleteRows = false;
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer Name", FillWeight = 18 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RewardName", HeaderText = "Reward Name", FillWeight = 20 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RewardType", HeaderText = "Type", FillWeight = 11 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Reason", HeaderText = "Reason", FillWeight = 25 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IssuedAtDisplay", HeaderText = "Date and Time", FillWeight = 14 });
            gridAudit.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IssuedBy", HeaderText = "Issued By", FillWeight = 12 });

            var lblEmpty = new Label
            {
                Text = "No reward audit records match your current filters.",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Italic),
                ForeColor = DialogHelper.TextMuted,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false,
                UseMnemonic = false
            };

            gridHost.Controls.Add(gridAudit);
            gridHost.Controls.Add(lblEmpty);

            var bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(0, 6, 0, 0) };
            var btnClose = DialogHelper.CreateSecondaryButton("Close", 110, 34);
            btnClose.Dock = DockStyle.Right;
            btnClose.Click += (_, _) => modal.Close();
            bottomBar.Controls.Add(btnClose);

            root.Controls.Add(gridHost);
            root.Controls.Add(summaryBar);
            root.Controls.Add(filterPanel);
            root.Controls.Add(bottomBar);
            modal.Controls.Add(root);
            root.BringToFront();

            bool optionsPopulated = false;

            async Task LoadAuditRowsAsync()
            {
                btnApply.Enabled = false;
                lblSummary.Text = "Loading reward audit records...";
                try
                {
                    string? rewardFilter = cmbRewardFilter.SelectedIndex > 0 ? cmbRewardFilter.SelectedItem?.ToString() : null;
                    string? issuerFilter = cmbIssuerFilter.SelectedIndex > 0 ? cmbIssuerFilter.SelectedItem?.ToString() : null;
                    DateTime? from = dtpFrom.Checked ? dtpFrom.Value.Date : null;
                    DateTime? to = dtpTo.Checked ? dtpTo.Value.Date : null;

                    var rows = await _apiService.GetRewardAuditAsync(
                        search: txtSearch.Text.Trim(),
                        fromDate: from,
                        toDate: to,
                        reward: rewardFilter,
                        issuedBy: issuerFilter);

                    if (!optionsPopulated)
                    {
                        foreach (var rName in rows.Select(r => r.RewardName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s))
                            cmbRewardFilter.Items.Add(rName);

                        foreach (var issuer in rows.Select(r => r.IssuedBy).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s))
                            cmbIssuerFilter.Items.Add(issuer);

                        optionsPopulated = true;
                    }

                    gridAudit.DataSource = null;
                    gridAudit.DataSource = rows;

                    bool hasRows = rows.Count > 0;
                    gridAudit.Visible = hasRows;
                    lblEmpty.Visible = !hasRows;
                    if (!hasRows) lblEmpty.BringToFront();

                    lblSummary.Text = $"Showing {rows.Count:N0} reward audit record(s) — includes previous & recent issuances (archived/deactivated records preserved).";
                }
                catch (Exception ex)
                {
                    lblSummary.Text = $"Error loading audit history: {ex.Message}";
                    DialogHelper.ShowError($"Unable to load reward audit history: {ex.Message}");
                }
                finally
                {
                    btnApply.Enabled = true;
                }
            }

            btnApply.Click += async (_, _) => await LoadAuditRowsAsync();
            btnClear.Click += async (_, _) =>
            {
                txtSearch.Text = string.Empty;
                cmbRewardFilter.SelectedIndex = 0;
                cmbIssuerFilter.SelectedIndex = 0;
                dtpFrom.Checked = false;
                dtpTo.Checked = false;
                await LoadAuditRowsAsync();
            };

            txtSearch.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await LoadAuditRowsAsync();
                }
            };

            modal.Shown += async (_, _) => await LoadAuditRowsAsync();
            modal.ShowDialog();
        }

        // ============================================================
        // C. CREATE / EDIT PROMOTIONS & LOYALTY REWARDS
        // ============================================================

        private async Task ShowSavePromotionModalAsync(RetentionCatalogItemDto? existingItem)
        {
            bool isEdit = existingItem != null;
            using var modal = DialogHelper.CreateStandardModal(isEdit ? "Edit Promotion" : "Add Promotion", 480, 650);

            var lblName = new Label { Text = "Promotion Name:", Location = new Point(20, 56), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 78), Width = 420, Text = existingItem?.Name ?? string.Empty };

            var lblOffer = new Label { Text = "Offer / Discount Label (e.g., 20% OFF Iced Latte):", Location = new Point(20, 114), AutoSize = true };
            var txtOffer = new TextBox { Location = new Point(20, 136), Width = 420, Text = existingItem?.OfferDisplay ?? string.Empty };

            var lblDesc = new Label { Text = "Description:", Location = new Point(20, 172), AutoSize = true };
            var txtDesc = new TextBox { Location = new Point(20, 194), Width = 420, Text = existingItem?.Description ?? string.Empty };

            var lblReason = new Label { Text = "Reason for Creation:", Location = new Point(20, 230), AutoSize = true };
            var txtReason = new TextBox { Location = new Point(20, 252), Width = 440, Height = 38, Multiline = true, Text = existingItem?.ReasonForCreation ?? string.Empty };

            var lblEvidence = new Label { Text = "Supporting Evidence (BI finding / customer records):", Location = new Point(20, 298), AutoSize = true };
            var txtEvidence = new TextBox { Location = new Point(20, 320), Width = 440, Height = 38, Multiline = true, Text = existingItem?.SupportingEvidence ?? string.Empty };

            var lblObjective = new Label { Text = "Strategic Objective:", Location = new Point(20, 366), AutoSize = true };
            var txtObjective = new TextBox { Location = new Point(20, 388), Width = 440, Height = 38, Multiline = true, Text = existingItem?.StrategicObjective ?? string.Empty };

            var lblSegment = new Label { Text = "Target Segment:", Location = new Point(20, 434), AutoSize = true };
            var cmbSegment = new ComboBox { Location = new Point(20, 456), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSegment.Items.AddRange(new object[] { "All", "High-Value", "Regular", "Inactive", "New" });
            cmbSegment.SelectedItem = existingItem != null && cmbSegment.Items.Contains(existingItem.TargetSegment)
                ? existingItem.TargetSegment
                : "All";

            var lblStatus = new Label { Text = "Status:", Location = new Point(240, 434), AutoSize = true };
            var cmbStatus = new ComboBox { Location = new Point(240, 456), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbStatus.Items.AddRange(new object[] { "Active", "Inactive" });
            cmbStatus.SelectedItem = existingItem == null || existingItem.IsActive ? "Active" : "Inactive";

            var lblStart = new Label { Text = "Start Date:", Location = new Point(20, 494), AutoSize = true };
            var dtpStart = new DateTimePicker
            {
                Location = new Point(20, 516),
                Width = 200,
                Format = DateTimePickerFormat.Short,
                Value = existingItem?.StartDate?.Date ?? DateTime.Today
            };

            var lblEnd = new Label { Text = "End Date:", Location = new Point(240, 494), AutoSize = true };
            var dtpEnd = new DateTimePicker
            {
                Location = new Point(240, 516),
                Width = 200,
                Format = DateTimePickerFormat.Short,
                Value = existingItem?.EndDate?.Date ?? DateTime.Today.AddDays(30)
            };

            var btnSave = DialogHelper.CreatePrimaryButton(isEdit ? "Save Promotion Changes" : "Create Promotion", 420, 40);
            btnSave.Location = new Point(20, 574);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtOffer.Text) ||
                    string.IsNullOrWhiteSpace(txtReason.Text) || string.IsNullOrWhiteSpace(txtObjective.Text))
                {
                    DialogHelper.ShowError("Promotion name, offer, reason for creation, and strategic objective are required.");
                    return;
                }

                if (dtpEnd.Value.Date < dtpStart.Value.Date)
                {
                    DialogHelper.ShowError("End date cannot be earlier than start date.");
                    return;
                }

                btnSave.Enabled = false;
                try
                {
                    var req = new SegmentPromotionRequestDto
                    {
                        PromoName = txtName.Text.Trim(),
                        Description = string.IsNullOrWhiteSpace(txtDesc.Text) ? txtOffer.Text.Trim() : txtDesc.Text.Trim(),
                        ReasonForCreation = txtReason.Text.Trim(),
                        SupportingEvidence = txtEvidence.Text.Trim(),
                        StrategicObjective = txtObjective.Text.Trim(),
                        DiscountDisplay = txtOffer.Text.Trim(),
                        DiscountPercent = existingItem?.DiscountPercent ?? 0m,
                        TargetSegment = cmbSegment.Text,
                        StartDate = dtpStart.Value.Date,
                        EndDate = dtpEnd.Value.Date,
                        IsActive = cmbStatus.Text == "Active"
                    };

                    if (isEdit)
                        await _apiService.UpdateSegmentPromotionAsync(existingItem!.ItemId, req);
                    else
                        await _apiService.CreateSegmentPromotionAsync(req);

                    DialogHelper.ShowSuccess(isEdit ? "Promotion updated successfully." : "Promotion created successfully.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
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

            modal.Controls.AddRange(new Control[]
            {
                lblName, txtName, lblOffer, txtOffer, lblDesc, txtDesc,
                lblReason, txtReason, lblEvidence, txtEvidence, lblObjective, txtObjective,
                lblSegment, cmbSegment, lblStatus, cmbStatus,
                lblStart, dtpStart, lblEnd, dtpEnd, btnSave
            });
            DialogHelper.FitModalHeightToContent(modal, 22);
            modal.ShowDialog();
        }

        private async Task ShowSaveLoyaltyRewardModalAsync(RetentionCatalogItemDto? existingItem)
        {
            bool isEdit = existingItem != null;
            string initialValueDisplay = existingItem?.OfferDisplay ?? string.Empty;

            if (isEdit)
            {
                try
                {
                    var rewards = await _apiService.GetLoyaltyRewardsAsync();
                    var exact = rewards.FirstOrDefault(r => r.LoyaltyRewardId == existingItem!.ItemId);
                    if (exact != null && !string.IsNullOrWhiteSpace(exact.RewardValueDisplay))
                        initialValueDisplay = exact.RewardValueDisplay;
                }
                catch
                {
                    string suffix = $" ({existingItem!.PointsRequired} pts)";
                    if (initialValueDisplay.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        initialValueDisplay = initialValueDisplay[..^suffix.Length];
                }
            }

            using var modal = DialogHelper.CreateStandardModal(isEdit ? "Edit Loyalty Reward" : "Add Loyalty Reward", 460, 400);

            var lblName = new Label { Text = "Reward Name:", Location = new Point(20, 56), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 78), Width = 420, Text = existingItem?.Name ?? string.Empty };

            var lblValue = new Label { Text = "Reward Value (e.g., Free Tall Beverage):", Location = new Point(20, 114), AutoSize = true };
            var txtValue = new TextBox { Location = new Point(20, 136), Width = 420, Text = initialValueDisplay };

            var lblDesc = new Label { Text = "Description:", Location = new Point(20, 172), AutoSize = true };
            var txtDesc = new TextBox { Location = new Point(20, 194), Width = 420, Text = existingItem?.Description ?? string.Empty };

            var lblPoints = new Label { Text = "Points Required:", Location = new Point(20, 230), AutoSize = true };
            var numPoints = new NumericUpDown
            {
                Location = new Point(20, 252),
                Width = 200,
                Minimum = 1,
                Maximum = 100000,
                Value = existingItem != null && existingItem.PointsRequired >= 1 ? existingItem.PointsRequired : 100
            };

            var lblStatus = new Label { Text = "Status:", Location = new Point(240, 434), AutoSize = true };
            var cmbStatus = new ComboBox { Location = new Point(240, 456), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbStatus.Items.AddRange(new object[] { "Active", "Inactive" });
            cmbStatus.SelectedItem = existingItem == null || existingItem.IsActive ? "Active" : "Inactive";

            var btnSave = DialogHelper.CreatePrimaryButton(isEdit ? "Save Reward Changes" : "Create Loyalty Reward", 420, 40);
            btnSave.Location = new Point(20, 304);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtValue.Text))
                {
                    DialogHelper.ShowError("Reward name and reward value are required.");
                    return;
                }

                btnSave.Enabled = false;
                try
                {
                    var req = new LoyaltyRewardRequestDto
                    {
                        RewardName = txtName.Text.Trim(),
                        Description = string.IsNullOrWhiteSpace(txtDesc.Text) ? txtValue.Text.Trim() : txtDesc.Text.Trim(),
                        PointsRequired = (int)numPoints.Value,
                        RewardValueDisplay = txtValue.Text.Trim(),
                        IsActive = cmbStatus.Text == "Active"
                    };

                    await _apiService.SaveLoyaltyRewardAsync(req, isEdit ? existingItem!.ItemId : null);

                    DialogHelper.ShowSuccess(isEdit ? "Loyalty reward updated successfully." : "Loyalty reward created successfully.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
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

            modal.Controls.AddRange(new Control[]
            {
                lblName, txtName, lblValue, txtValue, lblDesc, txtDesc,
                lblPoints, numPoints, lblStatus, cmbStatus, btnSave
            });
            DialogHelper.FitModalHeightToContent(modal, 22);
            modal.ShowDialog();
        }
    }
}