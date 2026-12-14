using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Staff
{
    public partial class StaffForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;
        private readonly string _tenant;
        private Panel? _pnlMainContent;
        private PurchasesView _purchasesView = null!;
        private PaymentsView _paymentsView = null!;
        private CustomersView _customersView = null!;
        private StaffSupportView _supportView = null!;
        private Label? _lblSyncBadge;
        private Label _lblSubHeader = null!;
        private readonly Color _sidebarColor = Color.FromArgb(92, 58, 33);
        private readonly Color _primaryColor = Color.FromArgb(245, 158, 11);

        public StaffForm() : this("staff_a", "TenantA") { }

        public StaffForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            _tenant = apiService.TenantCode;
            SetupUI();
            _ = RefreshAllAsync();
        }

        public StaffForm(string username, string tenantCode = "TenantA")
            : this(new ApiService(tenantCode, username, "Staff")) { }

        private async Task RefreshAllAsync()
        {
            var sub = await _apiService.GetMySubscriptionAsync(forceRefresh: true);
            if (sub == null || !sub.IsValid)
            {
                DialogHelper.ShowError(
                    $"Subscription Inactive ({sub?.EffectiveStatus ?? "Unassigned"}).\n" +
                    "Please contact your organization administrator or Super Admin.");
                Close();
                return;
            }
            _lblSubHeader.Text = $"STAFF • {_tenant.ToUpper()} ({sub.PlanCode})";
            await _purchasesView.ReloadAsync();
            await _paymentsView.ReloadAsync();
            await _customersView.ReloadAsync();
            await _supportView.ReloadAsync();
            var sync = await _apiService.GetSyncStatusAsync();
            if (_lblSyncBadge != null)
            {
                _lblSyncBadge.Text = sync.IsCloudReachable ? "● Online (Backup Synced)" : "● Local DB Active";
                _lblSyncBadge.ForeColor = sync.IsCloudReachable ? Color.LightGreen : Color.Gold;
            }
        }

        private void SetupUI()
        {
            Text = $"Kopi & Co - Staff Front-Desk Portal ({_user} | {_tenant})";
            DialogHelper.ApplyStandardWindowSize(this);
            BackColor = DialogHelper.BgColor;
            Font = new Font("Segoe UI", 10f);

            var pnlSidebar = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = _sidebarColor };
            Controls.Add(pnlSidebar);

            pnlSidebar.Controls.Add(new PictureBox
            {
                Image = Image.FromFile("Resources/logo.png"),
                Location = new Point(20, 20),
                Size = new Size(50, 50),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            });

            pnlSidebar.Controls.Add(new Label
            {
                Text = "Kopi & Co",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(80, 22),
                Width = 160,
                Height = 30,
                UseMnemonic = false
            });

            _lblSubHeader = new Label
            {
                Text = $"STAFF • {_tenant.ToUpper()}",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = _primaryColor,
                Location = new Point(82, 56),
                AutoSize = true
            };
            pnlSidebar.Controls.Add(_lblSubHeader);

            var btnFirst = DialogHelper.CreateSidebarButton(pnlSidebar, "🛒  Customer Purchases", 120, _sidebarColor, _primaryColor, async (_, _) => { ShowView(_purchasesView); await _purchasesView.ReloadAsync(); }, 50);
            DialogHelper.CreateSidebarButton(pnlSidebar, "💳  Payments", 175, _sidebarColor, _primaryColor, async (_, _) => { ShowView(_paymentsView); await _paymentsView.ReloadAsync(); }, 50);
            DialogHelper.CreateSidebarButton(pnlSidebar, "👥  Customer Records", 230, _sidebarColor, _primaryColor, async (_, _) => { ShowView(_customersView); await _customersView.ReloadAsync(); }, 50);
            DialogHelper.CreateSidebarButton(pnlSidebar, "💬  Customer Support", 285, _sidebarColor, _primaryColor, async (_, _) => { ShowView(_supportView); await _supportView.ReloadAsync(); }, 50);

            _lblSyncBadge = new Label
            {
                Text = "● Local DB Active",
                Dock = DockStyle.Bottom,
                Height = 36,
                ForeColor = Color.LightGreen,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlSidebar.Controls.Add(_lblSyncBadge);

            var btnLogout = new Button
            {
                Text = "🚪 Logout",
                Dock = DockStyle.Bottom,
                Height = 48,
                FlatStyle = FlatStyle.Flat,
                BackColor = _sidebarColor,
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(30, 0, 0, 0)
            };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.Click += (_, _) => Close();
            pnlSidebar.Controls.Add(btnLogout);

            _pnlMainContent = new Panel { Dock = DockStyle.Fill };
            Controls.Add(_pnlMainContent);
            _pnlMainContent.BringToFront();

            _purchasesView = new PurchasesView(_apiService);
            _paymentsView = new PaymentsView(_apiService);
            _customersView = new CustomersView(_apiService);
            _supportView = new StaffSupportView(_apiService);

            _pnlMainContent.Controls.AddRange(new Control[] { _purchasesView, _paymentsView, _customersView, _supportView });
            DialogHelper.ActivateSidebarButton(pnlSidebar, btnFirst, _sidebarColor, _primaryColor);
            ShowView(_purchasesView);
        }

        private void ShowView(UserControl target)
        {
            if (_pnlMainContent == null) return;
            foreach (Control c in _pnlMainContent.Controls)
                c.Visible = c == target;
            target.BringToFront();
        }
    }
}