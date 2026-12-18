using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin;

public sealed class AdminBranchesView : UserControl
{
    private readonly ApiService _api;
    private readonly DataGridView _grid;
    private readonly Label _status;
    private List<StoreBranchClientDto> _branches = new();

    public AdminBranchesView(ApiService api)
    {
        _api = api; Dock = DockStyle.Fill; BackColor = DialogHelper.BgColor;
        var layout = DialogHelper.CreatePageLayout("Physical Branch Management", out var toolbar);
        var add = DialogHelper.CreatePrimaryButton("+ Add Branch", 145, 38);
        add.Dock = DockStyle.Right; add.Click += async (_, _) => await ShowBranchDialogAsync(null); toolbar.Controls.Add(add);
        _status = new Label { Dock = DockStyle.Bottom, Height = 28, ForeColor = Color.DimGray, TextAlign = ContentAlignment.MiddleLeft };
        _grid = DialogHelper.CreateCenteredGrid();
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StoreBranchClientDto.BranchCode), HeaderText = "Branch Code", FillWeight = 15 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StoreBranchClientDto.BranchName), HeaderText = "Branch Name", FillWeight = 22 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StoreBranchClientDto.Address), HeaderText = "Address", FillWeight = 30 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(StoreBranchClientDto.BranchManagerName), HeaderText = "Branch Manager", FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(StoreBranchClientDto.IsActive), HeaderText = "Active", FillWeight = 8 });
        _grid.Columns.Add(new DataGridViewButtonColumn { Name = "EditBranch", HeaderText = "Edit", Text = "Edit", UseColumnTextForButtonValue = true, FillWeight = 7 });
        _grid.CellContentClick += async (_, e) =>
        {
            if (e.RowIndex < 0 || _grid.Columns[e.ColumnIndex].Name != "EditBranch") return;
            if (_grid.Rows[e.RowIndex].DataBoundItem is StoreBranchClientDto item) await ShowBranchDialogAsync(item);
        };
        layout.Controls.Add(_grid, 0, 2); Controls.Add(layout); Controls.Add(_status);
    }

    public async Task ReloadAsync()
    {
        _status.Text = "Loading physical branches...";
        try { _branches = await _api.GetStoreBranchesAsync() ?? new(); _grid.DataSource = null; _grid.DataSource = _branches; _status.Text = $"{_branches.Count:N0} physical branch(es)"; }
        catch (Exception ex) { _branches = new(); _grid.DataSource = null; _status.Text = "Unable to load branches"; DialogHelper.ShowError(ex.Message); }
    }

    private async Task ShowBranchDialogAsync(StoreBranchClientDto? current)
    {
        using var dialog = DialogHelper.CreateStandardModal(current == null ? "Add Physical Branch" : "Edit Physical Branch", 520, 390);
        Label MakeLabel(string text, int y) => new() { Text = text, Location = new Point(20, y), AutoSize = true };
        TextBox MakeText(string value, int y, bool readOnly = false) => new() { Text = value, Location = new Point(180, y - 3), Width = 300, ReadOnly = readOnly };
        var code = MakeText(current?.BranchCode ?? string.Empty, 58, current != null);
        var name = MakeText(current?.BranchName ?? string.Empty, 98);
        var address = MakeText(current?.Address ?? string.Empty, 138);
        var phone = MakeText(current?.ContactNumber ?? string.Empty, 178);
        var manager = MakeText(current?.BranchManagerName ?? string.Empty, 218);
        var active = new CheckBox { Text = "Branch is active", Checked = current?.IsActive ?? true, Location = new Point(180, 250), AutoSize = true };
        var save = DialogHelper.CreatePrimaryButton("Save Branch", 460, 40); save.Location = new Point(20, 300);
        dialog.Controls.AddRange(new Control[] { MakeLabel("Branch Code", 58), code, MakeLabel("Branch Name", 98), name, MakeLabel("Address", 138), address, MakeLabel("Contact Number", 178), phone, MakeLabel("Branch Manager", 218), manager, active, save });
        save.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(code.Text) || string.IsNullOrWhiteSpace(name.Text)) { DialogHelper.ShowError("Branch code and branch name are required."); return; }
            save.Enabled = false;
            try
            {
                await _api.SaveStoreBranchAsync(new StoreBranchClientDto { StoreBranchId = current?.StoreBranchId ?? 0, BranchCode = code.Text.Trim(), BranchName = name.Text.Trim(), Address = address.Text.Trim(), ContactNumber = phone.Text.Trim(), BranchManagerName = manager.Text.Trim(), IsActive = active.Checked });
                dialog.DialogResult = DialogResult.OK; dialog.Close(); await ReloadAsync(); DialogHelper.ShowSuccess("Physical branch saved.");
            }
            catch (Exception ex) { DialogHelper.ShowError(ex.Message); }
            finally { save.Enabled = true; }
        };
        dialog.ShowDialog(FindForm());
    }
}
