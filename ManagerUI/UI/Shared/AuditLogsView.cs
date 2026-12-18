using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;

namespace ManagerUI.UI.Shared;

public class AuditLogsView : UserControl
{
    private readonly ApiService _apiService;
    private readonly DataGridView _gridLogs;
    private readonly Label _status;

    public AuditLogsView(ApiService apiService, string title)
    {
        _apiService = apiService;
        Dock = DockStyle.Fill;
        BackColor = DialogHelper.BgColor;

        var layout = DialogHelper.CreatePageLayout(title, out var toolbar);
        _status = new Label { AutoSize = true, Text = "", Dock = DockStyle.Left, ForeColor = System.Drawing.Color.DimGray };
        toolbar.Controls.Add(_status);
        _gridLogs = DialogHelper.CreateCenteredGrid();
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "AuditLogId", HeaderText = "Log ID", FillWeight = 8 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EntityType", HeaderText = "Entity", FillWeight = 13 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EntityName", HeaderText = "Record", FillWeight = 19 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Action", HeaderText = "Action", FillWeight = 13 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Reason", HeaderText = "Details", FillWeight = 25 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PerformedBy", HeaderText = "Performed By", FillWeight = 10 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ActorRole", HeaderText = "Role", FillWeight = 6 });
        _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PerformedAt", HeaderText = "Date & Time", FillWeight = 16, DefaultCellStyle = new DataGridViewCellStyle { Format = "yyyy-MM-dd hh:mm tt" } });
        layout.Controls.Add(_gridLogs, 0, 2);
        Controls.Add(layout);
    }

    public async Task ReloadAsync()
    {
        _status.Text = "Loading audit records...";
        try
        {
            var rows = await _apiService.GetTenantAuditLogsAsync();
            _gridLogs.DataSource = null;
            _gridLogs.DataSource = rows;
            _status.Text = $"{rows.Count:N0} audit record(s)";
        }
        catch (Exception ex)
        {
            _gridLogs.DataSource = null;
            _status.Text = "Unable to load audit records";
            DialogHelper.ShowError(ex.Message);
        }
    }
}
