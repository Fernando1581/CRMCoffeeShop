using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Admin;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin
{
    public partial class SuperAdminForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;

        private Panel _pnlSidebar = null!;
        private Panel? _pnlMainContent;
        private Label _lblSyncBadge = null!;

        private AdminBranchesView _tenantsView = null!;
        private SuperAdminSubscriptionsView _subscriptionsView = null!;
        private AdminAccountsView _adminAccountsView = null!;
        private SuperAdminSettingsView _settingsView = null!;
        private AuditLogsView _auditView = null!;

        private readonly Color _sidebarColor = Color.FromArgb(92, 58, 33);
        private readonly Color _primaryColor = Color.FromArgb(245, 158, 11);

        public SuperAdminForm() : this("superadmin") { }

        public SuperAdminForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            SetupUI();
            _ = RefreshAllAsync();
        }

        public SuperAdminForm(string username)
            : this(new ApiService("ALL", username, "Super Admin")) { }

        private async Task RefreshAllAsync()
        {
            await _tenantsView.ReloadAsync();
            await _subscriptionsView.ReloadAsync();
            await _adminAccountsView.ReloadAsync();
            await _settingsView.ReloadAsync();
            await _auditView.ReloadAsync();

            var sync = await _apiService.GetSyncStatusAsync();
            _lblSyncBadge.Text = sync.IsCloudReachable ? "● Cloud Backup Online" : "● Local Master DB Active";
            _lblSyncBadge.ForeColor = sync.IsCloudReachable ? Color.LightGreen : Color.Gold;
        }

        private void SetupUI()
        {
            Text = $"Kopi & Co - Super Admin Control Center ({_user})";
            DialogHelper.ApplyStandardWindowSize(this);
            BackColor = DialogHelper.BgColor;
            Font = new Font("Segoe UI", 10f);

            _pnlSidebar = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = _sidebarColor };
            Controls.Add(_pnlSidebar);

            var pnlLogoBg = new Panel { Location = new Point(20, 20), Size = new Size(50, 50), BackColor = Color.White };
            try
            {
                pnlLogoBg.Controls.Add(new PictureBox
                {
                    Image = Image.FromFile("Resources/logo.png"),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Dock = DockStyle.Fill,
                    Padding = new Padding(2)
                });
            }
            catch
            {
                pnlLogoBg.Controls.Add(new Label
                {
                    Text = "☕",
                    Font = new Font("Segoe UI", 20f),
                    ForeColor = _primaryColor,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                });
            }
            _pnlSidebar.Controls.Add(pnlLogoBg);

            _pnlSidebar.Controls.Add(new Label
            {
                Text = "Kopi & Co",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(80, 22),
                Width = 160,
                Height = 30,
                UseMnemonic = false
            });

            _pnlSidebar.Controls.Add(new Label
            {
                Text = "SUPER ADMIN • PLATFORM",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = _primaryColor,
                Location = new Point(82, 56),
                AutoSize = true
            });

            var btnFirst = DialogHelper.CreateSidebarButton(
                _pnlSidebar,
                "🏢  Tenants & Branches",
                105,
                _sidebarColor,
                _primaryColor,
                async (_, _) => { ShowView(_tenantsView); await _tenantsView.ReloadAsync(); },
                46);
            btnFirst.UseMnemonic = false;

            var btnSubs = DialogHelper.CreateSidebarButton(
                _pnlSidebar,
                "💳  Subscriptions",
                156,
                _sidebarColor,
                _primaryColor,
                async (_, _) => { ShowView(_subscriptionsView); await _subscriptionsView.ReloadAsync(); },
                46);
            btnSubs.UseMnemonic = false;

            var btnAcc = DialogHelper.CreateSidebarButton(
                _pnlSidebar,
                "👤  Admin Accounts",
                207,
                _sidebarColor,
                _primaryColor,
                async (_, _) => { ShowView(_adminAccountsView); await _adminAccountsView.ReloadAsync(); },
                46);
            btnAcc.UseMnemonic = false;

            var btnSet = DialogHelper.CreateSidebarButton(
                _pnlSidebar,
                "⚙️  System Settings",
                258,
                _sidebarColor,
                _primaryColor,
                async (_, _) => { ShowView(_settingsView); await _settingsView.ReloadAsync(); },
                46);
            btnSet.UseMnemonic = false;

            var btnAud = DialogHelper.CreateSidebarButton(
                _pnlSidebar,
                "📋  Platform Audit Logs",
                309,
                _sidebarColor,
                _primaryColor,
                async (_, _) => { ShowView(_auditView); await _auditView.ReloadAsync(); },
                46);
            btnAud.UseMnemonic = false;

            _lblSyncBadge = new Label
            {
                Text = "● Local Master DB Active",
                Dock = DockStyle.Bottom,
                Height = 34,
                ForeColor = Color.LightGreen,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            _pnlSidebar.Controls.Add(_lblSyncBadge);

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
            _pnlSidebar.Controls.Add(btnLogout);

            _pnlMainContent = new Panel { Dock = DockStyle.Fill };
            Controls.Add(_pnlMainContent);
            _pnlMainContent.BringToFront();

            _tenantsView = new AdminBranchesView(_apiService);
            _subscriptionsView = new SuperAdminSubscriptionsView(_apiService);
            _adminAccountsView = new AdminAccountsView(_apiService, "ALL");
            _settingsView = new SuperAdminSettingsView(_apiService, "ALL");
            _auditView = new AuditLogsView(_apiService, "Platform-Wide Audit Logs");

            _pnlMainContent.Controls.AddRange(new Control[]
            {
                _tenantsView, _subscriptionsView, _adminAccountsView, _settingsView, _auditView
            });

            DialogHelper.ActivateSidebarButton(_pnlSidebar, btnFirst, _sidebarColor, _primaryColor);
            ShowView(_tenantsView);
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