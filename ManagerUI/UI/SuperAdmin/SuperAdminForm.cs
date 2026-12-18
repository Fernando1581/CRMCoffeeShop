
using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin;

public partial class SuperAdminForm : Form
{
    private readonly ApiService _apiService;
    private readonly string _user;
    private readonly Panel _pnlSidebar = new() { Dock = DockStyle.Left, Width = 250 };
    private readonly Panel _pnlMainContent = new() { Dock = DockStyle.Fill };
    private readonly Label _lblSyncBadge = new() { Dock = DockStyle.Bottom, Height = 34 };
    private SuperAdminBranchesView _tenantsView = null!;
    private SuperAdminSubscriptionsView _subscriptionsView = null!;
    private SuperAdminAccountsView _adminAccountsView = null!;
    private readonly Color _sidebarColor = Color.FromArgb(92, 58, 33);
    private readonly Color _primaryColor = Color.FromArgb(245, 158, 11);

    public SuperAdminForm() : this("superadmin") { }

    public SuperAdminForm(string username)
        : this(new ApiService("ALL", username, "Super Admin")) { }

    public SuperAdminForm(ApiService apiService)
    {
        _apiService = apiService;
        _user = apiService.Username;
        SetupUI();
        _ = RefreshAllAsync();
    }

    private async Task RefreshAllAsync()
    {
        try
        {
            await _tenantsView.ReloadAsync();
            await _subscriptionsView.ReloadAsync();
            await _adminAccountsView.ReloadAsync();

            var sync = await _apiService.GetSyncStatusAsync();

            _lblSyncBadge.Text = sync.IsCloudReachable
                ? "● Cloud Backup Online"
                : "● Local Master DB Active";

            _lblSyncBadge.ForeColor = sync.IsCloudReachable
                ? Color.LightGreen
                : Color.Gold;
        }
        catch (Exception ex)
        {
            DialogHelper.ShowError("Unable to load Super Admin data: " + ex.Message);
        }
    }

    private void SetupUI()
    {
        Text = $"Kopi & Co - Super Admin Control Center ({_user})";
        DialogHelper.ApplyStandardWindowSize(this);
        BackColor = DialogHelper.BgColor;
        Font = new Font("Segoe UI", 10f);

        _pnlSidebar.BackColor = _sidebarColor;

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
            Location = new Point(80, 22),
            Width = 160,
            Height = 30
        });

        _pnlSidebar.Controls.Add(new Label
        {
            Text = "SUPER ADMIN • PLATFORM",
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            ForeColor = _primaryColor,
            Location = new Point(82, 56),
            AutoSize = true
        });

        _tenantsView = new SuperAdminBranchesView(_apiService);
        _subscriptionsView = new SuperAdminSubscriptionsView(_apiService);
        _adminAccountsView = new SuperAdminAccountsView(_apiService);

        _pnlMainContent.BackColor = DialogHelper.BgColor;
        _pnlMainContent.Controls.AddRange(new Control[]
        {
            _tenantsView,
            _subscriptionsView,
            _adminAccountsView
        });

        Controls.Add(_pnlMainContent);
        _pnlMainContent.BringToFront();

        AddNavigation("🏢  Tenants", 105, async () =>
        {
            ShowView(_tenantsView);
            await _tenantsView.ReloadAsync();
        });

        AddNavigation("👤  Admin Panel", 156, async () =>
        {
            ShowView(_adminAccountsView);
            await _adminAccountsView.ReloadAsync();
        });

        AddNavigation("💳  Subscriptions", 207, async () =>
        {
            ShowView(_subscriptionsView);
            await _subscriptionsView.ReloadAsync();
        });

        _lblSyncBadge.Text = "● Local Master DB Active";
        _lblSyncBadge.ForeColor = Color.Gold;
        _lblSyncBadge.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _lblSyncBadge.TextAlign = ContentAlignment.MiddleCenter;

        _pnlSidebar.Controls.Add(_lblSyncBadge);

        var logout = new Button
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

        logout.FlatAppearance.BorderSize = 0;
        logout.Click += (_, _) => Close();

        _pnlSidebar.Controls.Add(logout);

        ShowView(_tenantsView);
    }

    private void AddNavigation(string text, int top, Func<Task> action)
    {
        var button = DialogHelper.CreateSidebarButton(
            _pnlSidebar,
            text,
            top,
            _sidebarColor,
            _primaryColor,
            async (_, _) => await action(),
            46);

        button.UseMnemonic = false;
    }

    private void ShowView(UserControl target)
    {
        foreach (Control control in _pnlMainContent.Controls)
            control.Visible = control == target;

        target.BringToFront();
    }
}
