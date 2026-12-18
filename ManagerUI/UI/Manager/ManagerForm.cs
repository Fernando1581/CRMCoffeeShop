
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI.Shared;
using ManagerUI.UI.Staff;
using Microsoft.AspNetCore.SignalR;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ManagerUI.UI.Manager
{
    public partial class ManagerForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;
        private readonly string _tenant;
        private Panel _pnlSidebar = null!;
        private Label _lblSubHeader = null!;
        private Label _lblPlanBadge = null!;
        private Label _lblSyncBadge = null!;
        private Panel? _pnlMainContent;
        private ManagerDashboardViewControl _biView = null!;
        private ManagerEmailCampaignsViewControl _emailCampaignsView = null!;
        private CustomersView _customersView = null!;
        private PurchasesView _purchasesView = null!;
        private PaymentsView _paymentsView = null!;
        private ManagerProductsView _productsView = null!;
        private UserControl _supportView = null!;
        private ManagerRetentionViewControl _retentionView = null!;
        private ManagerReportsView _reportsView = null!;
        private AuditLogsView _auditView = null!;
        private readonly Dictionary<UserControl, Button> _navButtons = new();
        private TenantSubscriptionClientDto? _currentSubscription;
        private readonly Color _sidebarColor = Color.FromArgb(92, 58, 33);
        private readonly Color _primaryColor = Color.FromArgb(245, 158, 11);

        public ManagerForm() : this("manager_a", "TenantA") { }

        public ManagerForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            _tenant = apiService.TenantCode;
            SetupUI();
            _ = InitializePortalAsync();
        }

        public ManagerForm(string username, string tenantCode = "TenantA")
            : this(new ApiService(tenantCode, username, "Manager")) { }

        private async Task InitializePortalAsync()
        {
            try
            {
                var subscription = await _apiService.GetMySubscriptionAsync(forceRefresh: true);

                if (subscription == null || !subscription.IsValid)
                {
                    DialogHelper.ShowError(
                        $"Subscription Inactive ({subscription?.EffectiveStatus ?? "Unassigned"}).\n" +
                        "Please contact your organization administrator or Super Admin.");

                    Close();
                    return;
                }

                _currentSubscription = subscription;
                _lblSubHeader.Text = $"MANAGER • {_tenant.ToUpper()}";
                _lblPlanBadge.Text = $"PLAN: {subscription.PlanCode.ToUpper()}";

                BuildDynamicNavigation(subscription);
                await ReloadAllViewsAsync(subscription);

                var sync = await _apiService.GetSyncStatusAsync();
                _lblSyncBadge.Text = sync.IsCloudReachable
                    ? "● Cloud Backup Connected"
                    : "● Local DB Active";

                _lblSyncBadge.ForeColor = sync.IsCloudReachable
                    ? Color.LightGreen
                    : Color.Gold;
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError(ex.Message);
            }
        }

        private async Task ReloadAllViewsAsync(TenantSubscriptionClientDto? subscription)
        {
            await _biView.ReloadAsync();

            if (subscription?.HasFeature(SubscriptionFeatureKeys.Actions) == true)
                await _emailCampaignsView.ReloadAsync();

            await _customersView.ReloadAsync();
            await _purchasesView.ReloadAsync();
            await _paymentsView.ReloadAsync();
            await _productsView.ReloadAsync();
            await SafeReloadViewAsync(_supportView);

            if (subscription?.HasFeature(SubscriptionFeatureKeys.Actions) == true)
                await _retentionView.ReloadAsync();

            await _auditView.ReloadAsync();

            if (subscription == null ||
                subscription.HasFeature(SubscriptionFeatureKeys.AdvancedReports))
            {
                await _reportsView.ReloadAsync();
            }
        }

        private void SetupUI()
        {
            Text = $"Kopi & Co - Manager Portal ({_user} | {_tenant})";
            DialogHelper.ApplyStandardWindowSize(this);
            BackColor = DialogHelper.BgColor;
            Font = new Font("Segoe UI", 10f);

            _pnlSidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 250,
                BackColor = _sidebarColor
            };

            Controls.Add(_pnlSidebar);

            _pnlSidebar.Controls.Add(new PictureBox
            {
                Image = Image.FromFile("Resources/logo.png"),
                Location = new Point(20, 20),
                Size = new Size(50, 50),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            });

            _pnlSidebar.Controls.Add(new Label
            {
                Text = "Kopi & Co",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(80, 18),
                Width = 162,
                Height = 30,
                UseMnemonic = false
            });

            _lblSubHeader = new Label
            {
                Text = $"MANAGER • {_tenant.ToUpper()}",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = _primaryColor,
                Location = new Point(82, 50),
                Width = 162,
                Height = 15,
                AutoEllipsis = true
            };

            _pnlSidebar.Controls.Add(_lblSubHeader);

            _lblPlanBadge = new Label
            {
                Text = "PLAN: LOADING...",
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(253, 230, 138),
                Location = new Point(82, 66),
                Width = 162,
                Height = 14,
                AutoEllipsis = true
            };

            _pnlSidebar.Controls.Add(_lblPlanBadge);

            _lblSyncBadge = new Label
            {
                Text = "● Local DB Active",
                Dock = DockStyle.Bottom,
                Height = 36,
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

            _pnlMainContent = new Panel
            {
                Dock = DockStyle.Fill
            };

            Controls.Add(_pnlMainContent);
            _pnlMainContent.BringToFront();

            _biView = new ManagerDashboardViewControl(_apiService);
            _emailCampaignsView = new ManagerEmailCampaignsViewControl(_apiService);
            _customersView = new CustomersView(_apiService);
            _purchasesView = new PurchasesView(_apiService);
            _paymentsView = new PaymentsView(_apiService);
            _productsView = new ManagerProductsView(_apiService);
            _supportView = new StaffSupportView(_apiService);
            _retentionView = new ManagerRetentionViewControl(_apiService);
            _reportsView = new ManagerReportsView(_apiService);
            _auditView = new AuditLogsView(_apiService, "Branch Activity & Audit Logs");

            WireDashboardNavigation();

            _pnlMainContent.Controls.AddRange(new Control[]
            {
                _biView,
                _customersView,
                _purchasesView,
                _paymentsView,
                _productsView,
                _supportView,
                _retentionView,
                _reportsView,
                _auditView,
                _emailCampaignsView
            });

            ShowView(_customersView);
        }

        private void WireDashboardNavigation()
        {
            _biView.RefreshAllRequested += async () =>
                await ReloadAllViewsAsync(_currentSubscription);

            _biView.NavigatePurchasesRequested += async () =>
                await NavigateToViewAsync(
                    _purchasesView,
                    () => _purchasesView.ReloadAsync());

            _biView.NavigatePaymentsRequested += async () =>
                await NavigateToViewAsync(
                    _paymentsView,
                    () => _paymentsView.ReloadAsync());

            _biView.NavigateProductsRequested += async () =>
                await NavigateToViewAsync(
                    _productsView,
                    () => _productsView.ReloadAsync());

            _biView.NavigateTicketsRequested += async () =>
                await NavigateToViewAsync(
                    _supportView,
                    () => SafeReloadViewAsync(_supportView));

            _biView.NavigateRetentionTabRequested += async tabIndex =>
            {
                if (_currentSubscription?.HasFeature(
                    SubscriptionFeatureKeys.Actions) != true)
                {
                    DialogHelper.ShowError(
                        "Your current subscription does not include Actions.");

                    return;
                }

                await NavigateToViewAsync(_retentionView, async () =>
                {
                    await _retentionView.ReloadAsync();
                    _retentionView.SelectSegmentTab(tabIndex);
                });
            };
        }

        private async Task NavigateToViewAsync(
            UserControl target,
            Func<Task> reloadAction)
        {
            if (_navButtons.TryGetValue(target, out var navBtn))
            {
                DialogHelper.ActivateSidebarButton(
                    _pnlSidebar,
                    navBtn,
                    _sidebarColor,
                    _primaryColor);
            }

            ShowView(target);
            await reloadAction();
        }

        private void BuildDynamicNavigation(TenantSubscriptionClientDto subscription)
        {
            _navButtons.Clear();

            var navItems = new List<(string Label, UserControl View, Func<Task> OnOpen)>();

            navItems.Add((
                "🏠  Manager Dashboard",
                _biView,
                async () =>
                {
                    ShowView(_biView);
                    await _biView.ReloadAsync();
                }
            ));

            if (subscription.HasFeature(SubscriptionFeatureKeys.Actions))
            {
                navItems.Add((
                    "✉️  Email Campaign",
                    _emailCampaignsView,
                    async () =>
                    {
                        ShowView(_emailCampaignsView);
                        await _emailCampaignsView.ReloadAsync();
                    }
                ));
            }

            navItems.Add((
                "👥  Customer Records",
                _customersView,
                async () =>
                {
                    ShowView(_customersView);
                    await _customersView.ReloadAsync();
                }
            ));

            navItems.Add((
                "🛒  Customer Purchases",
                _purchasesView,
                async () =>
                {
                    ShowView(_purchasesView);
                    await _purchasesView.ReloadAsync();
                }
            ));

            navItems.Add((
                "💳  Payments",
                _paymentsView,
                async () =>
                {
                    ShowView(_paymentsView);
                    await _paymentsView.ReloadAsync();
                }
            ));

            navItems.Add((
                "☕  Products Catalog",
                _productsView,
                async () =>
                {
                    ShowView(_productsView);
                    await _productsView.ReloadAsync();
                }
            ));

            navItems.Add((
                "💬  Customer Support",
                _supportView,
                async () =>
                {
                    ShowView(_supportView);
                    await SafeReloadViewAsync(_supportView);
                }
            ));

            if (subscription.HasFeature(SubscriptionFeatureKeys.Actions))
            {
                navItems.Add((
                    "🎁  Customer Retention & Promotions",
                    _retentionView,
                    async () =>
                    {
                        ShowView(_retentionView);
                        await _retentionView.ReloadAsync();
                    }
                ));
            }

            if (subscription.HasFeature(SubscriptionFeatureKeys.AdvancedReports))
            {
                navItems.Add((
                    "📈  Reports Center",
                    _reportsView,
                    async () =>
                    {
                        ShowView(_reportsView);
                        await _reportsView.ReloadAsync();
                    }
                ));
            }

            navItems.Add((
                "📋  Audit Logs",
                _auditView,
                async () =>
                {
                    ShowView(_auditView);
                    await _auditView.ReloadAsync();
                }
            ));

            int top = 96;
            Button? firstBtn = null;
            UserControl? defaultView = null;

            foreach (var item in navItems)
            {
                var captured = item;

                var btn = DialogHelper.CreateSidebarButton(
                    _pnlSidebar,
                    captured.Label,
                    top,
                    _sidebarColor,
                    _primaryColor,
                    async (_, _) =>
                    {
                        try
                        {
                            await captured.OnOpen();
                        }
                        catch (Exception ex)
                        {
                            DialogHelper.ShowError(ex.Message);
                        }
                    },
                    42);

                btn.UseMnemonic = false;
                _navButtons[captured.View] = btn;

                if (firstBtn == null)
                {
                    firstBtn = btn;
                    defaultView = captured.View;
                }

                top += 45;
            }

            if (firstBtn != null && defaultView != null)
            {
                DialogHelper.ActivateSidebarButton(
                    _pnlSidebar,
                    firstBtn,
                    _sidebarColor,
                    _primaryColor);

                ShowView(defaultView);
            }
        }

        private void ShowView(UserControl target)
        {
            if (_pnlMainContent == null)
                return;

            foreach (Control control in _pnlMainContent.Controls)
                control.Visible = control == target;

            target.BringToFront();
        }

        private static async Task SafeReloadViewAsync(UserControl view)
        {
            var methods = view.GetType()
                .GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .Where(method =>
                    method.Name.Equals(
                        "ReloadAsync",
                        StringComparison.OrdinalIgnoreCase))
                .OrderBy(method => method.GetParameters().Length)
                .ToList();

            foreach (var method in methods)
            {
                var parameters = method.GetParameters();

                if (parameters.All(parameter => parameter.IsOptional))
                {
                    var args = parameters.Length == 0
                        ? null
                        : parameters.Select(parameter => parameter.DefaultValue).ToArray();

                    if (method.Invoke(view, args) is Task task)
                    {
                        await task;
                        return;
                    }
                }
            }
        }
    }
}
