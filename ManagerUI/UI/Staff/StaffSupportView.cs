using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Staff
{
    public class SupportTicketRowDto
    {
        public int SupportId { get; set; }
        public int Id => SupportId;
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Type { get; set; } = "Inquiry";
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public string LockLabel => Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase) ? "Locked" : "✏️";
    }

    public class StaffSupportView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridOpen;
        private readonly DataGridView _gridLocked;
        private List<SupportTicketRowDto> _allTickets = new();

        public StaffSupportView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Customer Support (Inquiries, Complaints & Feedback)", out var toolbar);

            var btnAdd = DialogHelper.CreatePrimaryButton("+ Log Customer Support", 210, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.UseMnemonic = false;
            btnAdd.Click += async (_, _) => await ShowTicketModalAsync(null);
            toolbar.Controls.Add(btnAdd);

            // Balanced 50/50 Layout for Open vs Locked Support Tickets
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

            // Upper Table: Open / Editable Tickets
            var pnlOpen = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 6) };
            var lblOpen = new Label
            {
                Text = "Open & Editable Support Tickets (Pending)",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Dock = DockStyle.Top,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            _gridOpen = DialogHelper.CreateCenteredGrid();
            _gridOpen.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Id", HeaderText = "ID", FillWeight = 8 });
            _gridOpen.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 20 });
            _gridOpen.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 12 });
            _gridOpen.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Message", FillWeight = 40 });
            _gridOpen.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 12 });
            _gridOpen.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colEdit",
                HeaderText = "Edit",
                Text = "✏️",
                UseColumnTextForButtonValue = true,
                FillWeight = 8
            });
            _gridOpen.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0 && _gridOpen.Columns[e.ColumnIndex].Name == "colEdit" &&
                    _gridOpen.Rows[e.RowIndex].DataBoundItem is SupportTicketRowDto ticket)
                {
                    await ShowTicketModalAsync(ticket);
                }
            };

            pnlOpen.Controls.Add(_gridOpen);
            pnlOpen.Controls.Add(lblOpen);

            // Lower Table: Resolved & Locked Tickets
            var pnlLocked = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            var lblLocked = new Label
            {
                Text = "Resolved & Locked Tickets (Read-Only)",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            _gridLocked = DialogHelper.CreateCenteredGrid();
            _gridLocked.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Id", HeaderText = "ID", FillWeight = 8 });
            _gridLocked.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 20 });
            _gridLocked.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 12 });
            _gridLocked.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Message", FillWeight = 40 });
            _gridLocked.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 12 });
            _gridLocked.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "LockLabel", HeaderText = "State", FillWeight = 8 });

            pnlLocked.Controls.Add(_gridLocked);
            pnlLocked.Controls.Add(lblLocked);

            balancedLayout.Controls.Add(pnlOpen, 0, 0);
            balancedLayout.Controls.Add(pnlLocked, 0, 1);

            tlp.Controls.Add(balancedLayout, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            _allTickets = await _apiService.GetSupportTicketsNormalizedAsync();

            var openList = _allTickets
                .Where(t => !t.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(t => t.Id)
                .ToList();

            var lockedList = _allTickets
                .Where(t => t.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(t => t.Id)
                .ToList();

            _gridOpen.DataSource = null;
            _gridOpen.DataSource = openList;

            _gridLocked.DataSource = null;
            _gridLocked.DataSource = lockedList;
        }

        private async Task ShowTicketModalAsync(SupportTicketRowDto? existing)
        {
            var customers = await _apiService.GetCustomersListAsync();
            using var modal = DialogHelper.CreateStandardModal(
                existing == null ? "Log Customer Support" : $"Update Support Ticket #{existing.Id}",
                440,
                380);

            var lblCust = new Label { Text = "Customer:", Location = new Point(20, 55), AutoSize = true };
            var cmbCust = new ComboBox
            {
                Location = new Point(20, 77),
                Width = 390,
                DropDownStyle = ComboBoxStyle.DropDownList,
                DisplayMember = "FullName",
                ValueMember = "CustomerId",
                DataSource = customers,
                Enabled = existing == null
            };
            if (existing != null && existing.CustomerId > 0)
                cmbCust.SelectedValue = existing.CustomerId;

            var lblType = new Label { Text = "Type:", Location = new Point(20, 115), AutoSize = true };
            var cmbType = new ComboBox { Location = new Point(20, 137), Width = 185, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbType.Items.AddRange(new object[] { "Inquiry", "Complaint", "Feedback" });
            cmbType.SelectedItem = existing != null && cmbType.Items.Contains(existing.Type) ? existing.Type : "Inquiry";

            var lblStatus = new Label { Text = "Status:", Location = new Point(225, 115), AutoSize = true };
            var cmbStatus = new ComboBox { Location = new Point(225, 137), Width = 185, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbStatus.Items.AddRange(new object[] { "Pending", "Resolved" });
            cmbStatus.SelectedItem = existing != null && cmbStatus.Items.Contains(existing.Status) ? existing.Status : "Pending";

            var lblMsg = new Label { Text = "Message / Notes:", Location = new Point(20, 175), AutoSize = true };
            var txtMsg = new TextBox
            {
                Location = new Point(20, 197),
                Width = 390,
                Height = 75,
                Multiline = true,
                Text = existing?.Message ?? string.Empty
            };

            var btnSave = DialogHelper.CreatePrimaryButton(
                existing == null ? "Save Support Ticket" : "Update Ticket",
                390,
                40);
            btnSave.Location = new Point(20, 285);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtMsg.Text))
                {
                    DialogHelper.ShowError("Please enter a support message.");
                    return;
                }

                btnSave.Enabled = false;
                try
                {
                    int customerId = cmbCust.SelectedValue is int id ? id : (existing?.CustomerId ?? 0);
                    await _apiService.SaveSupportTicketNormalizedAsync(
                        existing?.Id ?? 0,
                        customerId,
                        cmbType.Text,
                        txtMsg.Text.Trim(),
                        cmbStatus.Text);

                    DialogHelper.ShowSuccess(cmbStatus.Text == "Resolved"
                        ? "Ticket marked Resolved and moved to the Locked archive."
                        : "Support ticket saved.");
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

            modal.Controls.AddRange(new Control[] { lblCust, cmbCust, lblType, cmbType, lblStatus, cmbStatus, lblMsg, txtMsg, btnSave });
            modal.ClientSize = new Size(modal.ClientSize.Width, btnSave.Bottom + 20);
            modal.ShowDialog();
        }
    }
}