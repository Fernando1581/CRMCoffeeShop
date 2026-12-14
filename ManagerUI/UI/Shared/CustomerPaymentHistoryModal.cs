using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;

namespace ManagerUI.UI.Shared
{
    public static class CustomerPaymentHistoryModal
    {
        public static async Task ShowAsync(ApiService apiService, int customerId, string customerNameFallback)
        {
            var history = await apiService.GetCustomerPaymentHistoryAsync(customerId);
            if (history is null)
            {
                DialogHelper.ShowError("Unable to load payment history for this customer.");
                return;
            }

            using var modal = DialogHelper.CreateStandardModal(
                $"Payment History — {history.CustomerName}",
                780,
                500);

            var pnlSummary = new Panel
            {
                Location = new Point(20, 58),
                Size = new Size(740, 64),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var lblCustomerInfo = new Label
            {
                Text = $"{history.CustomerName} ({history.EmailAddress})",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor,
                Location = new Point(14, 10),
                AutoSize = true
            };

            var lblStats = new Label
            {
                Text = $"Total Amount Paid: {history.TotalAmountPaid:C2}   |   Completed Payments: {history.CompletedPaymentCount}   |   Total Records: {history.Payments.Count}",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = DialogHelper.SuccessColor,
                Location = new Point(14, 35),
                AutoSize = true
            };

            pnlSummary.Controls.AddRange(new Control[] { lblCustomerInfo, lblStats });

            var grid = DialogHelper.CreateCenteredGrid();
            grid.Dock = DockStyle.None;
            grid.Location = new Point(20, 134);
            grid.Size = new Size(740, 295);

            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TransactionId", HeaderText = "Transaction ID", FillWeight = 24 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseId", HeaderText = "Purchase #", FillWeight = 11 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentMethod", HeaderText = "Method", FillWeight = 13 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "AmountPaid", HeaderText = "Amount Paid", FillWeight = 15, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentDate", HeaderText = "Payment Date", FillWeight = 21, DefaultCellStyle = new DataGridViewCellStyle { Format = "g" } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 16 });

            grid.DataSource = history.Payments;

            var btnClose = DialogHelper.CreatePrimaryButton("Close", 120, 36);
            btnClose.Location = new Point(640, 442);
            btnClose.Click += (_, _) => modal.DialogResult = DialogResult.OK;

            modal.Controls.AddRange(new Control[] { pnlSummary, grid, btnClose });
            modal.AcceptButton = btnClose;
            modal.CancelButton = btnClose;
            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
        }
    }
}