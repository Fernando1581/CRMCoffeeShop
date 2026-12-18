using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin;

public sealed class AdminPhysicalBranchesView : UserControl
{
    private readonly ApiService _api;
    private readonly DataGridView _grid = DialogHelper.CreateCenteredGrid();
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.DimGray };

    public AdminPhysicalBranchesView(ApiService api)
    {
        _api = api;
        Dock = DockStyle.Fill;
        BackColor = DialogHelper.BgColor;

        var layout = DialogHelper.CreatePageLayout("Branch Management", out var toolbar);
        var add = DialogHelper.CreatePrimaryButton("+ Add Physical Branch", 190, 38);
        add.Dock = DockStyle.Right;
        add.Click += async (_, _) => await EditBranchAsync(null);
        toolbar.Controls.Add(_status);
        toolbar.Controls.Add(add);

        _grid.AutoGenerateColumns = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "BranchCode", HeaderText = "Branch Code", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "BranchName", HeaderText = "Branch Name", FillWeight = 20 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Address", HeaderText = "Address", FillWeight = 28 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ContactNumber", HeaderText = "Contact Number", FillWeight = 14 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "BranchManagerName", HeaderText = "Branch Manager", FillWeight = 16 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 8 });
        _grid.Columns.Add(new DataGridViewButtonColumn { Name = "EditBranch", HeaderText = "Edit", Text = "Edit", UseColumnTextForButtonValue = true, FillWeight = 8 });
        _grid.CellContentClick += async (_, e) =>
        {
            if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != "EditBranch") return;
            if (_grid.Rows[e.RowIndex].DataBoundItem is PhysicalBranchClientDto branch)
                await EditBranchAsync(branch);
        };

        layout.Controls.Add(_grid, 0, 2);
        Controls.Add(layout);
    }

    public async Task ReloadAsync()
    {
        try
        {
            _status.Text = "Loading branches...";
            var branches = await _api.GetPhysicalBranchesAsync();
            _grid.DataSource = null;
            _grid.DataSource = branches;
            _status.Text = $"{branches.Count} physical branch(es)";
        }
        catch (Exception ex)
        {
            _status.Text = "Unable to load branches";
            DialogHelper.ShowError(ex.Message);
        }
    }

    private async Task EditBranchAsync(PhysicalBranchClientDto? existing)
    {
        using var modal = DialogHelper.CreateStandardModal(existing == null ? "Add Physical Branch" : "Edit Physical Branch", 540, 410);
        var code = new TextBox { Location = new Point(180, 55), Width = 300, ReadOnly = true, Text = existing?.BranchCode ?? "Automatically assigned after saving" };
        var name = new TextBox { Location = new Point(180, 95), Width = 300, Text = existing?.BranchName ?? string.Empty };
        var address = new TextBox { Location = new Point(180, 135), Width = 300, Text = existing?.Address ?? string.Empty };
        var contact = new TextBox { Location = new Point(180, 175), Width = 300, Text = existing?.ContactNumber ?? string.Empty };
        var manager = new TextBox { Location = new Point(180, 215), Width = 300, Text = existing?.BranchManagerName ?? string.Empty };
        var active = new CheckBox { Text = "Branch is active", Location = new Point(180, 255), AutoSize = true, Checked = existing?.IsActive ?? true };
        void AddLabel(string text, int y) => modal.Controls.Add(new Label { Text = text, Location = new Point(25, y + 3), AutoSize = true });
        AddLabel("Branch Code", 55); AddLabel("Branch Name", 95); AddLabel("Address", 135); AddLabel("Contact Number", 175); AddLabel("Branch Manager", 215);
        var save = DialogHelper.CreatePrimaryButton("Save Branch", 455, 40);
        save.Location = new Point(25, 310);
        save.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(address.Text))
            {
                DialogHelper.ShowError("Branch name and address are required.");
                return;
            }
            save.Enabled = false;
            try
            {
                var result = await _api.SavePhysicalBranchAsync(new PhysicalBranchSaveClientRequest
                {
                    StoreBranchId = existing?.StoreBranchId ?? 0,
                    BranchName = name.Text.Trim(),
                    Address = address.Text.Trim(),
                    ContactNumber = contact.Text.Trim(),
                    BranchManagerName = manager.Text.Trim(),
                    IsActive = active.Checked
                });
                DialogHelper.ShowSuccess($"Branch {result.BranchCode} saved successfully.");
                modal.DialogResult = DialogResult.OK;
                await ReloadAsync();
            }
            catch (Exception ex) { DialogHelper.ShowError(ex.Message); }
            finally { save.Enabled = true; }
        };
        modal.Controls.AddRange(new Control[] { code, name, address, contact, manager, active, save });
        modal.ShowDialog();
    }
}
