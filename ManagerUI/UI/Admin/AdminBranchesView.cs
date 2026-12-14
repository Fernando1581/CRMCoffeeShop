using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin
{
    public class AdminBranchesView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _grid;
        private List<BranchItemClientDto> _branches = new();

        public AdminBranchesView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            bool isSuperAdmin = _apiService.Role.Equals("Super Admin", StringComparison.OrdinalIgnoreCase);
            var tlp = DialogHelper.CreatePageLayout("Branch / Tenant Management", out var toolbar);

            if (isSuperAdmin)
            {
                var btnAdd = DialogHelper.CreatePrimaryButton("+ Add Branch", 150, 38);
                btnAdd.Dock = DockStyle.Right;
                btnAdd.Click += (_, _) => ShowBranchModal(null);
                toolbar.Controls.Add(btnAdd);
            }

            _grid = DialogHelper.CreateCenteredGrid();
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyCode", HeaderText = "Tenant Code", FillWeight = 22 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyName", HeaderText = "Branch Name", FillWeight = 54 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 14 });
            _grid.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colEdit",
                HeaderText = "Edit",
                Text = "✏️",
                UseColumnTextForButtonValue = true,
                FillWeight = 10
            });

            _grid.CellContentClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "colEdit" &&
                    _grid.Rows[e.RowIndex].DataBoundItem is BranchItemClientDto selected)
                {
                    ShowBranchModal(selected);
                }
            };

            tlp.Controls.Add(_grid, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            _branches = await _apiService.GetBranchesListAsync();
            _grid.DataSource = null;
            _grid.DataSource = _branches;
        }

        private void ShowBranchModal(BranchItemClientDto? existing)
        {
            bool isSuperAdmin = _apiService.Role.Equals("Super Admin", StringComparison.OrdinalIgnoreCase);

            using var modal = DialogHelper.CreateStandardModal(
                existing == null ? "Add New Tenant / Branch" : $"Edit Branch: {existing.CompanyCode}",
                430,
                300);

            var lblCode = new Label { Text = "Tenant Code (e.g., TenantD):", Location = new Point(20, 55), AutoSize = true };
            var txtCode = new TextBox
            {
                Location = new Point(20, 77),
                Width = 380,
                Text = existing?.CompanyCode ?? string.Empty,
                ReadOnly = existing != null
            };

            var lblName = new Label { Text = "Branch / Organization Name:", Location = new Point(20, 115), AutoSize = true };
            var txtName = new TextBox
            {
                Location = new Point(20, 137),
                Width = 380,
                Text = existing?.CompanyName ?? string.Empty
            };

            var chkActive = new CheckBox
            {
                Text = "Branch Active",
                Location = new Point(20, 175),
                AutoSize = true,
                Checked = existing?.IsActive ?? true,
                Enabled = isSuperAdmin
            };

            var btnSave = DialogHelper.CreatePrimaryButton(
                existing == null ? "Create Tenant & Branch" : "Save Branch Changes",
                380,
                40);
            btnSave.Location = new Point(20, 212);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtCode.Text) || string.IsNullOrWhiteSpace(txtName.Text))
                {
                    DialogHelper.ShowError("Tenant Code and Branch Name are required.");
                    return;
                }

                btnSave.Enabled = false;
                try
                {
                    await _apiService.SaveBranchItemAsync(new BranchItemClientDto
                    {
                        CompanyId = existing?.CompanyId ?? 0,
                        CompanyCode = txtCode.Text.Trim(),
                        CompanyName = txtName.Text.Trim(),
                        IsActive = chkActive.Checked
                    });

                    DialogHelper.ShowSuccess(existing == null
                        ? $"Tenant '{txtCode.Text.Trim()}' created and initialized."
                        : $"Branch '{txtName.Text.Trim()}' updated.");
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

            modal.Controls.AddRange(new Control[] { lblCode, txtCode, lblName, txtName, chkActive, btnSave });
            modal.ClientSize = new Size(modal.ClientSize.Width, btnSave.Bottom + 20);
            modal.ShowDialog();
        }
    }
}