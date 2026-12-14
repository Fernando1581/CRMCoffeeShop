using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin
{
    public class AdminAccountsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly string _tenantScope;
        private readonly DataGridView _grid;
        private List<AccountItemClientDto> _accounts = new();

        public AdminAccountsView(ApiService apiService, string tenantScope = "TenantA")
        {
            _apiService = apiService;
            _tenantScope = tenantScope;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Manage User Accounts", out var toolbar);

            var btnAdd = DialogHelper.CreatePrimaryButton("+ Add Account", 150, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += async (_, _) => await ShowAccountModalAsync(null);
            toolbar.Controls.Add(btnAdd);

            _grid = DialogHelper.CreateCenteredGrid();
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Username", HeaderText = "Username", FillWeight = 20 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FullName", HeaderText = "Full Name", FillWeight = 28 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Role", HeaderText = "Role", FillWeight = 16 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenantCode", HeaderText = "Tenant", FillWeight = 14 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 10 });
            _grid.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colEdit",
                HeaderText = "Edit",
                Text = "✏️",
                UseColumnTextForButtonValue = true,
                FillWeight = 6
            });
            _grid.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colDelete",
                HeaderText = "Delete",
                Text = "🗑️",
                UseColumnTextForButtonValue = true,
                FillWeight = 6
            });

            _grid.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].DataBoundItem is not AccountItemClientDto selected)
                    return;

                var colName = _grid.Columns[e.ColumnIndex].Name;
                if (colName == "colEdit")
                    await ShowAccountModalAsync(selected);
                else if (colName == "colDelete")
                    await DeleteAccountAsync(selected);
            };

            tlp.Controls.Add(_grid, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            _accounts = await _apiService.GetAccountsListAsync();
            _grid.DataSource = null;
            _grid.DataSource = _accounts;
        }

        private async Task DeleteAccountAsync(AccountItemClientDto selected)
        {
            if (MessageBox.Show(
                    $"Are you sure you want to delete account '{selected.Username}'?",
                    "Confirm Delete",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                await _apiService.DeleteAccountItemAsync(selected.AppUserId);
                DialogHelper.ShowSuccess($"Account '{selected.Username}' deleted.");
                await ReloadAsync();
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError(ex.Message);
            }
        }

        private async Task ShowAccountModalAsync(AccountItemClientDto? existing)
        {
            bool isSuperAdmin = _apiService.Role.Equals("Super Admin", StringComparison.OrdinalIgnoreCase);
            List<BranchItemClientDto> branches = new();
            if (isSuperAdmin)
            {
                try { branches = await _apiService.GetBranchesListAsync(); } catch { }
            }

            using var modal = DialogHelper.CreateStandardModal(
                existing == null ? "Add New Account" : $"Edit Account: {existing.Username}",
                440,
                420);

            var lblUser = new Label { Text = "Username:", Location = new Point(20, 55), AutoSize = true };
            var txtUser = new TextBox
            {
                Location = new Point(20, 77),
                Width = 390,
                Text = existing?.Username ?? string.Empty,
                ReadOnly = existing != null
            };

            var lblName = new Label { Text = "Full Name:", Location = new Point(20, 112), AutoSize = true };
            var txtName = new TextBox
            {
                Location = new Point(20, 134),
                Width = 390,
                Text = existing?.FullName ?? string.Empty
            };

            var lblRole = new Label { Text = "Role:", Location = new Point(20, 169), AutoSize = true };
            var cmbRole = new ComboBox { Location = new Point(20, 191), Width = 185, DropDownStyle = ComboBoxStyle.DropDownList };
            if (isSuperAdmin)
            {
                cmbRole.Items.Add("Admin");
                cmbRole.SelectedIndex = 0;
            }
            else
            {
                cmbRole.Items.AddRange(new object[] { "Manager", "Staff" });
                cmbRole.SelectedItem = existing != null && cmbRole.Items.Contains(existing.Role) ? existing.Role : "Staff";
            }

            var lblTenant = new Label { Text = "Tenant:", Location = new Point(225, 169), AutoSize = true };
            var cmbTenant = new ComboBox { Location = new Point(225, 191), Width = 185, DropDownStyle = ComboBoxStyle.DropDownList };
            if (isSuperAdmin)
            {
                foreach (var b in branches)
                    cmbTenant.Items.Add(b.CompanyCode);
                if (!string.IsNullOrWhiteSpace(existing?.TenantCode) && !cmbTenant.Items.Contains(existing.TenantCode))
                    cmbTenant.Items.Add(existing.TenantCode);
                if (cmbTenant.Items.Count > 0)
                    cmbTenant.SelectedItem = existing?.TenantCode ?? cmbTenant.Items[0];
            }
            else
            {
                var scoped = string.IsNullOrWhiteSpace(_tenantScope) || _tenantScope == "ALL"
                    ? _apiService.TenantCode
                    : _tenantScope;
                cmbTenant.Items.Add(scoped);
                cmbTenant.SelectedIndex = 0;
                cmbTenant.Enabled = false;
            }

            var lblPass = new Label
            {
                Text = existing == null ? "Password:" : "New Password (leave blank to keep current):",
                Location = new Point(20, 228),
                AutoSize = true
            };
            var txtPass = new TextBox
            {
                Location = new Point(20, 250),
                Width = 390,
                UseSystemPasswordChar = true
            };

            var chkActive = new CheckBox
            {
                Text = "Account Active",
                Location = new Point(20, 286),
                AutoSize = true,
                Checked = existing?.IsActive ?? true,
                Enabled = existing != null
            };

            var btnSave = DialogHelper.CreatePrimaryButton(
                existing == null ? "Create Account" : "Save Account Changes",
                390,
                40);
            btnSave.Location = new Point(20, 322);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtUser.Text) || string.IsNullOrWhiteSpace(txtName.Text))
                {
                    DialogHelper.ShowError("Username and Full Name are required.");
                    return;
                }

                if (existing == null && string.IsNullOrWhiteSpace(txtPass.Text))
                {
                    DialogHelper.ShowError("Password is required for a new account.");
                    return;
                }

                btnSave.Enabled = false;
                try
                {
                    if (existing == null)
                    {
                        await _apiService.CreateAccountItemAsync(new AccountSaveClientRequest
                        {
                            Username = txtUser.Text.Trim(),
                            FullName = txtName.Text.Trim(),
                            Password = txtPass.Text,
                            Role = cmbRole.Text,
                            TenantCode = cmbTenant.Text,
                            IsActive = true
                        });
                        DialogHelper.ShowSuccess($"Account '{txtUser.Text.Trim()}' created.");
                    }
                    else
                    {
                        await _apiService.UpdateAccountItemAsync(existing.AppUserId, new AccountSaveClientRequest
                        {
                            Username = existing.Username,
                            FullName = txtName.Text.Trim(),
                            NewPassword = string.IsNullOrWhiteSpace(txtPass.Text) ? null : txtPass.Text,
                            Role = cmbRole.Text,
                            TenantCode = cmbTenant.Text,
                            IsActive = chkActive.Checked
                        });
                        DialogHelper.ShowSuccess($"Account '{existing.Username}' updated.");
                    }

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
                lblUser, txtUser, lblName, txtName, lblRole, cmbRole,
                lblTenant, cmbTenant, lblPass, txtPass, chkActive, btnSave
            });
            modal.ClientSize = new Size(modal.ClientSize.Width, btnSave.Bottom + 20);
            modal.ShowDialog();
        }
    }
}