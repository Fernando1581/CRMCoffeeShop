using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;

namespace ManagerUI.UI.Shared
{
    public class AuditLogsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridLogs;

        public AuditLogsView(ApiService apiService, string title)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout(title, out _);
            _gridLogs = DialogHelper.CreateCenteredGrid();
            _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerSupportId", HeaderText = "ID", FillWeight = 10 });
            _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 24 });
            _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 16 });
            _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Details", FillWeight = 36 });
            _gridLogs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 14 });

            tlp.Controls.Add(_gridLogs, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            var dash = await _apiService.GetComprehensiveBiDashboardAsync();
            _gridLogs.DataSource = dash.SupportRecords;
        }
    }
}