
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin;

public sealed class SuperAdminBranchesView : UserControl
{
    private readonly ApiService _apiService;
    private readonly DataGridView _gridBranches;
    private readonly Label _status;
    private List<PhysicalBranchClientDto> _branches = new();

    public SuperAdminBranchesView(ApiService apiService)
    {
        _apiService = apiService;

        Dock = DockStyle.Fill;
        BackColor = DialogHelper.BgColor;

        var layout = DialogHelper.CreatePageLayout(
            "Physical Branch Management",
            out var toolbar);

        var addButton = DialogHelper.CreatePrimaryButton("+ Add Branch", 145, 38);
        addButton.Dock = DockStyle.Right;
        addButton.Click += async (_, _) => await EditBranchAsync(null);

        toolbar.Controls.Add(addButton);

        _status = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            ForeColor = Color.DimGray,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _gridBranches = DialogHelper.CreateCenteredGrid();
        _gridBranches.AutoGenerateColumns = false;

        _gridBranches.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PhysicalBranchClientDto.BranchCode),
            HeaderText = "Branch Code",
            FillWeight = 15
        });

        _gridBranches.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PhysicalBranchClientDto.BranchName),
            HeaderText = "Branch Name",
            FillWeight = 22
        });

        _gridBranches.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PhysicalBranchClientDto.Address),
            HeaderText = "Address",
            FillWeight = 30
        });

        _gridBranches.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PhysicalBranchClientDto.BranchManagerName),
            HeaderText = "Branch Manager",
            FillWeight = 18
        });

        _gridBranches.Columns.Add(new DataGridViewCheckBoxColumn
        {
            DataPropertyName = nameof(PhysicalBranchClientDto.IsActive),
            HeaderText = "Active",
            FillWeight = 8
        });

        _gridBranches.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "EditBranch",
            HeaderText = "Edit",
            Text = "Edit",
            UseColumnTextForButtonValue = true,
            FillWeight = 7
        });

        _gridBranches.CellContentClick += async (_, e) =>
        {
            if (e.RowIndex < 0 ||
                _gridBranches.Columns[e.ColumnIndex].Name != "EditBranch")
                return;

            if (_gridBranches.Rows[e.RowIndex].DataBoundItem
                is PhysicalBranchClientDto branch)
            {
                await EditBranchAsync(branch);
            }
        };

        layout.Controls.Add(_gridBranches, 0, 2);

        Controls.Add(layout);
        Controls.Add(_status);
    }

    public async Task ReloadAsync()
    {
        _status.Text = "Loading physical branches...";

        try
        {
            _branches = await _apiService.GetPhysicalBranchesAsync()
                ?? new List<PhysicalBranchClientDto>();

            _gridBranches.DataSource = null;
            _gridBranches.DataSource = _branches;

            _status.Text = $"{_branches.Count:N0} physical branch(es)";
        }
        catch (Exception ex)
        {
            _branches = new List<PhysicalBranchClientDto>();
            _gridBranches.DataSource = null;
            _status.Text = "Unable to load branches";

            DialogHelper.ShowError(
                "Unable to load physical branches: " + ex.Message);
        }
    }

    private async Task EditBranchAsync(PhysicalBranchClientDto? existing)
    {
        using var dialog = DialogHelper.CreateStandardModal(
            existing == null ? "Add Physical Branch" : "Edit Physical Branch",
            540,
            410);

        var code = new TextBox
        {
            Location = new Point(180, 55),
            Width = 300,
            ReadOnly = true,
            Text = existing?.BranchCode ?? "Automatically assigned after saving"
        };

        var name = new TextBox
        {
            Location = new Point(180, 95),
            Width = 300,
            Text = existing?.BranchName ?? string.Empty
        };

        var address = new TextBox
        {
            Location = new Point(180, 135),
            Width = 300,
            Text = existing?.Address ?? string.Empty
        };

        var contact = new TextBox
        {
            Location = new Point(180, 175),
            Width = 300,
            Text = existing?.ContactNumber ?? string.Empty
        };

        var manager = new TextBox
        {
            Location = new Point(180, 215),
            Width = 300,
            Text = existing?.BranchManagerName ?? string.Empty
        };

        var active = new CheckBox
        {
            Text = "Branch is active",
            Location = new Point(180, 255),
            AutoSize = true,
            Checked = existing?.IsActive ?? true
        };

        void AddLabel(string text, int y)
        {
            dialog.Controls.Add(new Label
            {
                Text = text,
                Location = new Point(25, y + 3),
                AutoSize = true
            });
        }

        AddLabel("Branch Code", 55);
        AddLabel("Branch Name", 95);
        AddLabel("Address", 135);
        AddLabel("Contact Number", 175);
        AddLabel("Branch Manager", 215);

        var save = DialogHelper.CreatePrimaryButton("Save Branch", 455, 40);
        save.Location = new Point(25, 310);

        save.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) ||
                string.IsNullOrWhiteSpace(address.Text))
            {
                DialogHelper.ShowError(
                    "Branch name and address are required.");
                return;
            }

            save.Enabled = false;

            try
            {
                var result = await _apiService.SavePhysicalBranchAsync(
                    new PhysicalBranchSaveClientRequest
                    {
                        StoreBranchId = existing?.StoreBranchId ?? 0,
                        BranchName = name.Text.Trim(),
                        Address = address.Text.Trim(),
                        ContactNumber = contact.Text.Trim(),
                        BranchManagerName = manager.Text.Trim(),
                        IsActive = active.Checked
                    });

                dialog.DialogResult = DialogResult.OK;
                dialog.Close();

                await ReloadAsync();

                DialogHelper.ShowSuccess(
                    $"Branch {result.BranchCode} saved successfully.");
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError(
                    "Unable to save branch: " + ex.Message);
            }
            finally
            {
                save.Enabled = true;
            }
        };

        dialog.Controls.AddRange(new Control[]
        {
            code,
            name,
            address,
            contact,
            manager,
            active,
            save
        });

        dialog.ShowDialog(FindForm());
    }
}
