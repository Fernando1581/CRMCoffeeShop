using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Manager
{
    public class ManagerDashboardViewControl : UserControl
    {
        // Light Coffee Shop Palette
        private static readonly Color BgCanvas = DialogHelper.BgColor;
        private static readonly Color SurfaceCard = Color.White;
        private static readonly Color SurfaceCardHover = Color.FromArgb(254, 250, 242);
        private static readonly Color SurfaceInset = Color.FromArgb(252, 249, 244);
        private static readonly Color BorderWarm = Color.FromArgb(228, 218, 205);
        private static readonly Color CoffeeDark = Color.FromArgb(92, 58, 33);
        private static readonly Color CoffeeMuted = Color.FromArgb(120, 98, 82);
        private static readonly Color AccentGold = Color.FromArgb(245, 158, 11);
        private static readonly Color AccentCaramel = Color.FromArgb(217, 119, 6);
        private static readonly Color AccentEmerald = Color.FromArgb(22, 163, 74);
        private static readonly Color AccentSky = Color.FromArgb(2, 132, 199);
        private static readonly Color AccentCoral = Color.FromArgb(220, 38, 38);

        private readonly ApiService _apiService;
        private readonly Panel _pnlDashboardView;
        private readonly Panel _pnlScrollHost;
        private readonly TableLayoutPanel _tlpKpis;
        private readonly TableLayoutPanel _tlpCharts;
        private readonly Panel[] _kpiCards = new Panel[4];
        private readonly Panel[] _graphCards = new Panel[6];

        private readonly Label _lblKpi1, _lblKpi2, _lblKpi3, _lblKpi4;
        private readonly Label _lblStatus;
        private readonly Button _btnRefresh;
        private readonly Panel[] _chartCanvases = new Panel[6];
        private readonly ToolTip _chartToolTip = new();

        private readonly Panel _pnlDrilldownView;
        private readonly Label _lblDrillTitle;
        private readonly Label _lblDrillSubtitle;
        private readonly Label _lblDrillBanner;
        private readonly TextBox _txtDrillSearch;
        private readonly Button _btnOpenFullModule;
        private readonly DataGridView _gridDrilldown;
        private readonly Label _lblDrillEmpty;

        private DataTable _drilldownSourceTable = new();
        private Func<Task>? _currentFullModuleAction;
        private string _lastTooltipText = string.Empty;
        private decimal _kpiRevenue;
        private decimal _kpiRetentionRate;
        private int _kpiVipCustomerCount;
        private int _kpiInactiveCustomerCount;
        private int _kpiTotalCustomerCount;
        private int _inactiveThresholdDays = 30;

        private List<(int Year, int Month, string Label, decimal Value)> _monthlySalesSeries = new();
        private List<(int ProductId, string Label, decimal Value)> _topProductsSeries = new();
        private List<(string Label, decimal Value, Color Color)> _segmentSeries = new();
        private List<(string Label, decimal Value)> _topSpendersSeries = new();
        private List<(string Label, decimal Value)> _paymentMethodSeries = new();
        private List<(string Label, decimal Value)> _supportTypeSeries = new();

        private List<PurchaseDrillRow> _purchaseRows = new();
        private List<PaymentDrillRow> _paymentRows = new();
        private List<ProductDrillRow> _productRows = new();
        private List<CustomerDrillRow> _customerRows = new();
        private List<SupportDrillRow> _supportRows = new();

        private readonly List<(RectangleF Bounds, int Year, int Month, string Label)> _monthlyHitTargets = new();
        private readonly List<(RectangleF Bounds, int ProductId, string ProductName)> _topProductHitTargets = new();
        private RectangleF _segmentPieRect = RectangleF.Empty;
        private readonly List<(float StartAngle, float SweepAngle, RectangleF LegendBounds, string SegmentLabel)> _segmentHitTargets = new();
        private readonly List<(RectangleF Bounds, string CustomerName)> _topSpenderHitTargets = new();
        private readonly List<(RectangleF Bounds, string Method)> _paymentMethodHitTargets = new();
        private readonly List<(RectangleF Bounds, string TicketType)> _supportTypeHitTargets = new();

        public event Func<Task>? RefreshAllRequested;
        public event Func<Task>? NavigatePurchasesRequested;
        public event Func<Task>? NavigatePaymentsRequested;
        public event Func<Task>? NavigateProductsRequested;
        public event Func<Task>? NavigateTicketsRequested;
        public event Func<int, Task>? NavigateRetentionTabRequested;

        public ManagerDashboardViewControl(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = BgCanvas;

            // ============================================================
            // MAIN VERTICAL DASHBOARD VIEW
            // ============================================================
            _pnlDashboardView = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgCanvas,
                Padding = new Padding(26, 20, 26, 20)
            };

            var headerBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                Padding = new Padding(0, 0, 0, 8)
            };

            var pnlHeaderTitles = new Panel { Dock = DockStyle.Fill };
            var lblTitle = new Label
            {
                Text = "Manager Dashboard",
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                ForeColor = CoffeeDark,
                Dock = DockStyle.Top,
                Height = 34,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            var lblPageDesc = new Label
            {
                Text = "Monitor branch revenue, customer retention segments, top-selling products, and support activity.",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = CoffeeMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopLeft,
                UseMnemonic = false
            };
            pnlHeaderTitles.Controls.Add(lblPageDesc);
            pnlHeaderTitles.Controls.Add(lblTitle);

            var pnlHeaderActions = new Panel
            {
                Dock = DockStyle.Right,
                Width = 360,
                Padding = new Padding(0, 6, 0, 10)
            };

            _btnRefresh = CreateCompactActionButton("↻ Refresh Data", CoffeeDark, Color.White, 132, 34);
            _btnRefresh.Dock = DockStyle.Right;
            _btnRefresh.Click += async (_, _) =>
            {
                if (RefreshAllRequested != null) await RefreshAllRequested();
                else await ReloadAsync();
            };

            _lblStatus = new Label
            {
                Text = string.Empty,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = CoffeeMuted,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 12, 0),
                UseMnemonic = false
            };

            pnlHeaderActions.Controls.Add(_lblStatus);
            pnlHeaderActions.Controls.Add(_btnRefresh);

            headerBar.Controls.Add(pnlHeaderTitles);
            headerBar.Controls.Add(pnlHeaderActions);

            _pnlScrollHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = BgCanvas,
                Padding = new Padding(0, 4, 6, 12)
            };

            var stackContent = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = BgCanvas
            };

            // 1) KPI Section
            _tlpKpis = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 118,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = BgCanvas,
                Margin = new Padding(0, 0, 0, 14)
            };
            for (int i = 0; i < 4; i++)
                _tlpKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            _kpiCards[0] = CreateKpiCard(
                "TOTAL REVENUE",
                "View revenue analysis →",
                AccentEmerald,
                out _lblKpi1,
                () => { ShowKpiAnalysis(0); return Task.CompletedTask; });

            _kpiCards[1] = CreateKpiCard(
                "RETENTION RATE",
                "View retention analysis →",
                AccentGold,
                out _lblKpi2,
                () => { ShowKpiAnalysis(1); return Task.CompletedTask; });

            _kpiCards[2] = CreateKpiCard(
                "VIP / LOYAL CUSTOMERS",
                "View VIP customer analysis →",
                AccentCaramel,
                out _lblKpi3,
                () => { ShowKpiAnalysis(2); return Task.CompletedTask; });

            _kpiCards[3] = CreateKpiCard(
                "INACTIVE CUSTOMERS",
                "View inactive customer analysis →",
                AccentCoral,
                out _lblKpi4,
                () => { ShowKpiAnalysis(3); return Task.CompletedTask; });

            for (int i = 0; i < 4; i++)
                _tlpKpis.Controls.Add(_kpiCards[i], i, 0);

            var lblSectionHint = new Label
            {
                Text = "Analytics & Customer Insights  •  Click any KPI card or graph to open its analysis",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = CoffeeDark,
                Dock = DockStyle.Top,
                Height = 30,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            // 2) Balanced 2-Column x 3-Row Chart Grid
            _tlpCharts = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 1090,
                ColumnCount = 2,
                RowCount = 3,
                BackColor = BgCanvas,
                Margin = new Padding(0, 4, 0, 0)
            };
            _tlpCharts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _tlpCharts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _tlpCharts.RowStyles.Add(new RowStyle(SizeType.Absolute, 360f));
            _tlpCharts.RowStyles.Add(new RowStyle(SizeType.Absolute, 360f));
            _tlpCharts.RowStyles.Add(new RowStyle(SizeType.Absolute, 360f));

            _graphCards[0] = CreateGraphCard(
                0,
                "Monthly Sales Revenue Trend",
                "Click the graph or its card to view the monthly revenue analysis.",
                DrawMonthlySalesTrend,
                HandleMonthlySalesChartClick,
                GetMonthlySalesHoverText,
                () => ShowGraphAnalysis(0));

            _graphCards[1] = CreateGraphCard(
                1,
                "Top 5 Best-Selling Products",
                "Click the graph or its card to analyze the top-selling products.",
                DrawTopProductsChart,
                HandleTopProductsChartClick,
                GetTopProductsHoverText,
                () => ShowGraphAnalysis(1));

            _graphCards[2] = CreateGraphCard(
                2,
                "Customer Retention Segments",
                "Click the graph or its card to analyze the customer segment distribution.",
                DrawCustomerSegmentsPie,
                HandleCustomerSegmentChartClick,
                GetSegmentHoverText,
                () => ShowGraphAnalysis(2));

            _graphCards[3] = CreateGraphCard(
                3,
                "Top 5 High-Spending Customers",
                "Click the graph or its card to analyze the highest-spending customers.",
                DrawTopSpendersChart,
                HandleTopSpendersChartClick,
                GetTopSpendersHoverText,
                () => ShowGraphAnalysis(3));

            _graphCards[4] = CreateGraphCard(
                4,
                "Payment Method Breakdown",
                "Click the graph or its card to analyze payment method usage.",
                DrawPaymentMethodsChart,
                HandlePaymentMethodsChartClick,
                GetPaymentMethodsHoverText,
                () => ShowGraphAnalysis(4));

            _graphCards[5] = CreateGraphCard(
                5,
                "Support Tickets by Type",
                "Click the graph or its card to analyze support ticket categories.",
                DrawSupportBreakdownChart,
                HandleSupportChartClick,
                GetSupportHoverText,
                () => ShowGraphAnalysis(5));

            for (int i = 0; i < 6; i++)
                _tlpCharts.Controls.Add(_graphCards[i], i % 2, i / 2);

            stackContent.Controls.Add(_tlpCharts);
            stackContent.Controls.Add(lblSectionHint);
            stackContent.Controls.Add(_tlpKpis);

            _pnlScrollHost.Controls.Add(stackContent);
            _pnlScrollHost.Resize += (_, _) => ApplyResponsiveGridLayout();
            HandleCreated += (_, _) => ApplyResponsiveGridLayout();

            _pnlDashboardView.Controls.Add(_pnlScrollHost);
            _pnlDashboardView.Controls.Add(headerBar);

            // ============================================================
            // DRILL-DOWN DETAIL VIEW (LIGHT COFFEE THEME)
            // ============================================================
            _pnlDrilldownView = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgCanvas,
                Padding = new Padding(26, 20, 26, 20),
                Visible = false
            };

            var drillHeader = new Panel { Dock = DockStyle.Top, Height = 56 };
            var btnBack = CreateCompactActionButton("← Back to Dashboard", SurfaceCard, CoffeeDark, 162, 34, BorderWarm);
            btnBack.Dock = DockStyle.Left;
            btnBack.Click += (_, _) => ReturnToDashboard();

            _btnOpenFullModule = CreateCompactActionButton("Open Full Module ↗", CoffeeDark, Color.White, 156, 34);
            _btnOpenFullModule.Dock = DockStyle.Right;
            _btnOpenFullModule.Visible = false;
            _btnOpenFullModule.Click += async (_, _) =>
            {
                if (_currentFullModuleAction != null)
                {
                    try { await _currentFullModuleAction(); }
                    catch (Exception ex) { DialogHelper.ShowError(ex.Message); }
                }
            };

            var pnlDrillTitles = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 0, 12, 0)
            };
            _lblDrillTitle = new Label
            {
                Text = "Detailed Records",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = CoffeeDark,
                Dock = DockStyle.Top,
                Height = 28,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            _lblDrillSubtitle = new Label
            {
                Text = string.Empty,
                Font = new Font("Segoe UI", 9f),
                ForeColor = CoffeeMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            pnlDrillTitles.Controls.Add(_lblDrillSubtitle);
            pnlDrillTitles.Controls.Add(_lblDrillTitle);

            drillHeader.Controls.Add(pnlDrillTitles);
            drillHeader.Controls.Add(_btnOpenFullModule);
            drillHeader.Controls.Add(btnBack);

            var drillFilterBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                Padding = new Padding(0, 6, 0, 6)
            };
            _txtDrillSearch = new TextBox
            {
                Dock = DockStyle.Left,
                Width = 260,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = SurfaceCard,
                ForeColor = CoffeeDark,
                BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Search within these records..."
            };
            _txtDrillSearch.TextChanged += (_, _) => ApplyDrilldownSearchFilter();

            var btnClearDrillSearch = CreateCompactActionButton("Clear", SurfaceCard, CoffeeDark, 68, 30, BorderWarm);
            btnClearDrillSearch.Dock = DockStyle.Left;
            btnClearDrillSearch.Click += (_, _) => _txtDrillSearch.Text = string.Empty;

            var spSearch = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };

            var pnlBannerWrap = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceCard,
                Padding = new Padding(12, 0, 12, 0)
            };
            pnlBannerWrap.Paint += (_, e) => DrawRoundedBorder(e.Graphics, pnlBannerWrap.ClientRectangle, 8, BorderWarm);

            _lblDrillBanner = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = CoffeeDark,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            pnlBannerWrap.Controls.Add(_lblDrillBanner);

            var spBanner = new Panel { Dock = DockStyle.Left, Width = 12, BackColor = Color.Transparent };

            drillFilterBar.Controls.Add(pnlBannerWrap);
            drillFilterBar.Controls.Add(spBanner);
            drillFilterBar.Controls.Add(btnClearDrillSearch);
            drillFilterBar.Controls.Add(spSearch);
            drillFilterBar.Controls.Add(_txtDrillSearch);

            var pnlGridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            _gridDrilldown = DialogHelper.CreateCenteredGrid();
            _gridDrilldown.AutoGenerateColumns = true;

            _lblDrillEmpty = new Label
            {
                Text = "No matching database records found for this selection.",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Italic),
                ForeColor = CoffeeMuted,
                BackColor = SurfaceCard,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false,
                UseMnemonic = false
            };

            pnlGridHost.Controls.Add(_gridDrilldown);
            pnlGridHost.Controls.Add(_lblDrillEmpty);

            _pnlDrilldownView.Controls.Add(pnlGridHost);
            _pnlDrilldownView.Controls.Add(drillFilterBar);
            _pnlDrilldownView.Controls.Add(drillHeader);

            Controls.Add(_pnlDrilldownView);
            Controls.Add(_pnlDashboardView);
        }

        private void ApplyResponsiveGridLayout()
        {
            int availableWidth = Math.Max(400, _pnlScrollHost.ClientSize.Width - 16);

            int kpiCols = availableWidth < 860 ? 2 : 4;
            if (_tlpKpis.ColumnCount != kpiCols)
            {
                _tlpKpis.SuspendLayout();
                _tlpKpis.Controls.Clear();
                _tlpKpis.ColumnStyles.Clear();
                _tlpKpis.RowStyles.Clear();

                _tlpKpis.ColumnCount = kpiCols;
                _tlpKpis.RowCount = kpiCols == 4 ? 1 : 2;
                _tlpKpis.Height = kpiCols == 4 ? 118 : 232;

                for (int c = 0; c < kpiCols; c++)
                    _tlpKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / kpiCols));
                for (int r = 0; r < _tlpKpis.RowCount; r++)
                    _tlpKpis.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / _tlpKpis.RowCount));

                for (int i = 0; i < _kpiCards.Length; i++)
                    _tlpKpis.Controls.Add(_kpiCards[i], i % kpiCols, i / kpiCols);

                _tlpKpis.ResumeLayout();
            }

            int chartCols = availableWidth < 820 ? 1 : 2;
            if (_tlpCharts.ColumnCount != chartCols)
            {
                _tlpCharts.SuspendLayout();
                _tlpCharts.Controls.Clear();
                _tlpCharts.ColumnStyles.Clear();
                _tlpCharts.RowStyles.Clear();

                _tlpCharts.ColumnCount = chartCols;
                _tlpCharts.RowCount = chartCols == 2 ? 3 : 6;
                _tlpCharts.Height = _tlpCharts.RowCount * 360;

                for (int c = 0; c < chartCols; c++)
                    _tlpCharts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / chartCols));
                for (int r = 0; r < _tlpCharts.RowCount; r++)
                    _tlpCharts.RowStyles.Add(new RowStyle(SizeType.Absolute, 360f));

                for (int i = 0; i < _graphCards.Length; i++)
                    _tlpCharts.Controls.Add(_graphCards[i], i % chartCols, i / chartCols);

                _tlpCharts.ResumeLayout();
            }
        }

        public void ReturnToDashboard()
        {
            _pnlDrilldownView.Visible = false;
            _pnlDashboardView.Visible = true;
            _pnlDashboardView.BringToFront();
        }

        public async Task ReloadAsync(int inactiveThreshold = 30)
        {
            _btnRefresh.Enabled = false;
            _lblStatus.ForeColor = CoffeeMuted;
            _lblStatus.Text = "Refreshing BI data...";

            try
            {
                var productsTask = _apiService.GetProductsAsync();
                var productsReportTask = _apiService.GetProductsReportListAsync();
                var biDashboardTask = _apiService.GetComprehensiveBiDashboardAsync(inactiveDays: inactiveThreshold);
                var purchasesTask = _apiService.GetPurchasesAsync();
                var purchasesReportTask = _apiService.GetPurchasesReportListAsync();
                var paymentsTask = _apiService.GetPaymentsAsync();
                var paymentsReportTask = _apiService.GetPaymentsReportListAsync();
                var customersTask = _apiService.GetCustomersListAsync();
                var ticketsTask = _apiService.GetSupportTicketsNormalizedAsync();

                await Task.WhenAll(
                    productsTask,
                    productsReportTask,
                    biDashboardTask,
                    purchasesTask,
                    purchasesReportTask,
                    paymentsTask,
                    paymentsReportTask,
                    customersTask,
                    ticketsTask);

                var products = await productsTask;
                var productsReport = await productsReportTask;
                var biDashboard = await biDashboardTask;
                var purchases = await purchasesTask;
                var purchasesReport = await purchasesReportTask;
                var payments = await paymentsTask;
                var paymentsReport = await paymentsReportTask;
                var customers = await customersTask;
                var tickets = await ticketsTask;

                var validPurchases = purchases
                    .Where(p => !p.IsArchived && !p.PaymentStatus.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                decimal totalRevenue = validPurchases.Sum(p => p.TotalAmount);
                int vipCount = biDashboard.AllCustomerDetails.Count(c =>
                    c.Segment.Equals("VIP", StringComparison.OrdinalIgnoreCase) ||
                    c.Segment.Equals("High-Value", StringComparison.OrdinalIgnoreCase));

                _kpiRevenue = totalRevenue;
                _kpiRetentionRate = biDashboard.CustomerRetentionRate;
                _kpiVipCustomerCount = vipCount;
                _kpiInactiveCustomerCount = biDashboard.InactiveCustomers;
                _kpiTotalCustomerCount = biDashboard.AllCustomerDetails.Count;
                _inactiveThresholdDays = inactiveThreshold;

                _lblKpi1.Text = $"₱{totalRevenue:N2}";
                _lblKpi2.Text = $"{biDashboard.CustomerRetentionRate:0.0}%";
                _lblKpi3.Text = vipCount.ToString("N0");
                _lblKpi4.Text = biDashboard.InactiveCustomers.ToString("N0");

                _purchaseRows = purchasesReport
                    .OrderByDescending(p => p.PurchaseDate)
                    .Select(p => new PurchaseDrillRow(
                        p.PurchaseId,
                        p.PurchaseDate,
                        p.CustomerName ?? "Walk-in",
                        p.ProductSummary ?? string.Empty,
                        p.Quantity,
                        p.TotalAmount))
                    .ToList();

                _paymentRows = paymentsReport
                    .Where(p => !p.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(p => p.PaymentDate)
                    .Select(p => new PaymentDrillRow(
                        p.PaymentId,
                        p.PaymentDate,
                        p.CustomerName ?? "Walk-in",
                        string.IsNullOrWhiteSpace(p.PaymentMethod) ? "Other" : p.PaymentMethod,
                        p.Status ?? "Completed",
                        p.Amount))
                    .ToList();

                var productUnitsLookup = biDashboard.ProductDrilldowns
                    .GroupBy(p => p.ProductId)
                    .ToDictionary(g => g.Key, g => g.Sum(x => (decimal)x.TotalQuantity));

                _productRows = productsReport
                    .OrderBy(p => p.Category)
                    .ThenBy(p => p.ProductName)
                    .Select(p => new ProductDrillRow(
                        p.ProductId,
                        p.ProductName ?? $"Product #{p.ProductId}",
                        p.Category ?? "General",
                        p.Price,
                        productUnitsLookup.TryGetValue(p.ProductId, out var qty) ? qty : 0m))
                    .ToList();

                var biCustomerByName = biDashboard.AllCustomerDetails
                    .GroupBy(c => (c.CustomerName ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                var mergedCustomers = new List<CustomerDrillRow>();
                var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var c in customers)
                {
                    string key = (c.FullName ?? string.Empty).Trim();
                    seenNames.Add(key);
                    biCustomerByName.TryGetValue(key, out var biMatch);
                    string segment = biMatch != null && !string.IsNullOrWhiteSpace(biMatch.Segment)
                        ? biMatch.Segment
                        : (c.SegmentTag ?? "Regular");
                    decimal totalSpent = biMatch?.TotalSpent ?? 0m;

                    mergedCustomers.Add(new CustomerDrillRow(
                        c.CustomerId,
                        c.FullName ?? string.Empty,
                        segment,
                        c.MonthlyCoffeeDisplay ?? "0",
                        c.LoyaltyPoints,
                        totalSpent,
                        c.LastActivityDisplay ?? "No purchases",
                        c.IsLoyalVip,
                        c.IsInactive));
                }

                foreach (var bi in biDashboard.AllCustomerDetails)
                {
                    string key = (bi.CustomerName ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(key) || seenNames.Contains(key)) continue;

                    bool isVip = bi.Segment.Equals("VIP", StringComparison.OrdinalIgnoreCase) ||
                                 bi.Segment.Equals("High-Value", StringComparison.OrdinalIgnoreCase);
                    bool isInactive = bi.Segment.Equals("Inactive", StringComparison.OrdinalIgnoreCase);

                    mergedCustomers.Add(new CustomerDrillRow(
                        0,
                        bi.CustomerName ?? string.Empty,
                        bi.Segment ?? "Regular",
                        "—",
                        0,
                        bi.TotalSpent,
                        "—",
                        isVip,
                        isInactive));
                }

                _customerRows = mergedCustomers
                    .OrderByDescending(c => c.TotalSpent)
                    .ThenByDescending(c => c.LoyaltyPoints)
                    .ToList();

                _supportRows = tickets
                    .OrderByDescending(t => t.Id)
                    .Select(t => new SupportDrillRow(
                        t.Id,
                        t.CustomerName ?? "Unknown",
                        string.IsNullOrWhiteSpace(t.Type) ? "General" : t.Type,
                        string.IsNullOrWhiteSpace(t.Status) ? "Pending" : t.Status,
                        t.Message ?? string.Empty))
                    .ToList();

                _monthlySalesSeries = validPurchases
                    .GroupBy(p => new { p.PurchaseDate.Year, p.PurchaseDate.Month })
                    .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                    .TakeLast(6)
                    .Select(g => (
                        g.Key.Year,
                        g.Key.Month,
                        $"{new DateTime(g.Key.Year, g.Key.Month, 1):MMM yy}",
                        g.Sum(x => x.TotalAmount)))
                    .ToList();

                _topProductsSeries = biDashboard.ProductDrilldowns.Count > 0
                    ? biDashboard.ProductDrilldowns
                        .OrderByDescending(p => p.TotalQuantity)
                        .Take(5)
                        .Select(p => (p.ProductId, ResolveProductName(products, p.ProductId, p.ProductName), (decimal)p.TotalQuantity))
                        .ToList()
                    : biDashboard.MostPreferredProducts
                        .Take(5)
                        .Select(p => (0, p.Label, p.Value))
                        .ToList();

                var palette = new[]
                {
                    AccentEmerald,
                    AccentSky,
                    AccentCoral,
                    AccentGold,
                    Color.FromArgb(120, 113, 108)
                };

                _segmentSeries = biDashboard.CustomerSegmentation
                    .Select((s, idx) => (s.Label, s.Value, palette[idx % palette.Length]))
                    .ToList();

                _topSpendersSeries = biDashboard.AllCustomerDetails
                    .Where(c => c.TotalSpent > 0)
                    .OrderByDescending(c => c.TotalSpent)
                    .Take(5)
                    .Select(c => (c.CustomerName, c.TotalSpent))
                    .ToList();

                _paymentMethodSeries = payments
                    .Where(p => !p.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                    .GroupBy(p => string.IsNullOrWhiteSpace(p.PaymentMethod) ? "Other" : p.PaymentMethod)
                    .Select(g => (g.Key, (decimal)g.Count()))
                    .OrderByDescending(x => x.Item2)
                    .ToList();

                _supportTypeSeries = biDashboard.SupportAnalysis
                    .Select(sb => (sb.Label, sb.Value))
                    .ToList();

                foreach (var canvas in _chartCanvases)
                    canvas?.Invalidate();

                _lblStatus.ForeColor = AccentEmerald;
                _lblStatus.Text = $"Updated {DateTime.Now:hh:mm:ss tt}";
            }
            catch (Exception ex)
            {
                _lblStatus.ForeColor = AccentCoral;
                _lblStatus.Text = "Failed to refresh BI data";
                System.Diagnostics.Debug.WriteLine($"LoadDashboardData error: {ex.Message}");
            }
            finally
            {
                _btnRefresh.Enabled = true;
            }
        }

        // ============================================================
        // KPI & GRAPH DRILL-DOWN BUILDERS
        // ============================================================
        private void ShowRevenueDrilldown(int? year = null, int? month = null, string? monthLabel = null)
        {
            var rows = (year.HasValue && month.HasValue)
                ? _purchaseRows.Where(p => p.PurchaseDate.Year == year.Value && p.PurchaseDate.Month == month.Value).ToList()
                : _purchaseRows;

            var dt = new DataTable();
            dt.Columns.Add("Order ID", typeof(int));
            dt.Columns.Add("Date", typeof(string));
            dt.Columns.Add("Customer Name", typeof(string));
            dt.Columns.Add("Items Purchased", typeof(string));
            dt.Columns.Add("Qty", typeof(int));
            dt.Columns.Add("Total Amount", typeof(string));

            foreach (var r in rows)
                dt.Rows.Add(r.PurchaseId, r.PurchaseDate.ToString("yyyy-MM-dd hh:mm tt"), r.CustomerName, r.ProductSummary, r.Quantity, $"₱{r.TotalAmount:N2}");

            decimal total = rows.Sum(r => r.TotalAmount);
            string title = monthLabel != null
                ? $"Monthly Sales Revenue — {monthLabel}"
                : "Total Revenue — Completed Purchases";
            string subtitle = monthLabel != null
                ? $"Filtered to purchases recorded in {monthLabel}."
                : "All completed purchase records contributing to total revenue.";
            string banner = $"{rows.Count:N0} purchase record(s)  |  Total Sales: ₱{total:N2}";

            OpenDrilldown(title, subtitle, banner, dt, "Open Purchases ↗",
                NavigatePurchasesRequested != null ? () => NavigatePurchasesRequested() : null);
        }

        private void ShowRetentionAllCustomersDrilldown()
        {
            ShowCustomerSegmentDrilldown(
                title: "Customer Retention Breakdown — All Customers",
                subtitle: "Complete list of customers across VIP, Regular, New, and Inactive segments.",
                rows: _customerRows,
                retentionTabIndex: 0);
        }

        private void ShowVipCustomersDrilldown()
        {
            var rows = _customerRows.Where(c =>
                c.Segment.Equals("VIP", StringComparison.OrdinalIgnoreCase) ||
                c.Segment.Equals("High-Value", StringComparison.OrdinalIgnoreCase) ||
                c.IsLoyalVip).ToList();

            ShowCustomerSegmentDrilldown(
                title: "VIP & Loyal Customers",
                subtitle: "High-value and frequent loyal customers eligible for VIP perks.",
                rows: rows,
                retentionTabIndex: 0);
        }

        private void ShowInactiveCustomersDrilldown()
        {
            var rows = _customerRows.Where(c =>
                c.Segment.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ||
                c.IsInactive).ToList();

            ShowCustomerSegmentDrilldown(
                title: "Inactive Customers (30+ Days)",
                subtitle: "Customers with no recent purchase activity who are at risk of churning.",
                rows: rows,
                retentionTabIndex: 1);
        }

        private void ShowSegmentFilterDrilldown(string segmentLabel)
        {
            var rows = _customerRows.Where(c =>
                c.Segment.Equals(segmentLabel, StringComparison.OrdinalIgnoreCase) ||
                c.Segment.Contains(segmentLabel, StringComparison.OrdinalIgnoreCase) ||
                segmentLabel.Contains(c.Segment, StringComparison.OrdinalIgnoreCase) ||
                (segmentLabel.Contains("VIP", StringComparison.OrdinalIgnoreCase) && c.IsLoyalVip) ||
                (segmentLabel.Contains("Inactive", StringComparison.OrdinalIgnoreCase) && c.IsInactive))
                .ToList();

            int tabIndex = segmentLabel.Contains("Inactive", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            ShowCustomerSegmentDrilldown(
                title: $"Customer Segment — {segmentLabel}",
                subtitle: $"Customers currently classified under the '{segmentLabel}' retention segment.",
                rows: rows,
                retentionTabIndex: tabIndex);
        }

        private void ShowCustomerSegmentDrilldown(string title, string subtitle, List<CustomerDrillRow> rows, int retentionTabIndex)
        {
            var dt = new DataTable();
            dt.Columns.Add("Customer ID", typeof(int));
            dt.Columns.Add("Customer Name", typeof(string));
            dt.Columns.Add("Segment", typeof(string));
            dt.Columns.Add("Coffees (Month)", typeof(string));
            dt.Columns.Add("Loyalty Points", typeof(int));
            dt.Columns.Add("Total Spent", typeof(string));
            dt.Columns.Add("Last Purchase", typeof(string));

            foreach (var c in rows)
                dt.Rows.Add(c.CustomerId, c.FullName, c.Segment, c.MonthlyCoffeeDisplay, c.LoyaltyPoints, $"₱{c.TotalSpent:N2}", c.LastActivityDisplay);

            decimal totalSpent = rows.Sum(c => c.TotalSpent);
            int totalPoints = rows.Sum(c => c.LoyaltyPoints);
            string banner = $"{rows.Count:N0} customer(s)  |  Combined Spend: ₱{totalSpent:N2}  |  Total Points: {totalPoints:N0}";

            OpenDrilldown(title, subtitle, banner, dt, "Open Loyalty & Retention ↗",
                NavigateRetentionTabRequested != null ? () => NavigateRetentionTabRequested(retentionTabIndex) : null);
        }

        private void ShowProductDrilldown(int? productId, string? productName)
        {
            if (!string.IsNullOrWhiteSpace(productName))
            {
                var matchingPurchases = _purchaseRows
                    .Where(p => p.ProductSummary.Contains(productName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var productMeta = _productRows.FirstOrDefault(p =>
                    (productId.HasValue && productId.Value > 0 && p.ProductId == productId.Value) ||
                    p.ProductName.Equals(productName, StringComparison.OrdinalIgnoreCase));

                if (matchingPurchases.Count > 0)
                {
                    var dt = new DataTable();
                    dt.Columns.Add("Order ID", typeof(int));
                    dt.Columns.Add("Date", typeof(string));
                    dt.Columns.Add("Customer Name", typeof(string));
                    dt.Columns.Add("Items Purchased", typeof(string));
                    dt.Columns.Add("Order Qty", typeof(int));
                    dt.Columns.Add("Order Total", typeof(string));

                    foreach (var p in matchingPurchases)
                        dt.Rows.Add(p.PurchaseId, p.PurchaseDate.ToString("yyyy-MM-dd hh:mm tt"), p.CustomerName, p.ProductSummary, p.Quantity, $"₱{p.TotalAmount:N2}");

                    string priceInfo = productMeta != null ? $"Unit Price: ₱{productMeta.Price:N2}  |  " : string.Empty;
                    string banner = $"{priceInfo}Matching Orders: {matchingPurchases.Count:N0}  |  Order Value: ₱{matchingPurchases.Sum(x => x.TotalAmount):N2}";

                    OpenDrilldown(
                        $"Product Sales Details — {productName}",
                        $"Purchase orders containing '{productName}'.",
                        banner,
                        dt,
                        "Open Products Catalog ↗",
                        NavigateProductsRequested != null ? () => NavigateProductsRequested() : null);
                    return;
                }

                var filteredCatalog = _productRows
                    .Where(p => (productId.HasValue && productId.Value > 0 && p.ProductId == productId.Value) ||
                                p.ProductName.Contains(productName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                ShowProductCatalogDrilldown(
                    $"Product Details — {productName}",
                    $"Catalog and units-sold details for '{productName}'.",
                    filteredCatalog);
                return;
            }

            ShowProductCatalogDrilldown(
                "Best-Selling Products — Full Catalog & Sales Volume",
                "All menu products ranked by units sold.",
                _productRows.OrderByDescending(p => p.TotalUnitsSold).ThenBy(p => p.ProductName).ToList());
        }

        private void ShowProductCatalogDrilldown(string title, string subtitle, List<ProductDrillRow> rows)
        {
            var dt = new DataTable();
            dt.Columns.Add("Product ID", typeof(int));
            dt.Columns.Add("Product Name", typeof(string));
            dt.Columns.Add("Category", typeof(string));
            dt.Columns.Add("Unit Price", typeof(string));
            dt.Columns.Add("Units Sold", typeof(decimal));

            foreach (var p in rows)
                dt.Rows.Add(p.ProductId, p.ProductName, p.Category, $"₱{p.Price:N2}", p.TotalUnitsSold);

            string banner = $"{rows.Count:N0} product(s)  |  Total Units Sold: {rows.Sum(p => p.TotalUnitsSold):N0}";

            OpenDrilldown(title, subtitle, banner, dt, "Open Products Catalog ↗",
                NavigateProductsRequested != null ? () => NavigateProductsRequested() : null);
        }

        private void ShowTopSpenderDrilldown(string? customerName)
        {
            if (!string.IsNullOrWhiteSpace(customerName))
            {
                var customerPurchases = _purchaseRows
                    .Where(p => p.CustomerName.Equals(customerName, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var profile = _customerRows.FirstOrDefault(c => c.FullName.Equals(customerName, StringComparison.OrdinalIgnoreCase));

                if (customerPurchases.Count > 0)
                {
                    var dt = new DataTable();
                    dt.Columns.Add("Order ID", typeof(int));
                    dt.Columns.Add("Date", typeof(string));
                    dt.Columns.Add("Customer Name", typeof(string));
                    dt.Columns.Add("Items Purchased", typeof(string));
                    dt.Columns.Add("Qty", typeof(int));
                    dt.Columns.Add("Total Amount", typeof(string));

                    foreach (var p in customerPurchases)
                        dt.Rows.Add(p.PurchaseId, p.PurchaseDate.ToString("yyyy-MM-dd hh:mm tt"), p.CustomerName, p.ProductSummary, p.Quantity, $"₱{p.TotalAmount:N2}");

                    string ptsInfo = profile != null ? $"Segment: {profile.Segment}  |  Points: {profile.LoyaltyPoints:N0}  |  " : string.Empty;
                    string banner = $"{ptsInfo}Orders: {customerPurchases.Count:N0}  |  Total Spent: ₱{customerPurchases.Sum(x => x.TotalAmount):N2}";

                    OpenDrilldown(
                        $"Customer Purchase History — {customerName}",
                        $"Detailed completed orders for {customerName}.",
                        banner,
                        dt,
                        "Open Loyalty & Retention ↗",
                        NavigateRetentionTabRequested != null ? () => NavigateRetentionTabRequested(0) : null);
                    return;
                }

                var singleProfile = profile != null ? new List<CustomerDrillRow> { profile } : new List<CustomerDrillRow>();
                ShowCustomerSegmentDrilldown(
                    $"Top Spender Profile — {customerName}",
                    $"Customer summary for {customerName}.",
                    singleProfile,
                    0);
                return;
            }

            var topRows = _customerRows.Where(c => c.TotalSpent > 0).OrderByDescending(c => c.TotalSpent).ToList();
            ShowCustomerSegmentDrilldown(
                "High-Spending Customers",
                "Customers ranked from highest to lowest total spend.",
                topRows,
                0);
        }

        private void ShowPaymentMethodDrilldown(string? method)
        {
            var rows = string.IsNullOrWhiteSpace(method)
                ? _paymentRows
                : _paymentRows.Where(p => p.PaymentMethod.Equals(method, StringComparison.OrdinalIgnoreCase)).ToList();

            var dt = new DataTable();
            dt.Columns.Add("Payment ID", typeof(int));
            dt.Columns.Add("Date", typeof(string));
            dt.Columns.Add("Customer Name", typeof(string));
            dt.Columns.Add("Payment Method", typeof(string));
            dt.Columns.Add("Status", typeof(string));
            dt.Columns.Add("Amount", typeof(string));

            foreach (var p in rows)
                dt.Rows.Add(p.PaymentId, p.PaymentDate.ToString("yyyy-MM-dd hh:mm tt"), p.CustomerName, p.PaymentMethod, p.Status, $"₱{p.Amount:N2}");

            string title = string.IsNullOrWhiteSpace(method)
                ? "Payment Records — All Payment Methods"
                : $"Payment Records — {method}";
            string subtitle = string.IsNullOrWhiteSpace(method)
                ? "All non-voided customer payment transactions."
                : $"Non-voided customer payment transactions paid via {method}.";
            string banner = $"{rows.Count:N0} payment(s)  |  Total Collected: ₱{rows.Sum(r => r.Amount):N2}";

            OpenDrilldown(title, subtitle, banner, dt, "Open Payments ↗",
                NavigatePaymentsRequested != null ? () => NavigatePaymentsRequested() : null);
        }

        private void ShowSupportTypeDrilldown(string? ticketType)
        {
            var rows = string.IsNullOrWhiteSpace(ticketType)
                ? _supportRows
                : _supportRows.Where(t => t.Type.Equals(ticketType, StringComparison.OrdinalIgnoreCase)).ToList();

            var dt = new DataTable();
            dt.Columns.Add("Ticket ID", typeof(int));
            dt.Columns.Add("Customer Name", typeof(string));
            dt.Columns.Add("Type", typeof(string));
            dt.Columns.Add("Status", typeof(string));
            dt.Columns.Add("Message", typeof(string));

            foreach (var t in rows)
                dt.Rows.Add(t.Id, t.CustomerName, t.Type, t.Status, t.Message);

            int resolved = rows.Count(r => r.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase));
            string title = string.IsNullOrWhiteSpace(ticketType)
                ? "Customer Support Tickets — All Categories"
                : $"Customer Support Tickets — {ticketType}";
            string subtitle = string.IsNullOrWhiteSpace(ticketType)
                ? "All customer inquiries, complaints, and feedback records."
                : $"Customer support tickets categorized as '{ticketType}'.";
            string banner = $"{rows.Count:N0} ticket(s)  |  Resolved: {resolved:N0}  |  Open/Pending: {rows.Count - resolved:N0}";

            OpenDrilldown(title, subtitle, banner, dt, "Open Support Tickets ↗",
                NavigateTicketsRequested != null ? () => NavigateTicketsRequested() : null);
        }

        private void OpenDrilldown(
            string title,
            string subtitle,
            string banner,
            DataTable table,
            string fullModuleButtonText,
            Func<Task>? fullModuleAction)
        {
            _lblDrillTitle.Text = title;
            _lblDrillSubtitle.Text = subtitle;
            _lblDrillBanner.Text = banner;
            _drilldownSourceTable = table;
            _currentFullModuleAction = fullModuleAction;
            _btnOpenFullModule.Text = fullModuleButtonText;
            _btnOpenFullModule.Visible = fullModuleAction != null;
            _txtDrillSearch.Text = string.Empty;

            BindDrilldownTable(table);

            _pnlDashboardView.Visible = false;
            _pnlDrilldownView.Visible = true;
            _pnlDrilldownView.BringToFront();
        }

        private void ApplyDrilldownSearchFilter()
        {
            string query = _txtDrillSearch.Text.Trim();
            if (string.IsNullOrWhiteSpace(query))
            {
                BindDrilldownTable(_drilldownSourceTable);
                return;
            }

            var filtered = _drilldownSourceTable.Clone();
            foreach (DataRow row in _drilldownSourceTable.Rows)
            {
                bool matches = row.ItemArray.Any(v =>
                    (v?.ToString() ?? string.Empty).Contains(query, StringComparison.OrdinalIgnoreCase));
                if (matches)
                    filtered.ImportRow(row);
            }

            BindDrilldownTable(filtered);
        }


        private void ShowKpiAnalysis(int index)
        {
            string title;
            string definition;
            string value;
            string interpretation;
            string observation;
            var rows = new List<(string Label, string Value)>();

            switch (index)
            {
                case 0:
                    title = "Total Revenue Analysis";
                    definition = "Sum of TotalAmount for purchase records that are not archived and whose PaymentStatus is not Voided, matching the existing dashboard KPI calculation.";
                    value = $"₱{_kpiRevenue:N2}";
                    interpretation = "This is the total sales value represented by the existing Total Revenue KPI. It is sourced from the dashboard's already-loaded purchase records; this popup does not recalculate revenue. The dashboard does not currently load a separate previous-period revenue comparison.";
                    observation = _monthlySalesSeries.Count >= 2
                        ? BuildSeriesTrendObservation(_monthlySalesSeries.Select(x => (x.Label, x.Value)).ToList(), "monthly revenue", true)
                        : "There is not enough monthly chart history to describe a revenue trend.";
                    rows.Add(("Included purchase records", _purchaseRows.Count.ToString("N0")));
                    rows.Add(("Monthly chart points", _monthlySalesSeries.Count.ToString("N0")));
                    break;

                case 1:
                    title = "Customer Retention Analysis";
                    definition = "The customer retention rate returned by the existing manager BI dashboard endpoint.";
                    value = $"{_kpiRetentionRate:N1}%";
                    interpretation = "A retention rate indicates the share of customers retained under the BI service's existing definition. A higher rate generally signals that more customers continue engaging with the business. This dashboard load does not include a previous-period retention comparison.";
                    observation = $"The dashboard currently has {_kpiTotalCustomerCount:N0} customer record(s) in its BI customer detail dataset. Use the rate together with the segment distribution to understand the customer base. Manager action: review the inactive and repeat-customer lists, identify where customers are dropping out, and test a consent-based retention action; compare the next reporting period to evaluate it.";
                    rows.Add(("Customer records in BI dataset", _kpiTotalCustomerCount.ToString("N0")));
                    rows.Add(("Retention rate", $"{_kpiRetentionRate:N1}%"));
                    break;

                case 2:
                    title = "VIP / Loyal Customers Analysis";
                    definition = "Count of customers classified as VIP or High-Value in the existing BI customer detail dataset.";
                    value = _kpiVipCustomerCount.ToString("N0");
                    interpretation = "This KPI indicates how many customers are currently classified by the BI service as VIP or High-Value. These customers represent the high-value segment of the customer base. A previous-period VIP count is not included in the dashboard data currently loaded.";
                    observation = _kpiVipCustomerCount == 0
                        ? "No customers are currently classified as VIP or High-Value in the loaded BI dataset."
                        : $"There are {_kpiVipCustomerCount:N0} VIP/High-Value customer(s). Review their spending and purchase activity in the customer records when deciding on loyalty initiatives. Manager action: protect availability of their preferred products and consider relevant bundles or service perks; avoid blanket discounts that reduce margin.";
                    rows.Add(("VIP / High-Value customers", _kpiVipCustomerCount.ToString("N0")));
                    rows.Add(("Total BI customer records", _kpiTotalCustomerCount.ToString("N0")));
                    break;

                default:
                    title = "Inactive Customers Analysis";
                    definition = $"Number of customers identified as inactive by the existing BI service using the {_inactiveThresholdDays}-day inactivity threshold.";
                    value = _kpiInactiveCustomerCount.ToString("N0");
                    interpretation = "This KPI identifies customers who have not purchased within the configured inactivity window. A larger inactive group may indicate a need to review customer re-engagement activity. A previous-period inactive-customer count is not included in the dashboard data currently loaded.";
                    observation = _kpiInactiveCustomerCount == 0
                        ? $"No customers are currently classified as inactive using the {_inactiveThresholdDays}-day threshold."
                        : $"{_kpiInactiveCustomerCount:N0} customer(s) are classified as inactive. The manager can review these records and consider an appropriate re-engagement campaign. Manager action: filter the inactive list by last purchase date and frequency, then send a comeback offer only to customers with recorded marketing consent. Track resulting purchases rather than email sends as the business outcome.";
                    rows.Add(("Inactive customers", _kpiInactiveCustomerCount.ToString("N0")));
                    rows.Add(("Inactivity threshold", $"{_inactiveThresholdDays} days"));
                    rows.Add(("Total BI customer records", _kpiTotalCustomerCount.ToString("N0")));
                    break;
            }

            DashboardAnalysisDialog.Show(this, title, definition, value, interpretation, observation, rows);
        }

        private void ShowGraphAnalysis(int index, Action? detailsAction = null)
        {
            string title;
            string definition;
            string xAxis;
            string yAxis;
            string observation;
            List<(string Label, decimal Value)> data;
            bool currency;

            switch (index)
            {
                case 0:
                    title = "Monthly Sales Revenue Trend Analysis";
                    definition = "Monthly revenue trend using the same latest six-month-or-fewer sales series already rendered by the Monthly Sales Revenue Trend graph.";
                    xAxis = "Month";
                    yAxis = "Revenue (₱)";
                    data = _monthlySalesSeries.Select(x => (x.Label, x.Value)).ToList();
                    currency = true;
                    observation = BuildSeriesTrendObservation(data, "monthly revenue", true);
                    break;
                case 1:
                    title = "Top 5 Best-Selling Products Analysis";
                    definition = "The top five entries from the existing product-sales dataset, using ProductDrilldowns when available and the existing MostPreferredProducts series as its fallback. The displayed values are the same values used by the dashboard graph.";
                    xAxis = "Product";
                    yAxis = "Units sold";
                    data = _topProductsSeries.Select(x => (x.Label, x.Value)).ToList();
                    currency = false;
                    observation = BuildCategoryObservation(data, "product", "units sold");
                    break;
                case 2:
                    title = "Customer Retention Segments Analysis";
                    definition = "Customer counts by segment from the existing BI CustomerSegmentation dataset used to draw the dashboard pie chart.";
                    xAxis = "Customer segment";
                    yAxis = "Customers";
                    data = _segmentSeries.Select(x => (x.Label, x.Value)).ToList();
                    currency = false;
                    observation = BuildCategoryObservation(data, "segment", "customers");
                    break;
                case 3:
                    title = "Top 5 High-Spending Customers Analysis";
                    definition = "The five customers with the highest TotalSpent values in the existing BI customer detail dataset.";
                    xAxis = "Customer";
                    yAxis = "Total spent (₱)";
                    data = _topSpendersSeries;
                    currency = true;
                    observation = BuildCategoryObservation(data, "customer", "total spending", true);
                    break;
                case 4:
                    title = "Payment Method Breakdown Analysis";
                    definition = "Count of non-voided payment records grouped by payment method, using the same series rendered by the dashboard graph.";
                    xAxis = "Payment method";
                    yAxis = "Payment count";
                    data = _paymentMethodSeries;
                    currency = false;
                    observation = BuildCategoryObservation(data, "payment method", "payments");
                    break;
                default:
                    title = "Support Tickets by Type Analysis";
                    definition = "Support ticket counts by type from the existing BI SupportAnalysis dataset used by the dashboard graph.";
                    xAxis = "Ticket type";
                    yAxis = "Ticket count";
                    data = _supportTypeSeries;
                    currency = false;
                    observation = BuildCategoryObservation(data, "ticket type", "tickets");
                    break;
            }

            var rows = data.Select(x => (x.Label, currency ? $"₱{x.Value:N2}" : x.Value.ToString("N0"))).ToList();
            DashboardAnalysisDialog.Show(this, title, definition, $"{data.Count:N0} data point(s)",
                $"Horizontal axis: {xAxis}. Vertical axis: {yAxis}.", observation, rows, detailsAction);
        }

        private static string BuildSeriesTrendObservation(List<(string Label, decimal Value)> data, string subject, bool currency)
        {
            if (data.Count == 0) return $"No {subject} data is currently available in the dashboard dataset.";
            var peak = data.OrderByDescending(x => x.Value).First();
            var low = data.OrderBy(x => x.Value).First();
            if (data.Count == 1)
                return $"Only one data point is available ({data[0].Label}: {(currency ? $"₱{data[0].Value:N2}" : data[0].Value.ToString("N2"))}), so a direction of change cannot yet be established. It is the current observed value for this chart period.";
            var first = data[0];
            var last = data[^1];
            string direction = last.Value > first.Value ? "increased" : last.Value < first.Value ? "decreased" : "remained unchanged";
            string amount = currency ? $"₱{Math.Abs(last.Value - first.Value):N2}" : Math.Abs(last.Value - first.Value).ToString("N2");
            string recommendation = direction == "decreased"
                ? "Manager action: review the underlying sales or purchase records for the latest period, compare product mix and customer activity, then test a targeted offer only for the segment supported by the records. Recheck the next period to measure whether the decline reverses."
                : direction == "increased"
                    ? "Manager action: identify which products and customer segments contributed to the increase, confirm stock and service capacity, and consider featuring the proven performers without assuming the trend will continue."
                    : "Manager action: performance is stable across the endpoints. Review the category breakdown for opportunities and continue monitoring the next reporting period before changing the strategy.";
            return $"From {first.Label} to {last.Label}, {subject} {direction} by {amount}. Highest point: {peak.Label} ({(currency ? $"₱{peak.Value:N2}" : peak.Value.ToString("N2"))}). Lowest point: {low.Label} ({(currency ? $"₱{low.Value:N2}" : low.Value.ToString("N2"))}). {recommendation}";
        }

        private static string BuildCategoryObservation(List<(string Label, decimal Value)> data, string category, string measure, bool currency = false)
        {
            if (data.Count == 0) return $"No {category} data is currently available in the dashboard dataset.";
            var highest = data.OrderByDescending(x => x.Value).First();
            var lowest = data.OrderBy(x => x.Value).First();
            string Format(decimal value) => currency ? $"₱{value:N2}" : value.ToString("N0");
            string action = category.Contains("product", StringComparison.OrdinalIgnoreCase)
                ? "Manager action: check stock and margin for the leading product, then consider a featured placement or complementary bundle. Check margin before offering a discount."
                : category.Contains("segment", StringComparison.OrdinalIgnoreCase)
                    ? "Manager action: review customer records in the largest and smallest segments. Prioritize consent-based re-engagement for inactive customers and measure resulting purchases."
                    : category.Contains("payment", StringComparison.OrdinalIgnoreCase)
                        ? "Manager action: keep commonly used payment methods reliable and investigate unusual shifts before changing checkout options."
                        : category.Contains("ticket", StringComparison.OrdinalIgnoreCase)
                            ? "Manager action: inspect the detailed records behind the largest ticket category, assign an owner, and resolve recurring issues first."
                            : "Manager action: inspect the underlying records and choose a targeted action based on observed behavior rather than assuming a cause.";
            if (data.Count == 1)
                return $"The only displayed {category} is {highest.Label}, with {Format(highest.Value)} {measure}. {action}";
            return $"Highest {category}: {highest.Label} ({Format(highest.Value)} {measure}). Lowest displayed {category}: {lowest.Label} ({Format(lowest.Value)} {measure}). Use this comparison to identify the strongest and weakest categories in the displayed dataset. {action}";
        }

        private void BindDrilldownTable(DataTable table)
        {
            _gridDrilldown.DataSource = null;
            _gridDrilldown.DataSource = table;

            bool hasRows = table.Rows.Count > 0;
            _gridDrilldown.Visible = hasRows;
            _lblDrillEmpty.Visible = !hasRows;
            if (!hasRows) _lblDrillEmpty.BringToFront();
        }

        // ============================================================
        // CHART HIT-TESTING (CLICK & HOVER)
        // ============================================================
        private void HandleMonthlySalesChartClick(Point loc)
        {
            foreach (var hit in _monthlyHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                {
                    ShowRevenueDrilldown(hit.Year, hit.Month, hit.Label);
                    return;
                }
            }
            ShowRevenueDrilldown();
        }

        private string? GetMonthlySalesHoverText(Point loc)
        {
            foreach (var hit in _monthlyHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                    return $"Click to open the {hit.Label} revenue analysis";
            }
            return "Click to open monthly revenue analysis";
        }

        private void HandleTopProductsChartClick(Point loc)
        {
            foreach (var hit in _topProductHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                {
                    ShowProductDrilldown(hit.ProductId, hit.ProductName);
                    return;
                }
            }
            ShowProductDrilldown(null, null);
        }

        private string? GetTopProductsHoverText(Point loc)
        {
            foreach (var hit in _topProductHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                    return $"Click to open analysis for {hit.ProductName}";
            }
            return "Click to open best-selling products analysis";
        }

        private void HandleCustomerSegmentChartClick(Point loc)
        {
            string? seg = HitTestSegment(loc);
            if (!string.IsNullOrWhiteSpace(seg))
                ShowSegmentFilterDrilldown(seg);
            else
                ShowRetentionAllCustomersDrilldown();
        }

        private string? GetSegmentHoverText(Point loc)
        {
            string? seg = HitTestSegment(loc);
            return !string.IsNullOrWhiteSpace(seg)
                ? $"Click to open analysis for the {seg} segment"
                : "Click to open customer segment analysis";
        }

        private string? HitTestSegment(Point loc)
        {
            foreach (var seg in _segmentHitTargets)
            {
                if (seg.LegendBounds.Contains(loc))
                    return seg.SegmentLabel;
            }

            if (_segmentPieRect.Width > 0 && _segmentPieRect.Height > 0)
            {
                float cx = _segmentPieRect.Left + _segmentPieRect.Width / 2f;
                float cy = _segmentPieRect.Top + _segmentPieRect.Height / 2f;
                float dx = loc.X - cx;
                float dy = loc.Y - cy;
                float radius = _segmentPieRect.Width / 2f;

                if ((dx * dx) + (dy * dy) <= radius * radius)
                {
                    float angle = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                    if (angle < -90f) angle += 360f;

                    foreach (var seg in _segmentHitTargets)
                    {
                        if (seg.SweepAngle > 0 && angle >= seg.StartAngle && angle <= seg.StartAngle + seg.SweepAngle)
                            return seg.SegmentLabel;
                    }
                }
            }

            return null;
        }

        private void HandleTopSpendersChartClick(Point loc)
        {
            foreach (var hit in _topSpenderHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                {
                    ShowTopSpenderDrilldown(hit.CustomerName);
                    return;
                }
            }
            ShowTopSpenderDrilldown(null);
        }

        private string? GetTopSpendersHoverText(Point loc)
        {
            foreach (var hit in _topSpenderHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                    return $"Click to open spending analysis for {hit.CustomerName}";
            }
            return "Click to open high-spending customer analysis";
        }

        private void HandlePaymentMethodsChartClick(Point loc)
        {
            foreach (var hit in _paymentMethodHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                {
                    ShowPaymentMethodDrilldown(hit.Method);
                    return;
                }
            }
            ShowPaymentMethodDrilldown(null);
        }

        private string? GetPaymentMethodsHoverText(Point loc)
        {
            foreach (var hit in _paymentMethodHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                    return $"Click to open analysis for {hit.Method} payments";
            }
            return "Click to open payment method analysis";
        }

        private void HandleSupportChartClick(Point loc)
        {
            foreach (var hit in _supportTypeHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                {
                    ShowSupportTypeDrilldown(hit.TicketType);
                    return;
                }
            }
            ShowSupportTypeDrilldown(null);
        }

        private string? GetSupportHoverText(Point loc)
        {
            foreach (var hit in _supportTypeHitTargets)
            {
                if (hit.Bounds.Contains(loc))
                    return $"Click to open analysis for {hit.TicketType} tickets";
            }
            return "Click to open support ticket analysis";
        }

        // ============================================================
        // ROUNDED CARD FACTORIES & LIGHT COFFEE CHART RENDERERS
        // ============================================================
        private static string ResolveProductName(List<Product> products, int productId, string? existingName)
        {
            if (!string.IsNullOrWhiteSpace(existingName) && !existingName.StartsWith("Product #", StringComparison.OrdinalIgnoreCase))
                return existingName;
            var match = products.FirstOrDefault(p => p.ProductId == productId);
            return match != null && !string.IsNullOrWhiteSpace(match.ProductName)
                ? match.ProductName
                : (!string.IsNullOrWhiteSpace(existingName) ? existingName : $"Product #{productId}");
        }

        private static Button CreateCompactActionButton(
            string text,
            Color backColor,
            Color foreColor,
            int width,
            int height,
            Color? borderColor = null)
        {
            var btn = new Button
            {
                Text = text,
                Width = width,
                Height = height,
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = foreColor,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderSize = borderColor.HasValue ? 1 : 0;
            if (borderColor.HasValue)
                btn.FlatAppearance.BorderColor = borderColor.Value;

            Color hoverColor = backColor == SurfaceCard
                ? SurfaceCardHover
                : ControlPaint.Light(backColor, 0.14f);
            btn.MouseEnter += (_, _) => { if (btn.Enabled) btn.BackColor = hoverColor; };
            btn.MouseLeave += (_, _) => { if (btn.Enabled) btn.BackColor = backColor; };
            return btn;
        }

        private Panel CreateKpiCard(string title, string subtitle, Color accentColor, out Label valueLabel, Func<Task> onClick)
        {
            var card = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceCard,
                BorderColor = BorderWarm,
                CornerRadius = 12,
                Margin = new Padding(6),
                Padding = new Padding(14, 10, 14, 10),
                Cursor = Cursors.Hand
            };

            var topAccent = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = accentColor, Cursor = Cursors.Hand };
            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                ForeColor = CoffeeMuted,
                Dock = DockStyle.Top,
                Height = 22,
                Padding = new Padding(0, 5, 0, 0),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            valueLabel = new Label
            {
                Text = "0",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = CoffeeDark,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            var lblSub = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = AccentCaramel,
                Dock = DockStyle.Bottom,
                Height = 16,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };

            card.Controls.AddRange(new Control[] { valueLabel, lblSub, lblTitle, topAccent });

            foreach (var ctrl in new Control[] { card, topAccent, lblTitle, valueLabel, lblSub })
            {
                ctrl.MouseEnter += (_, _) => card.BackColor = SurfaceCardHover;
                ctrl.MouseLeave += (_, _) => card.BackColor = SurfaceCard;
                ctrl.Click += async (_, _) => await onClick();
            }

            return card;
        }

        private Panel CreateGraphCard(
            int index,
            string title,
            string description,
            PaintEventHandler drawEvent,
            Action<Point> onChartClick,
            Func<Point, string?> onChartHover,
            Action onCardClick)
        {
            var container = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceCard,
                BorderColor = BorderWarm,
                CornerRadius = 14,
                Margin = new Padding(6),
                Padding = new Padding(14, 12, 14, 12),
                Cursor = Cursors.Hand
            };

            var lblTitle = new Label
            {
                Text = title + "  ↗",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = CoffeeDark,
                Dock = DockStyle.Top,
                Height = 26,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };

            var chartArea = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = SurfaceInset,
                Cursor = Cursors.Hand
            };
            chartArea.Paint += drawEvent;
            chartArea.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    ShowGraphAnalysis(index, () => onChartClick(e.Location));
            };
            chartArea.MouseMove += (_, e) =>
            {
                string tip = onChartHover(e.Location) ?? string.Empty;
                if (!string.Equals(tip, _lastTooltipText, StringComparison.Ordinal))
                {
                    _lastTooltipText = tip;
                    _chartToolTip.SetToolTip(chartArea, tip);
                }
            };
            chartArea.MouseLeave += (_, _) =>
            {
                _lastTooltipText = string.Empty;
                container.BackColor = SurfaceCard;
            };
            chartArea.MouseEnter += (_, _) => container.BackColor = SurfaceCardHover;
            _chartCanvases[index] = chartArea;

            var descBox = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = SurfaceInset,
                Padding = new Padding(10, 6, 10, 6),
                Cursor = Cursors.Hand
            };
            var lblDesc = new Label
            {
                Text = description,
                Font = new Font("Segoe UI", 8.2f),
                ForeColor = CoffeeMuted,
                Dock = DockStyle.Fill,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            descBox.Controls.Add(lblDesc);

            container.Controls.AddRange(new Control[] { chartArea, descBox, lblTitle });
            chartArea.BringToFront();

            foreach (var ctrl in new Control[] { container, lblTitle, descBox, lblDesc })
            {
                ctrl.MouseEnter += (_, _) => container.BackColor = SurfaceCardHover;
                ctrl.MouseLeave += (_, _) => container.BackColor = SurfaceCard;
                ctrl.Click += (_, _) => onCardClick();
            }

            return container;
        }

        private void DrawMonthlySalesTrend(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _monthlyHitTargets.Clear();

            if (_monthlySalesSeries.Count == 0)
            {
                DrawEmptyState(g, p, "No purchase data yet");
                return;
            }

            var plot = new Rectangle(42, 22, p.Width - 62, p.Height - 48);
            using var axisPen = new Pen(BorderWarm, 1);
            g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

            decimal maxVal = Math.Max(1m, _monthlySalesSeries.Max(x => x.Value));
            var pts = _monthlySalesSeries.Select((item, idx) => new PointF(
                _monthlySalesSeries.Count == 1
                    ? plot.Left + plot.Width / 2f
                    : plot.Left + (float)idx / (_monthlySalesSeries.Count - 1) * plot.Width,
                plot.Bottom - (float)(item.Value / maxVal) * (plot.Height - 18)
            )).ToList();

            if (pts.Count >= 2)
            {
                using var linePen = new Pen(AccentGold, 2.5f);
                g.DrawLines(linePen, pts.ToArray());
            }

            using var dotBrush = new SolidBrush(AccentCaramel);
            using var ringPen = new Pen(Color.White, 1.5f);
            using var valBrush = new SolidBrush(CoffeeDark);
            using var lblBrush = new SolidBrush(CoffeeMuted);
            using var font = new Font("Segoe UI", 8f);
            using var valFont = new Font("Segoe UI", 8f, FontStyle.Bold);

            float halfBand = _monthlySalesSeries.Count > 1
                ? Math.Max(18f, (float)plot.Width / (_monthlySalesSeries.Count - 1) / 2f)
                : plot.Width / 2f;

            for (int i = 0; i < pts.Count; i++)
            {
                g.FillEllipse(dotBrush, pts[i].X - 5f, pts[i].Y - 5f, 10, 10);
                g.DrawEllipse(ringPen, pts[i].X - 5f, pts[i].Y - 5f, 10, 10);
                g.DrawString($"₱{_monthlySalesSeries[i].Value:N0}", valFont, valBrush, pts[i].X - 22, pts[i].Y - 20);
                g.DrawString(_monthlySalesSeries[i].Label, font, lblBrush, pts[i].X - 18, plot.Bottom + 6);

                var hitRect = new RectangleF(pts[i].X - halfBand, plot.Top, halfBand * 2f, plot.Height + 24);
                _monthlyHitTargets.Add((hitRect, _monthlySalesSeries[i].Year, _monthlySalesSeries[i].Month, _monthlySalesSeries[i].Label));
            }
        }

        private void DrawTopProductsChart(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            _topProductHitTargets.Clear();
            var simpleSeries = _topProductsSeries.Select(x => (x.Label, x.Value)).ToList();
            var rects = DrawVerticalBars(e.Graphics, p, simpleSeries, AccentGold, false);
            for (int i = 0; i < rects.Count && i < _topProductsSeries.Count; i++)
                _topProductHitTargets.Add((rects[i], _topProductsSeries[i].ProductId, _topProductsSeries[i].Label));
        }

        private void DrawCustomerSegmentsPie(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _segmentHitTargets.Clear();
            _segmentPieRect = RectangleF.Empty;

            decimal total = _segmentSeries.Sum(s => s.Value);
            if (total <= 0)
            {
                DrawEmptyState(g, p, "No customer records yet");
                return;
            }

            int dia = Math.Min(p.Height - 28, (p.Width / 2) - 20);
            if (dia < 40) return;

            var pieRect = new Rectangle(18, (p.Height - dia) / 2, dia, dia);
            _segmentPieRect = pieRect;

            float startAngle = -90f;
            int legendX = pieRect.Right + 18;
            int legendY = 24;
            using var font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            using var textBrush = new SolidBrush(CoffeeDark);
            using var borderPen = new Pen(SurfaceInset, 1.5f);

            foreach (var seg in _segmentSeries)
            {
                float sweep = (float)(seg.Value / total) * 360f;
                using var brush = new SolidBrush(seg.Color);
                if (sweep > 0)
                {
                    g.FillPie(brush, pieRect, startAngle, sweep);
                    g.DrawPie(borderPen, pieRect, startAngle, sweep);
                }

                g.FillRectangle(brush, legendX, legendY + 3, 12, 12);
                int pct = (int)Math.Round((seg.Value / total) * 100);
                string legendText = $"{seg.Label}: {seg.Value:0} ({pct}%)";
                g.DrawString(legendText, font, textBrush, legendX + 18, legendY);

                var legendRect = new RectangleF(legendX, legendY - 2, Math.Max(120, p.Width - legendX - 8), 24);
                _segmentHitTargets.Add((startAngle, sweep, legendRect, seg.Label));

                legendY += 30;
                startAngle += sweep;
            }
        }

        private void DrawTopSpendersChart(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            _topSpenderHitTargets.Clear();
            var rects = DrawVerticalBars(e.Graphics, p, _topSpendersSeries, AccentEmerald, true);
            for (int i = 0; i < rects.Count && i < _topSpendersSeries.Count; i++)
                _topSpenderHitTargets.Add((rects[i], _topSpendersSeries[i].Label));
        }

        private void DrawPaymentMethodsChart(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            _paymentMethodHitTargets.Clear();
            var rects = DrawVerticalBars(e.Graphics, p, _paymentMethodSeries, AccentSky, false);
            for (int i = 0; i < rects.Count && i < _paymentMethodSeries.Count; i++)
                _paymentMethodHitTargets.Add((rects[i], _paymentMethodSeries[i].Label));
        }

        private void DrawSupportBreakdownChart(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            _supportTypeHitTargets.Clear();
            var rects = DrawVerticalBars(e.Graphics, p, _supportTypeSeries, AccentCaramel, false);
            for (int i = 0; i < rects.Count && i < _supportTypeSeries.Count; i++)
                _supportTypeHitTargets.Add((rects[i], _supportTypeSeries[i].Label));
        }

        private static List<RectangleF> DrawVerticalBars(
            Graphics g,
            Panel p,
            List<(string Label, decimal Value)> items,
            Color barColor,
            bool isCurrency)
        {
            var hitRects = new List<RectangleF>();
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (items.Count == 0)
            {
                DrawEmptyState(g, p, "No data available");
                return hitRects;
            }

            var plot = new Rectangle(32, 22, p.Width - 48, p.Height - 58);
            using var axisPen = new Pen(BorderWarm, 1);
            g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

            decimal maxVal = Math.Max(1m, items.Max(x => x.Value));
            float slotW = (float)plot.Width / items.Count;
            float barW = Math.Min(38f, slotW * 0.52f);

            using var brush = new SolidBrush(barColor);
            using var valBrush = new SolidBrush(CoffeeDark);
            using var lblBrush = new SolidBrush(CoffeeMuted);
            using var font = new Font("Segoe UI", 7.6f);
            using var valFont = new Font("Segoe UI", 8f, FontStyle.Bold);
            using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

            for (int i = 0; i < items.Count; i++)
            {
                float slotLeft = plot.Left + i * slotW;
                float x = slotLeft + (slotW - barW) / 2f;
                float h = (float)(items[i].Value / maxVal) * (plot.Height - 22);
                float y = plot.Bottom - h;

                g.FillRectangle(brush, x, y, barW, Math.Max(3f, h));

                string valText = isCurrency ? $"₱{items[i].Value:N0}" : items[i].Value.ToString("0");
                g.DrawString(valText, valFont, valBrush, new RectangleF(slotLeft, y - 18, slotW, 16), sfCenter);
                g.DrawString(items[i].Label, font, lblBrush, new RectangleF(slotLeft + 2, plot.Bottom + 4, slotW - 4, 26), sfCenter);

                hitRects.Add(new RectangleF(slotLeft, plot.Top, slotW, plot.Height + 30));
            }

            return hitRects;
        }

        private static void DrawEmptyState(Graphics g, Panel p, string msg)
        {
            using var f = new Font("Segoe UI", 9.5f, FontStyle.Italic);
            using var brush = new SolidBrush(CoffeeMuted);
            var sz = g.MeasureString(msg, f);
            g.DrawString(msg, f, brush, (p.Width - sz.Width) / 2f, (p.Height - sz.Height) / 2f);
        }

        private static void DrawRoundedBorder(Graphics g, Rectangle bounds, int radius, Color borderColor)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            using var path = CreateRoundedPath(rect, radius);
            using var pen = new Pen(borderColor, 1f);
            g.DrawPath(pen, path);
        }

        private static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _chartToolTip.Dispose();
            base.Dispose(disposing);
        }

        private sealed class DoubleBufferedPanel : Panel
        {
            public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        private sealed class RoundedCardPanel : Panel
        {
            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int CornerRadius { get; set; } = 12;

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public Color BorderColor { get; set; } = BorderWarm;

            public RoundedCardPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                DrawRoundedBorder(e.Graphics, ClientRectangle, CornerRadius, BorderColor);
            }
        }

        private sealed record PurchaseDrillRow(
            int PurchaseId,
            DateTime PurchaseDate,
            string CustomerName,
            string ProductSummary,
            int Quantity,
            decimal TotalAmount);

        private sealed record PaymentDrillRow(
            int PaymentId,
            DateTime PaymentDate,
            string CustomerName,
            string PaymentMethod,
            string Status,
            decimal Amount);

        private sealed record ProductDrillRow(
            int ProductId,
            string ProductName,
            string Category,
            decimal Price,
            decimal TotalUnitsSold);

        private sealed record CustomerDrillRow(
            int CustomerId,
            string FullName,
            string Segment,
            string MonthlyCoffeeDisplay,
            int LoyaltyPoints,
            decimal TotalSpent,
            string LastActivityDisplay,
            bool IsLoyalVip,
            bool IsInactive);

        private sealed record SupportDrillRow(
            int Id,
            string CustomerName,
            string Type,
            string Status,
            string Message);
    }
}