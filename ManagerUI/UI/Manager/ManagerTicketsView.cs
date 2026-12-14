using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Manager
{
    public class ManagerTicketsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridPendingTickets;
        private readonly DataGridView _gridResolvedTickets;
        public event Func<Task>? DataChanged;

        public ManagerTicketsView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tlp.Controls.Add(new Label { Text = "Customer Support Tickets", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = DialogHelper.TextColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);

            var toolbar = new Panel { Dock = DockStyle.Fill };
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Log Customer Support", 200, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += async (_, _) => await ShowAddInquiryPopupAsync();
            toolbar.Controls.Add(btnAdd);
            tlp.Controls.Add(toolbar, 0, 1);

            var pnlUnresolved = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 10) };
            pnlUnresolved.Controls.Add(new Label { Text = "Pending / Unresolved", Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = DialogHelper.TextColor, Dock = DockStyle.Top, Height = 25 });
            _gridPendingTickets = DialogHelper.CreateCenteredGrid();
            _gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerSupportId", HeaderText = "ID", FillWeight = 10 });
            _gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 20 });
            _gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 15 });
            _gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Message", FillWeight = 40 });
            _gridPendingTickets.Columns.Add(new DataGridViewButtonColumn { Name = "colResolve", HeaderText = "Resolve", Text = "✔", UseColumnTextForButtonValue = true, FillWeight = 8 });
            _gridPendingTickets.Columns.Add(new DataGridViewButtonColumn { Name = "colRemove", HeaderText = "Remove", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 7, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

            _gridPendingTickets.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || _gridPendingTickets.Rows[e.RowIndex].DataBoundItem is not CustomerSupport ticket) return;
                string col = _gridPendingTickets.Columns[e.ColumnIndex].Name;
                if (col == "colResolve")
                {
                    if (!DialogHelper.ShowConfirmation($"Mark {ticket.Type} #{ticket.CustomerSupportId} from '{ticket.CustomerName}' as Resolved?")) return;
                    var (success, error) = await _apiService.ResolveTicketWithDetailsAsync(ticket.CustomerSupportId);
                    if (success)
                    {
                        DialogHelper.ShowSuccess("Customer support ticket resolved.");
                        await ReloadAsync();
                        if (DataChanged != null) await DataChanged();
                    }
                    else
                    {
                        DialogHelper.ShowError(error ?? "Failed to resolve support ticket.");
                    }
                }
                else if (col == "colRemove" && DialogHelper.ShowConfirmation("Are you sure you want to archive this ticket?"))
                {
                    await _apiService.DeleteTicketAsync(ticket.CustomerSupportId);
                    await ReloadAsync();
                    if (DataChanged != null) await DataChanged();
                }
            };
            pnlUnresolved.Controls.Add(_gridPendingTickets);
            _gridPendingTickets.BringToFront();
            tlp.Controls.Add(pnlUnresolved, 0, 2);

            var pnlResolved = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
            pnlResolved.Controls.Add(new Label { Text = "Resolved Tickets", Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = DialogHelper.TextColor, Dock = DockStyle.Top, Height = 25 });
            _gridResolvedTickets = DialogHelper.CreateCenteredGrid();
            _gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerSupportId", HeaderText = "ID", FillWeight = 10 });
            _gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 20 });
            _gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 15 });
            _gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Message", FillWeight = 55 });
            _gridResolvedTickets.Columns.Add(new DataGridViewButtonColumn { Name = "colRemove", HeaderText = "Remove", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 10, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

            _gridResolvedTickets.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0 && _gridResolvedTickets.Columns[e.ColumnIndex].Name == "colRemove" &&
                    _gridResolvedTickets.Rows[e.RowIndex].DataBoundItem is CustomerSupport ticket &&
                    DialogHelper.ShowConfirmation("Are you sure you want to archive this ticket?"))
                {
                    await _apiService.DeleteTicketAsync(ticket.CustomerSupportId);
                    await ReloadAsync();
                }
            };
            pnlResolved.Controls.Add(_gridResolvedTickets);
            _gridResolvedTickets.BringToFront();
            tlp.Controls.Add(pnlResolved, 0, 3);

            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            var list = await _apiService.GetTicketsAsync();
            _gridPendingTickets.DataSource = list.Where(t => t.Status != "Resolved").ToList();
            _gridResolvedTickets.DataSource = list.Where(t => t.Status == "Resolved").ToList();
        }

        private async Task ShowAddInquiryPopupAsync()
        {
            var customers = await _apiService.GetCustomersAsync();
            if (customers.Count == 0)
            {
                DialogHelper.ShowError("Please register a customer first.");
                return;
            }

            using var popup = DialogHelper.CreateStandardModal("Log Customer Support", 420, 345);
            var lblCust = new Label { Text = "Select Customer *:", Location = new Point(20, 58), AutoSize = true };
            var cmbCust = new ComboBox { Location = new Point(20, 80), Width = 380, DropDownStyle = ComboBoxStyle.DropDownList, DataSource = customers, DisplayMember = "FullName", ValueMember = "CustomerId" };
            var lblType = new Label { Text = "Type *:", Location = new Point(20, 116), AutoSize = true };
            var cmbType = new ComboBox { Location = new Point(20, 138), Width = 380, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbType.Items.AddRange(new object[] { "Inquiry", "Complaint", "Feedback" });
            cmbType.SelectedIndex = 0;
            var lblMessage = new Label { Text = "Message *:", Location = new Point(20, 174), AutoSize = true };
            var txtMessage = new TextBox { Location = new Point(20, 196), Width = 380, Height = 65, Multiline = true };
            var btnSave = DialogHelper.CreatePrimaryButton("Submit Ticket", 380, 40);
            btnSave.Location = new Point(20, 276);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtMessage.Text) || cmbCust.SelectedItem is not Customer c)
                {
                    DialogHelper.ShowError("Please fill in all required fields.");
                    return;
                }
                btnSave.Enabled = false;
                var (success, error) = await _apiService.AddSupportWithDetailsAsync(new CustomerSupport
                {
                    CustomerName = c.FullName,
                    Type = cmbType.SelectedItem?.ToString() ?? "Inquiry",
                    Message = txtMessage.Text.Trim()
                });
                btnSave.Enabled = true;

                if (success)
                {
                    DialogHelper.ShowSuccess("Customer support record successfully added.");
                    popup.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                    if (DataChanged != null) await DataChanged();
                }
                else
                {
                    DialogHelper.ShowError(error ?? "Failed to save customer support record.");
                }
            };

            popup.Controls.AddRange(new Control[] { lblCust, cmbCust, lblType, cmbType, lblMessage, txtMessage, btnSave });
            DialogHelper.FitModalHeightToContent(popup);
            popup.ShowDialog();
        }
    }
}