using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin
{
    public class SuperAdminAccountsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridAccounts;

        public SuperAdminAccountsView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Global User Accounts (Master DB)", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add System Account", 200, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddAccountModal();
            toolbar.Controls.Add(btnAdd);

            _gridAccounts = DialogHelper.CreateCenteredGrid();
            _gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Username", HeaderText = "Username", FillWeight = 25 });
            _gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Full Name", FillWeight = 30 });
            _gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Role", HeaderText = "Assigned Role", FillWeight = 25 });
            _gridAccounts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenantCode", HeaderText = "Tenant DB", FillWeight = 20 });

            tlp.Controls.Add(_gridAccounts, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync() =>
            _gridAccounts.DataSource = await _apiService.GetAccountsAsync();

        private void ShowAddAccountModal()
        {
            using var modal = DialogHelper.CreateStandardModal("Add System Account", 400, 360);
            var txtUser = new TextBox { PlaceholderText = "Username", Location = new Point(20, 65), Width = 360 };
            var txtFull = new TextBox { PlaceholderText = "Full Name", Location = new Point(20, 105), Width = 360 };
            var cmbRole = new ComboBox { Location = new Point(20, 145), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbRole.Items.AddRange(new object[] { "Admin" });
            cmbRole.SelectedIndex = 0;
            var cmbTenant = new ComboBox { Location = new Point(20, 185), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbTenant.Items.AddRange(new object[] { "TenantA", "TenantB", "TenantC" });
            cmbTenant.SelectedIndex = 0;
            var btnSave = DialogHelper.CreatePrimaryButton("Save Account", 360, 40);
            btnSave.Location = new Point(20, 240);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtUser.Text))
                {
                    DialogHelper.ShowError("Username required.");
                    return;
                }
                if (await _apiService.SaveAccountAsync(new AppUser { Username = txtUser.Text.Trim(), FullName = txtFull.Text.Trim(), Role = cmbRole.Text, TenantCode = cmbTenant.Text, IsActive = true }))
                {
                    DialogHelper.ShowSuccess("User account saved to Master Database.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                }
            };

            modal.Controls.AddRange(new Control[] { txtUser, txtFull, cmbRole, cmbTenant, btnSave });
            modal.ShowDialog();
        }
    }
}