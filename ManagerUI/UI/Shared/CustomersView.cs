using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;

namespace ManagerUI.UI.Shared
{
    public class CustomersView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridCustomers;
        public event Func<Task>? DataChanged;

        public CustomersView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Customer Records", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Register Customer", 190, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowCustomerModal(null);
            toolbar.Controls.Add(btnAdd);

            _gridCustomers = DialogHelper.CreateCenteredGrid();
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerId", HeaderText = "ID", FillWeight = 7 });
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Full Name", FillWeight = 26 });
            _gridCustomers.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EmailAddress", HeaderText = "Email", FillWeight = 26 });
            _gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colPayments", HeaderText = "Payments", Text = "💳 History", UseColumnTextForButtonValue = true, FillWeight = 13 });
            _gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 8 });
            _gridCustomers.Columns.Add(new DataGridViewButtonColumn { Name = "colArchive", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 8, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

            _gridCustomers.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _gridCustomers.Rows.Count) return;
                if (_gridCustomers.Rows[e.RowIndex].DataBoundItem is not Customer cust) return;

                string colName = _gridCustomers.Columns[e.ColumnIndex].Name;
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
                        await ReloadAsync();
                        if (DataChanged != null) await DataChanged();
                    }
                    else
                    {
                        DialogHelper.ShowError(error ?? "Failed to archive customer.");
                    }
                }
            };

            tlp.Controls.Add(_gridCustomers, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            _gridCustomers.DataSource = await _apiService.GetCustomersAsync();
        }

        private void ShowCustomerModal(Customer? existing)
        {
            bool isEdit = existing != null;
            using var modal = DialogHelper.CreateStandardModal(isEdit ? "Edit Customer Details" : "Register New Customer", 420, 430);

            var lblFirst = new Label { Text = "First Name *:", Location = new Point(20, 60), AutoSize = true };
            var txtFirst = new TextBox { Location = new Point(20, 82), Width = 380, Text = existing?.FirstName ?? "" };
            var lblMid = new Label { Text = "Middle Name:", Location = new Point(20, 115), AutoSize = true };
            var txtMid = new TextBox { Location = new Point(20, 137), Width = 380, Text = existing?.MiddleName ?? "" };
            var lblLast = new Label { Text = "Last Name *:", Location = new Point(20, 170), AutoSize = true };
            var txtLast = new TextBox { Location = new Point(20, 192), Width = 380, Text = existing?.LastName ?? "" };
            var lblEmail = new Label { Text = "Email Address *:", Location = new Point(20, 225), AutoSize = true };
            var txtEmail = new TextBox { Location = new Point(20, 247), Width = 380, Text = existing?.EmailAddress ?? "" };

            var chkEmailConsent = new CheckBox { Text = "Customer explicitly agrees to receive promotional and marketing emails", Location = new Point(20, 286), Width = 380, AutoSize = false, Height = 38, Checked = existing?.EmailConsent ?? false };
            var btnSave = DialogHelper.CreatePrimaryButton(isEdit ? "Save Changes" : "Save Customer", 380, 40);
            btnSave.Location = new Point(20, 340);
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
                    EmailAddress = txtEmail.Text.Trim(),
                    EmailConsent = chkEmailConsent.Checked
                };

                var (success, error) = isEdit
                    ? await _apiService.UpdateCustomerWithDetailsAsync(cust)
                    : await _apiService.AddCustomerWithDetailsAsync(cust);
                btnSave.Enabled = true;

                if (success)
                {
                    DialogHelper.ShowSuccess(isEdit ? "Customer details successfully updated." : "Customer successfully added.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                    if (DataChanged != null) await DataChanged();
                }
                else
                {
                    DialogHelper.ShowError(error ?? "Failed to save customer.");
                }
            };

            modal.Controls.AddRange(new Control[] { lblFirst, txtFirst, lblMid, txtMid, lblLast, txtLast, lblEmail, txtEmail, chkEmailConsent, btnSave });
            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
        }
    }
}