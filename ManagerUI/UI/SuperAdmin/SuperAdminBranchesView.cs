using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin
{
    public class SuperAdminBranchesView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridBranches;

        public SuperAdminBranchesView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Registered Multi-Tenant Databases (Master DB)", out _);
            _gridBranches = DialogHelper.CreateCenteredGrid();
            _gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyCode", HeaderText = "Tenant Code", FillWeight = 25 });
            _gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CompanyName", HeaderText = "Tenant / Branch Name", FillWeight = 55 });
            _gridBranches.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 20 });

            tlp.Controls.Add(_gridBranches, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync() =>
            _gridBranches.DataSource = await _apiService.GetBranchesAsync();
    }
}