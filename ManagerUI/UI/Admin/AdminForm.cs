using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin
{
    public partial class AdminForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;
        private readonly string _tenant;

        private Panel _pnlSidebar = null!;
        private Label _lblSubHeader = null!;
        private Panel? _pnlMainContent;

        private CustomersView _customersView = null!;
        private PurchasesView _purchasesView = null!;
        private PaymentsView _paymentsView = null!;
        private AdminPromotionsView _promotionsView = null!;
        private AdminBranchesView _branchesView = null!;
        private AdminRoomsView _roomsView = null!;
        private AdminAccountsView _accountsView = null!;
        private AdminReportsViewControl _reportsView = null!;
        private AuditLogsView _auditView = null!;

        private readonly Color _sidebarColor = Color.FromArgb(92, 58, 33);
        private readonly Color _primaryColor = Color.FromArgb(245, 158, 11);

        public AdminForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            _tenant = apiService.TenantCode;
            SetupUI();
            _ = InitializePortalAsync();
        }

        public AdminForm(string username, string tenantCode = "TenantA")
            : this(new ApiService(tenantCode, username, "Admin")) { }

        private async Task InitializePortalAsync()
        {
            var sub = await _apiService.GetMySubscriptionAsync(forceRefresh: true);
            if (sub == null || !sub.IsValid)
            {
                DialogHelper.ShowError(
                    $"Subscription Inactive ({sub?.EffectiveStatus ?? "Unassigned"}).\n" +
                    "Please contact your Super Admin to activate or renew your subscription.");
                Close();
                return;
            }

            _lblSubHeader.Text = $"ADMIN • {_tenant.ToUpper()} ({sub.PlanCode})";
            BuildDynamicNavigation(sub);

            await _customersView.ReloadAsync();
            await _purchasesView.ReloadAsync();
            await _paymentsView.ReloadAsync();
            await _promotionsView.ReloadAsync();
            await _accountsView.ReloadAsync();
            await _auditView.ReloadAsync();

            if (sub.HasFeature(SubscriptionFeatureKeys.BranchManagement))
                await _branchesView.ReloadAsync();

            if (sub.HasFeature(SubscriptionFeatureKeys.FunctionRooms))
                await _roomsView.ReloadAsync();

            if (sub.HasFeature(SubscriptionFeatureKeys.AdvancedReports))
                await _reportsView.ReloadAsync();
        }

        private void SetupUI()
        {
            Text = $"Kopi & Co - Admin Portal ({_user} | {_tenant})";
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

            _lblSubHeader = new Label
            {
                Text = $"ADMIN • {_tenant.ToUpper()}",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = _primaryColor,
                Location = new Point(82, 56),
                AutoSize = true
            };
            _pnlSidebar.Controls.Add(_lblSubHeader);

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

            _customersView = new CustomersView(_apiService);
            _purchasesView = new PurchasesView(_apiService);
            _paymentsView = new PaymentsView(_apiService);
            _promotionsView = new AdminPromotionsView(_apiService);
            _branchesView = new AdminBranchesView(_apiService);
            _roomsView = new AdminRoomsView(_apiService);
            _accountsView = new AdminAccountsView(_apiService, _tenant);
            _reportsView = new AdminReportsViewControl(_apiService);
            _auditView = new AuditLogsView(_apiService, "Branch Support & Activity Logs");

            _pnlMainContent.Controls.AddRange(new Control[]
            {
                _customersView, _purchasesView, _paymentsView, _promotionsView,
                _branchesView, _roomsView, _accountsView, _reportsView, _auditView
            });

            ShowView(_customersView);
        }

        private void BuildDynamicNavigation(TenantSubscriptionClientDto sub)
        {
            var navItems = new List<(string Label, Func<Task> OnOpen)>
            {
                ("👥  Customer Records", async () => { ShowView(_customersView); await _customersView.ReloadAsync(); }),
                ("🛒  Customer Purchases", async () => { ShowView(_purchasesView); await _purchasesView.ReloadAsync(); }),
                ("💳  Payments", async () => { ShowView(_paymentsView); await _paymentsView.ReloadAsync(); }),
                ("🏷️  Promotions & Rewards", async () => { ShowView(_promotionsView); await _promotionsView.ReloadAsync(); })
            };

            if (sub.HasFeature(SubscriptionFeatureKeys.BranchManagement))
            {
                navItems.Add(("🏢  Branch Management", async () => { ShowView(_branchesView); await _branchesView.ReloadAsync(); }));
            }

            if (sub.HasFeature(SubscriptionFeatureKeys.FunctionRooms))
            {
                navItems.Add(("🚪  Function Rooms", async () => { ShowView(_roomsView); await _roomsView.ReloadAsync(); }));
            }

            navItems.Add(("👤  Manage Accounts", async () => { ShowView(_accountsView); await _accountsView.ReloadAsync(); }));

            if (sub.HasFeature(SubscriptionFeatureKeys.AdvancedReports))
            {
                navItems.Add(("📈  Reports Center", async () => { ShowView(_reportsView); await _reportsView.ReloadAsync(); }));
            }

            navItems.Add(("📋  Audit Logs", async () => { ShowView(_auditView); await _auditView.ReloadAsync(); }));

            int top = 100;
            Button? firstBtn = null;
            foreach (var item in navItems)
            {
                var btn = DialogHelper.CreateSidebarButton(
                    _pnlSidebar,
                    item.Label,
                    top,
                    _sidebarColor,
                    _primaryColor,
                    async (_, _) => await item.OnOpen(),
                    44);
                btn.UseMnemonic = false;
                firstBtn ??= btn;
                top += 48;
            }

            if (firstBtn != null)
            {
                DialogHelper.ActivateSidebarButton(_pnlSidebar, firstBtn, _sidebarColor, _primaryColor);
            }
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