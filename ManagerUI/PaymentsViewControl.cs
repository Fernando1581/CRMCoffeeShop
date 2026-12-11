using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;

namespace ManagerUI.UI
{
    public class PaymentsViewControl : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridPayments;
        private readonly TextBox _txtSearch;
        private readonly ComboBox _cmbMethod;
        private readonly CheckBox _chkDateFilter;
        private readonly DateTimePicker _dtFrom;
        private readonly DateTimePicker _dtTo;
        private readonly Label _lblSummary;
        private List<PaymentDto> _currentPayments = new();

        public PaymentsViewControl(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(30, 20, 30, 30)
            };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            tlp.Controls.Add(new Label
            {
                Text = "Customer Payments & Audit History",
                Font = new Font("Segoe UI", 22f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            // Search & Filter Toolbar
            var pnlFilter = new Panel { Dock = DockStyle.Fill };

            _txtSearch = new TextBox
            {
                Location = new Point(0, 10),
                Width = 230,
                PlaceholderText = "Search Customer or Transaction ID..."
            };
            _txtSearch.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await ReloadAsync();
                }
            };

            _cmbMethod = new ComboBox
            {
                Location = new Point(240, 10),
                Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbMethod.Items.AddRange(new object[] { "All", "Cash", "GCash", "Card", "Maya", "Bank Transfer" });
            _cmbMethod.SelectedIndex = 0;
            _cmbMethod.SelectedIndexChanged += async (_, _) => await ReloadAsync();

            _chkDateFilter = new CheckBox
            {
                Text = "Date:",
                Location = new Point(392, 12),
                AutoSize = true,
                Checked = false
            };
            _chkDateFilter.CheckedChanged += async (_, _) =>
            {
                _dtFrom.Enabled = _chkDateFilter.Checked;
                _dtTo.Enabled = _chkDateFilter.Checked;
                await ReloadAsync();
            };

            _dtFrom = new DateTimePicker
            {
                Location = new Point(455, 10),
                Width = 115,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today.AddDays(-30),
                Enabled = false
            };
            _dtFrom.ValueChanged += async (_, _) => { if (_chkDateFilter.Checked) await ReloadAsync(); };

            var lblTo = new Label { Text = "to", Location = new Point(576, 13), AutoSize = true };

            _dtTo = new DateTimePicker
            {
                Location = new Point(598, 10),
                Width = 115,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today,
                Enabled = false
            };
            _dtTo.ValueChanged += async (_, _) => { if (_chkDateFilter.Checked) await ReloadAsync(); };

            var btnSearch = DialogHelper.CreatePrimaryButton("🔍 Filter", 95, 32);
            btnSearch.Location = new Point(724, 8);
            btnSearch.Click += async (_, _) => await ReloadAsync();

            var btnReset = DialogHelper.CreateSecondaryButton("Reset", 80, 32);
            btnReset.Location = new Point(826, 8);
            btnReset.Click += async (_, _) =>
            {
                _txtSearch.Clear();
                _cmbMethod.SelectedIndex = 0;
                _chkDateFilter.Checked = false;
                await ReloadAsync();
            };

            pnlFilter.Controls.AddRange(new Control[]
            {
                _txtSearch, _cmbMethod, _chkDateFilter, _dtFrom, lblTo, _dtTo, btnSearch, btnReset
            });
            tlp.Controls.Add(pnlFilter, 0, 1);

            _lblSummary = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor,
                Text = "Loading payments..."
            };
            tlp.Controls.Add(_lblSummary, 0, 2);

            // Payments Data Grid
            _gridPayments = DialogHelper.CreateCenteredGrid();
            _gridPayments.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TransactionId", HeaderText = "Transaction ID", FillWeight = 20 });
            _gridPayments.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 18 });
            _gridPayments.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseId", HeaderText = "Purchase #", FillWeight = 9 });
            _gridPayments.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentMethod", HeaderText = "Method", FillWeight = 11 });
            _gridPayments.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "AmountPaid", HeaderText = "Amount", FillWeight = 11, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            _gridPayments.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentDate", HeaderText = "Date", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Format = "g" } });
            _gridPayments.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 9 });

            _gridPayments.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colDetails",
                HeaderText = "Details",
                Text = "👁 View",
                UseColumnTextForButtonValue = true,
                FillWeight = 8
            });

            bool canManage = _apiService.Role is ("Manager" or "Admin" or "Super Admin");
            if (canManage)
            {
                _gridPayments.Columns.Add(new DataGridViewButtonColumn
                {
                    Name = "colCorrect",
                    HeaderText = "Correct",
                    Text = "✏️",
                    UseColumnTextForButtonValue = true,
                    FillWeight = 7
                });
                _gridPayments.Columns.Add(new DataGridViewButtonColumn
                {
                    Name = "colVoid",
                    HeaderText = "Void",
                    Text = "🚫",
                    UseColumnTextForButtonValue = true,
                    FillWeight = 6,
                    DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red }
                });
            }

            _gridPayments.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _gridPayments.Rows.Count) return;
                if (_gridPayments.Rows[e.RowIndex].DataBoundItem is not PaymentDto payment) return;

                string col = _gridPayments.Columns[e.ColumnIndex].Name;
                if (col == "colDetails")
                {
                    await ShowPaymentAndPurchaseDetailsAsync(payment);
                }
                else if (col == "colCorrect" && canManage)
                {
                    await ShowCorrectPaymentModalAsync(payment);
                }
                else if (col == "colVoid" && canManage)
                {
                    await ShowVoidPaymentModalAsync(payment);
                }
            };

            tlp.Controls.Add(_gridPayments, 0, 3);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            string? search = _txtSearch.Text;
            string? method = _cmbMethod.SelectedItem?.ToString();
            DateTime? from = _chkDateFilter.Checked ? _dtFrom.Value.Date : null;
            DateTime? to = _chkDateFilter.Checked ? _dtTo.Value.Date : null;

            _currentPayments = await _apiService.GetPaymentsAsync(search, method, from, to);
            _gridPayments.DataSource = _currentPayments;

            var validTotal = _currentPayments
                .Where(p => !p.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                .Sum(p => p.AmountPaid);
            int voidedCount = _currentPayments.Count(p => p.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase));

            _lblSummary.Text = $"Showing {_currentPayments.Count} record(s)   |   Net Collected: {validTotal:C2}   |   Voided: {voidedCount}";
        }

        private async Task ShowPaymentAndPurchaseDetailsAsync(PaymentDto payment)
        {
            var purchase = await _apiService.GetPurchaseByIdAsync(payment.PurchaseId);
            string itemsDetail = purchase != null && purchase.Items.Count > 0
                ? string.Join("\r\n", purchase.Items.Select(i => $"   • {i.Quantity}x {i.ProductName} @ {i.UnitPrice:C2} = {i.SubTotal:C2}"))
                : $"   • {payment.ItemsSummary}";

            using var modal = DialogHelper.CreateStandardModal($"Payment & Purchase Details — {payment.TransactionId}", 560, 450);
            var txt = new TextBox
            {
                Location = new Point(20, 60),
                Size = new Size(520, 315),
                Multiline = true,
                ReadOnly = true,
                BackColor = Color.White,
                Font = new Font("Consolas", 9.5f),
                ScrollBars = ScrollBars.Vertical,
                Text =
                    $"PAYMENT INFORMATION\r\n" +
                    $"------------------------------------------------------------\r\n" +
                    $"Transaction ID   : {payment.TransactionId}\r\n" +
                    $"Payment Status   : {payment.Status}\r\n" +
                    $"Customer         : {payment.CustomerName} ({payment.CustomerEmail})\r\n" +
                    $"Payment Method   : {payment.PaymentMethod}\r\n" +
                    $"Amount Paid      : {payment.AmountPaid:C2}\r\n" +
                    $"Payment Date     : {payment.PaymentDate.ToLocalTime():MMMM dd, yyyy hh:mm:ss tt}\r\n" +
                    $"Recorded By      : {payment.RecordedBy}\r\n" +
                    $"Payment Notes    : {payment.Notes ?? "None"}\r\n" +
                    $"Last Modified By : {payment.LastModifiedBy ?? "N/A"}\r\n" +
                    $"Last Modified At : {(payment.LastModifiedAt.HasValue ? payment.LastModifiedAt.Value.ToLocalTime().ToString("g") : "N/A")}\r\n" +
                    $"Audit Reason     : {payment.LastActionReason ?? "N/A"}\r\n\r\n" +
                    $"ASSOCIATED PURCHASE (#{payment.PurchaseId})\r\n" +
                    $"------------------------------------------------------------\r\n" +
                    $"Purchase Date    : {(purchase?.PurchaseDate.ToLocalTime().ToString("g") ?? payment.PaymentDate.ToLocalTime().ToString("g"))}\r\n" +
                    $"Purchase Total   : {payment.PurchaseTotal:C2}\r\n" +
                    $"Loyalty Points   : +{purchase?.PointsEarned ?? 0} pts\r\n" +
                    $"Purchased Items  :\r\n{itemsDetail}"
            };

            var btnHistory = DialogHelper.CreateSecondaryButton("Customer History", 150, 36);
            btnHistory.Location = new Point(20, 388);
            btnHistory.Click += async (_, _) =>
            {
                await CustomerPaymentHistoryModal.ShowAsync(_apiService, payment.CustomerId, payment.CustomerName);
            };

            var btnClose = DialogHelper.CreatePrimaryButton("Close", 120, 36);
            btnClose.Location = new Point(420, 388);
            btnClose.Click += (_, _) => modal.DialogResult = DialogResult.OK;

            modal.Controls.AddRange(new Control[] { txt, btnHistory, btnClose });
            modal.AcceptButton = btnClose;
            modal.CancelButton = btnClose;
            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
        }

        private async Task ShowCorrectPaymentModalAsync(PaymentDto payment)
        {
            if (payment.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
            {
                DialogHelper.ShowError("Voided payments cannot be corrected.");
                return;
            }

            using var modal = DialogHelper.CreateStandardModal($"Correct Payment — {payment.TransactionId}", 440, 380);

            var lblMethod = new Label { Text = "Payment Method *:", Location = new Point(20, 60), AutoSize = true };
            var cmbMethod = new ComboBox
            {
                Location = new Point(20, 82),
                Width = 400,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbMethod.Items.AddRange(new object[] { "Cash", "GCash", "Card", "Maya", "Bank Transfer" });
            int idx = cmbMethod.Items.IndexOf(payment.PaymentMethod);
            cmbMethod.SelectedIndex = idx >= 0 ? idx : 0;

            var lblAmount = new Label { Text = "Corrected Amount Paid *:", Location = new Point(20, 118), AutoSize = true };
            var txtAmount = new TextBox
            {
                Location = new Point(20, 140),
                Width = 400,
                Text = payment.AmountPaid.ToString("0.00")
            };

            var lblNotes = new Label { Text = "Reference / Notes:", Location = new Point(20, 176), AutoSize = true };
            var txtNotes = new TextBox
            {
                Location = new Point(20, 198),
                Width = 400,
                Text = payment.Notes ?? string.Empty
            };

            var lblReason = new Label { Text = "Reason for Correction (Required for Audit) *:", Location = new Point(20, 234), AutoSize = true };
            var txtReason = new TextBox
            {
                Location = new Point(20, 256),
                Width = 400,
                Height = 52,
                Multiline = true
            };

            var btnSave = DialogHelper.CreatePrimaryButton("Save Payment Correction", 400, 40);
            btnSave.Location = new Point(20, 322);
            btnSave.Click += async (_, _) =>
            {
                if (!decimal.TryParse(txtAmount.Text, out decimal correctedAmount) || correctedAmount <= 0)
                {
                    DialogHelper.ShowError("Please enter a valid positive amount.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtReason.Text))
                {
                    DialogHelper.ShowError("An audit reason is mandatory when correcting a payment.");
                    return;
                }

                btnSave.Enabled = false;
                var (success, error) = await _apiService.CorrectPaymentWithDetailsAsync(
                    payment.PaymentId,
                    cmbMethod.SelectedItem?.ToString() ?? payment.PaymentMethod,
                    correctedAmount,
                    txtNotes.Text.Trim(),
                    txtReason.Text.Trim());
                btnSave.Enabled = true;

                if (success)
                {
                    DialogHelper.ShowSuccess("Payment record corrected and logged in the audit trail.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                }
                else
                {
                    DialogHelper.ShowError(error ?? "Failed to correct payment.");
                }
            };

            modal.Controls.AddRange(new Control[]
            {
                lblMethod, cmbMethod, lblAmount, txtAmount, lblNotes, txtNotes, lblReason, txtReason, btnSave
            });
            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
        }

        private async Task ShowVoidPaymentModalAsync(PaymentDto payment)
        {
            if (payment.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
            {
                DialogHelper.ShowError("This payment is already voided.");
                return;
            }

            using var modal = DialogHelper.CreateStandardModal($"Void Payment — {payment.TransactionId}", 440, 250);
            var lblWarn = new Label
            {
                Text = $"Voiding {payment.TransactionId} ({payment.AmountPaid:C2}) retains the record for auditing.\nEnter mandatory reason:",
                Location = new Point(20, 58),
                Size = new Size(400, 40)
            };
            var txtReason = new TextBox
            {
                Location = new Point(20, 104),
                Size = new Size(400, 60),
                Multiline = true
            };
            var btnVoid = DialogHelper.CreatePrimaryButton("Confirm Void Payment", 400, 38);
            btnVoid.BackColor = DialogHelper.DangerColor;
            btnVoid.Location = new Point(20, 178);
            btnVoid.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtReason.Text))
                {
                    DialogHelper.ShowError("An audit reason is required to void a payment.");
                    return;
                }

                btnVoid.Enabled = false;
                var (success, error) = await _apiService.VoidPaymentWithDetailsAsync(payment.PaymentId, txtReason.Text.Trim());
                btnVoid.Enabled = true;

                if (success)
                {
                    DialogHelper.ShowSuccess("Payment marked as Voided and logged in the audit trail.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                }
                else
                {
                    DialogHelper.ShowError(error ?? "Failed to void payment.");
                }
            };

            modal.Controls.AddRange(new Control[] { lblWarn, txtReason, btnVoid });
            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
        }
    }
}