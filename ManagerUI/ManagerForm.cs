using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI;

namespace ManagerUI
{
    public partial class ManagerForm : Form
    {
        private readonly ApiService _apiService;
        private readonly string _user;
        private Panel? pnlSidebarRef, pnlMainContent, pnlDashboard, pnlReports, pnlRetentions, pnlProducts, pnlTickets, pnlPurchases, pnlPayments;
        private Button? btnNavDashboard, btnNavReports, btnNavRetentions, btnNavPurchases, btnNavPayments, btnNavProducts, btnNavTickets;
        private PaymentsViewControl? _paymentsControl;

        // Dashboard 4 KPI & 6 Graph Controls
        private Label? lblKpi1, lblKpi2, lblKpi3, lblKpi4;
        private readonly Panel[] _chartCanvases = new Panel[6];

        // Server-Returned BI & Retention DTOs
        private ComprehensiveBiDashboardDto _biDashboard = new();
        private List<Product> _cachedProducts = new();
        private List<PurchaseDto> _allPurchases = new();

        // Graph Series Populated Directly From Backend DTOs
        private List<(string Label, decimal Value)> _monthlySalesSeries = new();
        private List<(string Label, decimal Value)> _topProductsSeries = new();
        private List<(string Label, decimal Value, Color Color)> _segmentSeries = new();
        private List<(string Label, decimal Value)> _topSpendersSeries = new();
        private List<(string Label, decimal Value)> _paymentMethodSeries = new();
        private List<(string Label, decimal Value)> _supportTypeSeries = new();

        // Retention & Reports Controls
        private TabControl? retentionTabs;
        private NumericUpDown numMinOrders = null!, numMinSpend = null!, numInactiveDays = null!;
        private DataGridView gridVipCustomers = null!, gridInactiveCustomers = null!;
        private DataGridView? gridRetentionAuditLog, gridProducts, gridPendingTickets, gridResolvedTickets, gridPurchases;
        private ComboBox cmbReportType = null!;
        private DateTimePicker dtpReportFrom = null!, dtpReportTo = null!;
        private TextBox txtFullReport = null!;
        private DataGridView gridReportPreview = null!;
        private GeneratedReportDto? _lastGeneratedReport;

        private readonly Color bgColor = Color.FromArgb(245, 247, 250);
        private readonly Color sidebarColor = Color.FromArgb(92, 58, 33);
        private readonly Color primaryColor = Color.FromArgb(245, 158, 11);
        private readonly Color textColor = Color.FromArgb(30, 41, 59);
        private readonly Color textMuted = Color.FromArgb(100, 116, 139);
        private readonly Color sidebarTextColor = Color.FromArgb(245, 235, 225);

        private static readonly string[] RetentionOfferOptions =
        {
            "Free Regular Coffee",
            "Buy 1 Get 1 Drink",
            "Free Pastry with Any Coffee",
            "₱50 OFF Next Purchase",
            "Double Loyalty Points",
            "Free Upsize on Any Drink"
        };

        public ManagerForm(ApiService apiService)
        {
            _apiService = apiService;
            _user = apiService.Username;
            SetupUI();
            this.Shown += async (_, _) => await LoadAllDataAsync();
        }

        public ManagerForm(string username)
        {
            _user = username;
            _apiService = new ApiService("TenantA", username, "Manager");
            SetupUI();
            this.Shown += async (_, _) => await LoadAllDataAsync();
        }

        private async Task LoadAllDataAsync()
        {
            await LoadProducts();
            await LoadPurchases();
            await LoadDashboardData();
            await LoadRetentions();
            await LoadTickets();
        }

        private void SetupUI()
        {
            this.Text = $"Kopi & Co - Manager BI Portal ({_user})";
            DialogHelper.ApplyStandardWindowSize(this);
            this.BackColor = bgColor;
            this.Font = new Font("Segoe UI", 10f);

            pnlSidebarRef = new Panel { Dock = DockStyle.Left, Width = 250, BackColor = sidebarColor };
            this.Controls.Add(pnlSidebarRef);

            Panel pnlLogoBg = new Panel { Location = new Point(20, 20), Size = new Size(50, 50), BackColor = Color.White };
            try { pnlLogoBg.Controls.Add(new PictureBox { Image = Image.FromFile("Resources/logo.png"), SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill, Padding = new Padding(2) }); }
            catch { pnlLogoBg.Controls.Add(new Label { Text = "☕", Font = new Font("Segoe UI", 20f), ForeColor = primaryColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter }); }
            pnlSidebarRef.Controls.Add(pnlLogoBg);
            pnlSidebarRef.Controls.Add(new Label { Text = "Kopi & Co", Font = new Font("Segoe UI", 18f, FontStyle.Bold), ForeColor = Color.White, Location = new Point(80, 25), Width = 160, Height = 30, TextAlign = ContentAlignment.MiddleLeft });
            pnlSidebarRef.Controls.Add(new Label { Text = "MANAGER PORTAL", Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = primaryColor, Location = new Point(85, 60), AutoSize = true });

            btnNavDashboard = AddSidebarButton(pnlSidebarRef, "📊  Dashboard", 120, async (_, _) => { ShowPanel(pnlDashboard, btnNavDashboard); await LoadDashboardData(); });
            btnNavReports = AddSidebarButton(pnlSidebarRef, "📈  Reports", 172, async (_, _) => { ShowPanel(pnlReports, btnNavReports); await LoadReports(); });
            btnNavRetentions = AddSidebarButton(pnlSidebarRef, "🎯  Retention Actions", 224, async (_, _) => { ShowPanel(pnlRetentions, btnNavRetentions); await LoadRetentions(); });
            btnNavPurchases = AddSidebarButton(pnlSidebarRef, "🛒  Purchases", 276, async (_, _) => { ShowPanel(pnlPurchases, btnNavPurchases); await LoadPurchases(); });
            btnNavPayments = AddSidebarButton(pnlSidebarRef, "💳  Payments", 328, async (_, _) => { ShowPanel(pnlPayments, btnNavPayments); if (_paymentsControl != null) await _paymentsControl.ReloadAsync(); });
            btnNavProducts = AddSidebarButton(pnlSidebarRef, "☕  Products", 380, async (_, _) => { ShowPanel(pnlProducts, btnNavProducts); await LoadProducts(); });
            btnNavTickets = AddSidebarButton(pnlSidebarRef, "💬  Customer Support", 432, async (_, _) => { ShowPanel(pnlTickets, btnNavTickets); await LoadTickets(); });

            Button btnLogout = new Button { Text = "🚪 Logout", Dock = DockStyle.Bottom, Height = 50, FlatStyle = FlatStyle.Flat, BackColor = sidebarColor, ForeColor = Color.White, Font = new Font("Segoe UI", 10f), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(30, 0, 0, 0) };
            btnLogout.FlatAppearance.BorderSize = 0;
            btnLogout.FlatAppearance.MouseOverBackColor = Color.FromArgb(75, 45, 25);
            btnLogout.Click += (_, _) => { this.Close(); };
            pnlSidebarRef.Controls.Add(btnLogout);

            pnlMainContent = new Panel { Dock = DockStyle.Fill };
            this.Controls.Add(pnlMainContent);
            pnlMainContent.BringToFront();

            pnlDashboard = CreateBiDashboard();
            pnlReports = CreateReportsView();
            pnlRetentions = CreateRetentionsView();
            pnlPurchases = CreatePurchasesView();
            pnlPayments = CreatePaymentsView();
            pnlProducts = CreateProductsView();
            pnlTickets = CreateTicketsView();

            pnlMainContent.Controls.AddRange(new Control[] { pnlDashboard, pnlReports, pnlRetentions, pnlPurchases, pnlPayments, pnlProducts, pnlTickets });
            ShowPanel(pnlDashboard, btnNavDashboard);
        }

        private Button AddSidebarButton(Panel parent, string text, int yPos, EventHandler clickEvent)
        {
            Button btn = new Button
            {
                Text = text,
                Location = new Point(0, yPos),
                Size = new Size(250, 48),
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(30, 0, 0, 0),
                Font = new Font("Segoe UI", 11f),
                ForeColor = sidebarTextColor,
                BackColor = sidebarColor,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(75, 45, 25);
            btn.Click += clickEvent;
            parent.Controls.Add(btn);
            return btn;
        }

        private void ShowPanel(Panel? targetPanel, Button? activeNavButton = null)
        {
            if (pnlDashboard != null) pnlDashboard.Visible = false;
            if (pnlReports != null) pnlReports.Visible = false;
            if (pnlRetentions != null) pnlRetentions.Visible = false;
            if (pnlPurchases != null) pnlPurchases.Visible = false;
            if (pnlPayments != null) pnlPayments.Visible = false;
            if (pnlProducts != null) pnlProducts.Visible = false;
            if (pnlTickets != null) pnlTickets.Visible = false;

            if (targetPanel != null)
            {
                targetPanel.Visible = true;
                targetPanel.BringToFront();
            }

            if (pnlSidebarRef != null && activeNavButton != null)
            {
                foreach (Control c in pnlSidebarRef.Controls)
                {
                    if (c is Button b && b.Dock == DockStyle.None)
                    {
                        b.BackColor = sidebarColor;
                        b.ForeColor = sidebarTextColor;
                        b.Font = new Font("Segoe UI", 11f, FontStyle.Regular);
                    }
                }
                activeNavButton.BackColor = primaryColor;
                activeNavButton.ForeColor = Color.White;
                activeNavButton.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            }
        }

        private async Task NavigateToPurchasesAsync()
        {
            ShowPanel(pnlPurchases, btnNavPurchases);
            await LoadPurchases();
        }

        private async Task NavigateToPaymentsAsync()
        {
            ShowPanel(pnlPayments, btnNavPayments);
            if (_paymentsControl != null) await _paymentsControl.ReloadAsync();
        }

        private async Task NavigateToRetentionTabAsync(int tabIndex)
        {
            ShowPanel(pnlRetentions, btnNavRetentions);
            if (retentionTabs != null && tabIndex >= 0 && tabIndex < retentionTabs.TabPages.Count)
                retentionTabs.SelectedIndex = tabIndex;
            await LoadRetentions();
        }

        private async Task NavigateToProductsAsync()
        {
            ShowPanel(pnlProducts, btnNavProducts);
            await LoadProducts();
        }

        private async Task NavigateToTicketsAsync()
        {
            ShowPanel(pnlTickets, btnNavTickets);
            await LoadTickets();
        }

        // 1. BI DASHBOARD (4 KPIs & 6 GDI+ GRAPHS)

        private Panel CreateBiDashboard()
        {
            Panel pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill, Padding = new Padding(30, 20, 30, 24) };
            var headerBar = new Panel { Dock = DockStyle.Top, Height = 52 };
            headerBar.Controls.Add(new Label { Text = "Business Intelligence Dashboard", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Left, AutoSize = true });
            var btnRefresh = new Button { Text = "🔄 Refresh BI Data", Dock = DockStyle.Right, Width = 160, BackColor = sidebarColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += async (_, _) => await LoadAllDataAsync();
            headerBar.Controls.Add(btnRefresh);

            TableLayoutPanel tlpKpis = new TableLayoutPanel { Dock = DockStyle.Top, Height = 114, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 6, 0, 8) };
            for (int i = 0; i < 4; i++) tlpKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tlpKpis.Controls.Add(CreateKpiCard("Total Revenue", "All completed sales (Click →)", Color.FromArgb(22, 163, 74), out lblKpi1, async () => await NavigateToPurchasesAsync()), 0, 0);
            tlpKpis.Controls.Add(CreateKpiCard("Customer Retention Rate", "Server BI retention metric (Click →)", sidebarColor, out lblKpi2, async () => await NavigateToRetentionTabAsync(0)), 1, 0);
            tlpKpis.Controls.Add(CreateKpiCard("VIP / Loyal Customers", "Backend BI segment (Click →)", primaryColor, out lblKpi3, async () => await NavigateToRetentionTabAsync(0)), 2, 0);
            tlpKpis.Controls.Add(CreateKpiCard("Inactive Customers", "No purchase in 30+ days (Click →)", Color.FromArgb(220, 38, 38), out lblKpi4, async () => await NavigateToRetentionTabAsync(1)), 3, 0);

            var lblSectionHint = new Label
            {
                Text = "📊 Business Performance & Customer Insights (Click any card or graph to inspect details • Scroll horizontally →)",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = textColor,
                Dock = DockStyle.Top,
                Height = 32,
                Padding = new Padding(0, 6, 0, 0)
            };

            FlowLayoutPanel flpGraphs = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.FromArgb(236, 240, 246),
                Padding = new Padding(12)
            };
            flpGraphs.MouseWheel += (_, e) =>
            {
                int nextX = Math.Max(0, -flpGraphs.AutoScrollPosition.X - e.Delta);
                flpGraphs.AutoScrollPosition = new Point(nextX, 0);
            };

            flpGraphs.Controls.Add(CreateGraphCard(
                0,
                "1. Monthly Sales Revenue Trend  ↗",
                "Shows how much money the coffee shop earns each month. Click to view all customer purchases.",
                DrawMonthlySalesTrend,
                async () => await NavigateToPurchasesAsync()));

            flpGraphs.Controls.Add(CreateGraphCard(
                1,
                "2. Top 5 Best-Selling Products  ↗",
                "Shows the five most ordered drinks or pastries by name. Click to manage coffee products.",
                DrawTopProductsChart,
                async () => await NavigateToProductsAsync()));

            flpGraphs.Controls.Add(CreateGraphCard(
                2,
                "3. Customer Retention Segments  ↗",
                "Groups customers into VIPs, regular buyers, inactive (30+ days), and new signups. Click to open Retention Actions.",
                DrawCustomerSegmentsPie,
                async () => await NavigateToRetentionTabAsync(0)));

            flpGraphs.Controls.Add(CreateGraphCard(
                3,
                "4. Top 5 High-Spending Customers  ↗",
                "Highlights the five customers who spend the most overall. Click to grant VIP loyalty rewards.",
                DrawTopSpendersChart,
                async () => await NavigateToRetentionTabAsync(0)));

            flpGraphs.Controls.Add(CreateGraphCard(
                4,
                "5. Payment Method Breakdown  ↗",
                "Shows how customers prefer to pay (Cash, GCash, Card, Maya). Click to inspect payment records.",
                DrawPaymentMethodsChart,
                async () => await NavigateToPaymentsAsync()));

            flpGraphs.Controls.Add(CreateGraphCard(
                5,
                "6. Customer Support Tickets by Type  ↗",
                "Counts customer inquiries, complaints, and feedback. Click to open Customer Support tickets.",
                DrawSupportBreakdownChart,
                async () => await NavigateToTicketsAsync()));

            pnl.Controls.AddRange(new Control[] { flpGraphs, lblSectionHint, tlpKpis, headerBar });
            flpGraphs.BringToFront();
            return pnl;
        }

        private Panel CreateKpiCard(string title, string subtitle, Color accentColor, out Label valueLabel, Func<Task> onClick)
        {
            Panel card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(5), Padding = new Padding(12, 8, 12, 8), Cursor = Cursors.Hand };
            card.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, Color.FromArgb(228, 232, 238), ButtonBorderStyle.Solid);
            Panel topBar = new Panel { Dock = DockStyle.Top, Height = 4, BackColor = accentColor, Cursor = Cursors.Hand };
            Label lblTitle = new Label { Text = title, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold), ForeColor = textMuted, Dock = DockStyle.Top, Height = 22, Padding = new Padding(0, 4, 0, 0), Cursor = Cursors.Hand };
            valueLabel = new Label
            {
                Text = "0",
                Font = new Font("Segoe UI", 17f, FontStyle.Bold),
                ForeColor = textColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.Hand
            };
            Label lblSub = new Label { Text = subtitle, Font = new Font("Segoe UI", 8f), ForeColor = textMuted, Dock = DockStyle.Bottom, Height = 16, Cursor = Cursors.Hand };
            card.Controls.AddRange(new Control[] { valueLabel, lblSub, lblTitle, topBar });

            void WireClickable(Control ctrl)
            {
                ctrl.MouseEnter += (_, _) => card.BackColor = Color.FromArgb(250, 251, 253);
                ctrl.MouseLeave += (_, _) => card.BackColor = Color.White;
                ctrl.Click += async (_, _) => await onClick();
            }
            WireClickable(card);
            WireClickable(topBar);
            WireClickable(lblTitle);
            WireClickable(valueLabel);
            WireClickable(lblSub);
            return card;
        }

        private Panel CreateGraphCard(int index, string title, string description, PaintEventHandler drawEvent, Func<Task> onClick)
        {
            Panel container = new Panel
            {
                Width = 460,
                Height = 430,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 14, 0),
                Padding = new Padding(14),
                Cursor = Cursors.Hand
            };
            container.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, container.ClientRectangle, Color.FromArgb(228, 232, 238), ButtonBorderStyle.Solid);

            Label lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = sidebarColor,
                Dock = DockStyle.Top,
                Height = 28,
                Cursor = Cursors.Hand
            };

            Panel chartArea = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(250, 251, 253),
                Cursor = Cursors.Hand
            };
            chartArea.Paint += drawEvent;
            _chartCanvases[index] = chartArea;

            Panel descBox = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(8, 6, 8, 6),
                Cursor = Cursors.Hand
            };
            Label lblDesc = new Label
            {
                Text = "What this means: " + description,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = textMuted,
                Dock = DockStyle.Fill,
                Cursor = Cursors.Hand
            };
            descBox.Controls.Add(lblDesc);

            container.Controls.AddRange(new Control[] { chartArea, descBox, lblTitle });
            chartArea.BringToFront();

            void WireGraphClick(Control ctrl)
            {
                ctrl.MouseEnter += (_, _) => container.BackColor = Color.FromArgb(252, 250, 246);
                ctrl.MouseLeave += (_, _) => container.BackColor = Color.White;
                ctrl.Click += async (_, _) => await onClick();
            }
            WireGraphClick(container);
            WireGraphClick(lblTitle);
            WireGraphClick(chartArea);
            WireGraphClick(descBox);
            WireGraphClick(lblDesc);
            return container;
        }

        private void DrawMonthlySalesTrend(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_monthlySalesSeries.Count == 0) { DrawEmptyState(g, p, "No purchase data yet"); return; }

            var plot = new Rectangle(48, 18, p.Width - 68, p.Height - 44);
            using var axisPen = new Pen(Color.FromArgb(210, 215, 222), 1);
            g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

            decimal maxVal = Math.Max(1m, _monthlySalesSeries.Max(x => x.Value));
            var pts = _monthlySalesSeries.Select((item, idx) => new PointF(
                _monthlySalesSeries.Count == 1 ? plot.Left + plot.Width / 2f : plot.Left + (float)idx / (_monthlySalesSeries.Count - 1) * plot.Width,
                plot.Bottom - (float)(item.Value / maxVal) * (plot.Height - 16)
            )).ToList();

            if (pts.Count >= 2)
                g.DrawLines(new Pen(sidebarColor, 2.5f), pts.ToArray());

            using var dotBrush = new SolidBrush(primaryColor);
            using var font = new Font("Segoe UI", 8f);
            for (int i = 0; i < pts.Count; i++)
            {
                g.FillEllipse(dotBrush, pts[i].X - 4.5f, pts[i].Y - 4.5f, 9, 9);
                g.DrawString(_monthlySalesSeries[i].Value.ToString("C0"), font, Brushes.Black, pts[i].X - 18, pts[i].Y - 18);
                g.DrawString(_monthlySalesSeries[i].Label, font, Brushes.DimGray, pts[i].X - 18, plot.Bottom + 6);
            }
        }

        private void DrawTopProductsChart(object? sender, PaintEventArgs e)
        {
            if (sender is Panel p) DrawVerticalBars(e.Graphics, p, _topProductsSeries, primaryColor, isCurrency: false);
        }

        private void DrawCustomerSegmentsPie(object? sender, PaintEventArgs e)
        {
            if (sender is not Panel p) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            decimal total = _segmentSeries.Sum(s => s.Value);
            if (total <= 0) { DrawEmptyState(g, p, "No customer records yet"); return; }

            int dia = Math.Min(p.Height - 30, (p.Width / 2) - 18);
            if (dia < 40) return;
            var pieRect = new Rectangle(16, (p.Height - dia) / 2, dia, dia);
            float startAngle = -90f;
            int legendX = pieRect.Right + 16;
            int legendY = 26;

            using var font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            foreach (var seg in _segmentSeries)
            {
                float sweep = (float)(seg.Value / total) * 360f;
                using var brush = new SolidBrush(seg.Color);
                if (sweep > 0)
                {
                    g.FillPie(brush, pieRect, startAngle, sweep);
                    g.DrawPie(Pens.White, pieRect, startAngle, sweep);
                }
                g.FillRectangle(brush, legendX, legendY + 3, 12, 12);
                int pct = (int)Math.Round((seg.Value / total) * 100);
                g.DrawString($"{seg.Label}: {seg.Value:0} ({pct}%)", font, Brushes.Black, legendX + 18, legendY);
                legendY += 32;
                startAngle += sweep;
            }
        }

        private void DrawTopSpendersChart(object? sender, PaintEventArgs e)
        {
            if (sender is Panel p) DrawVerticalBars(e.Graphics, p, _topSpendersSeries, Color.FromArgb(22, 163, 74), isCurrency: true);
        }

        private void DrawPaymentMethodsChart(object? sender, PaintEventArgs e)
        {
            if (sender is Panel p) DrawVerticalBars(e.Graphics, p, _paymentMethodSeries, Color.FromArgb(2, 132, 199), isCurrency: false);
        }

        private void DrawSupportBreakdownChart(object? sender, PaintEventArgs e)
        {
            if (sender is Panel p) DrawVerticalBars(e.Graphics, p, _supportTypeSeries, sidebarColor, isCurrency: false);
        }

        private void DrawVerticalBars(Graphics g, Panel p, List<(string Label, decimal Value)> items, Color barColor, bool isCurrency)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (items.Count == 0) { DrawEmptyState(g, p, "No data available"); return; }

            var plot = new Rectangle(36, 22, p.Width - 52, p.Height - 62);
            using var axisPen = new Pen(Color.FromArgb(210, 215, 222), 1);
            g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

            decimal maxVal = Math.Max(1m, items.Max(x => x.Value));
            float slotW = (float)plot.Width / items.Count;
            float barW = Math.Min(42f, slotW * 0.55f);

            using var brush = new SolidBrush(barColor);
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

                string valText = isCurrency ? items[i].Value.ToString("C0") : items[i].Value.ToString("0");
                var valRect = new RectangleF(slotLeft, y - 18, slotW, 16);
                g.DrawString(valText, valFont, Brushes.Black, valRect, sfCenter);

                var lblRect = new RectangleF(slotLeft + 2, plot.Bottom + 4, slotW - 4, 28);
                g.DrawString(items[i].Label, font, Brushes.DimGray, lblRect, sfCenter);
            }
        }

        private static void DrawEmptyState(Graphics g, Panel p, string msg)
        {
            using var f = new Font("Segoe UI", 9.5f, FontStyle.Italic);
            var sz = g.MeasureString(msg, f);
            g.DrawString(msg, f, Brushes.Gray, (p.Width - sz.Width) / 2f, (p.Height - sz.Height) / 2f);
        }

        private string ResolveProductName(int productId, string? existingName)
        {
            if (!string.IsNullOrWhiteSpace(existingName) && !existingName.StartsWith("Product #", StringComparison.OrdinalIgnoreCase))
                return existingName;
            var match = _cachedProducts.FirstOrDefault(p => p.ProductId == productId);
            if (match != null && !string.IsNullOrWhiteSpace(match.ProductName))
                return match.ProductName;
            return !string.IsNullOrWhiteSpace(existingName) ? existingName : $"Product #{productId}";
        }

        private string FormatPurchaseItemsSummary(PurchaseDto purchase)
        {
            if (purchase.Items != null && purchase.Items.Count > 0)
                return string.Join(", ", purchase.Items.Select(i => $"{i.Quantity}x {ResolveProductName(i.ProductId, i.ProductName)}"));
            return string.IsNullOrWhiteSpace(purchase.ItemsSummary) ? "—" : purchase.ItemsSummary;
        }

        private async Task LoadDashboardData()
        {
            try
            {
                if (_cachedProducts.Count == 0)
                    _cachedProducts = await _apiService.GetProductsAsync();

                int inactiveThreshold = numInactiveDays != null ? (int)numInactiveDays.Value : 30;
                _biDashboard = await _apiService.GetComprehensiveBiDashboardAsync(inactiveDays: inactiveThreshold);

                if (_allPurchases.Count == 0)
                    _allPurchases = await _apiService.GetPurchasesAsync();
                var payments = await _apiService.GetPaymentsAsync();

                decimal totalRevenue = _allPurchases
                    .Where(p => !p.IsArchived && !p.PaymentStatus.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                    .Sum(p => p.TotalAmount);

                int vipCount = _biDashboard.AllCustomerDetails.Count(c =>
                    c.Segment.Equals("VIP", StringComparison.OrdinalIgnoreCase) ||
                    c.Segment.Equals("High-Value", StringComparison.OrdinalIgnoreCase));

                if (lblKpi1 != null) lblKpi1.Text = totalRevenue.ToString("C2");
                if (lblKpi2 != null) lblKpi2.Text = $"{_biDashboard.CustomerRetentionRate:0.0}%";
                if (lblKpi3 != null) lblKpi3.Text = vipCount.ToString();
                if (lblKpi4 != null) lblKpi4.Text = _biDashboard.InactiveCustomers.ToString();

                // 1. Monthly Sales Revenue Trend
                _monthlySalesSeries = _allPurchases
                    .Where(p => !p.IsArchived && !p.PaymentStatus.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                    .GroupBy(p => new { p.PurchaseDate.Year, p.PurchaseDate.Month })
                    .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                    .TakeLast(6)
                    .Select(g => ($"{new DateTime(g.Key.Year, g.Key.Month, 1):MMM yy}", g.Sum(x => x.TotalAmount)))
                    .ToList();

                // 2. Top 5 Best-Selling Products (Includes Drink Name)
                _topProductsSeries = _biDashboard.ProductDrilldowns.Count > 0
                    ? _biDashboard.ProductDrilldowns
                        .OrderByDescending(p => p.TotalQuantity)
                        .Take(5)
                        .Select(p => (ResolveProductName(p.ProductId, p.ProductName), (decimal)p.TotalQuantity))
                        .ToList()
                    : _biDashboard.MostPreferredProducts
                        .Take(5)
                        .Select(p => (p.Label, p.Value))
                        .ToList();

                // 3. Customer Retention Segments
                var palette = new[]
                {
                    Color.FromArgb(22, 163, 74),
                    Color.FromArgb(2, 132, 199),
                    Color.FromArgb(220, 38, 38),
                    Color.FromArgb(245, 158, 11),
                    Color.FromArgb(148, 163, 184)
                };
                _segmentSeries = _biDashboard.CustomerSegmentation
                    .Select((s, idx) => (s.Label, s.Value, palette[idx % palette.Length]))
                    .ToList();

                // 4. Top 5 High-Spending Customers
                _topSpendersSeries = _biDashboard.AllCustomerDetails
                    .Where(c => c.TotalSpent > 0)
                    .OrderByDescending(c => c.TotalSpent)
                    .Take(5)
                    .Select(c => (c.CustomerName, c.TotalSpent))
                    .ToList();

                // 5. Payment Method Breakdown
                _paymentMethodSeries = payments
                    .Where(p => !p.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                    .GroupBy(p => string.IsNullOrWhiteSpace(p.PaymentMethod) ? "Other" : p.PaymentMethod)
                    .Select(g => (g.Key, (decimal)g.Count()))
                    .OrderByDescending(x => x.Item2)
                    .ToList();

                // 6. Customer Support Tickets by Type
                _supportTypeSeries = _biDashboard.SupportAnalysis
                    .Select(sb => (sb.Label, sb.Value))
                    .ToList();

                foreach (var canvas in _chartCanvases)
                    canvas?.Invalidate();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"LoadDashboardData error: {ex.Message}");
            }
        }

        
        // 2. RETENTION SECTION
    
        private Panel CreateRetentionsView()
        {
            Panel pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 24) };
            pnl.Controls.Add(new Label { Text = "Customer Retention Actions", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Top, Height = 48 });

            retentionTabs = new TabControl { Dock = DockStyle.Fill };
            retentionTabs.SelectedIndexChanged += (_, _) => BindRetentionGridsFromServerDto();

            // TAB 1: Loyal Customers
            var tabLoyal = new TabPage("⭐ Loyal Customers");
            var barLoyal = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.White, Padding = new Padding(10) };
            numMinOrders = new NumericUpDown { Location = new Point(120, 14), Width = 60, Minimum = 1, Maximum = 1000, Value = 1 };
            numMinSpend = new NumericUpDown { Location = new Point(280, 14), Width = 90, Minimum = 0, Maximum = 1000000, Increment = 100, Value = 0 };
            numMinOrders.ValueChanged += (_, _) => BindRetentionGridsFromServerDto();
            numMinSpend.ValueChanged += (_, _) => BindRetentionGridsFromServerDto();

            var btnFilterLoyal = new Button { Text = "🔍 Refresh", Location = new Point(382, 12), Width = 105, Height = 29, BackColor = sidebarColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            btnFilterLoyal.FlatAppearance.BorderSize = 0;
            btnFilterLoyal.Click += async (_, _) => await LoadRetentions();

            var btnGrantReward = new Button { Text = "🎁 Grant Loyalty Reward", Location = new Point(498, 12), Width = 215, Height = 29, BackColor = Color.FromArgb(22, 163, 74), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnGrantReward.FlatAppearance.BorderSize = 0;
            btnGrantReward.Click += async (_, _) => await ShowLoyalRewardPopupAsync();

            barLoyal.Controls.AddRange(new Control[]
            {
                new Label { Text = "Min Purchases:", Location = new Point(12, 17), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) }, numMinOrders,
                new Label { Text = "And Min Spend:", Location = new Point(188, 17), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) }, numMinSpend,
                btnFilterLoyal, btnGrantReward
            });

            gridVipCustomers = DialogHelper.CreateCenteredGrid();
            gridVipCustomers.AutoGenerateColumns = true;
            tabLoyal.Controls.AddRange(new Control[] { gridVipCustomers, barLoyal });
            gridVipCustomers.BringToFront();

            // TAB 2: Inactive Customers 
            var tabInactive = new TabPage("⏰ Inactive Customers");
            var barInactive = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.White, Padding = new Padding(10) };
            numInactiveDays = new NumericUpDown { Location = new Point(170, 14), Width = 65, Minimum = 1, Maximum = 365, Value = 30 };

            var btnFilterInactive = new Button { Text = "🔍 Refresh", Location = new Point(248, 12), Width = 105, Height = 29, BackColor = sidebarColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            btnFilterInactive.FlatAppearance.BorderSize = 0;
            btnFilterInactive.Click += async (_, _) => await LoadRetentions();

            var btnSendReturningOffer = new Button { Text = "📣 Send Returning Promo", Location = new Point(365, 12), Width = 215, Height = 29, BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnSendReturningOffer.FlatAppearance.BorderSize = 0;
            btnSendReturningOffer.Click += async (_, _) => await ShowReturningPromoPopupAsync();

            barInactive.Controls.AddRange(new Control[]
            {
                new Label { Text = "Inactive Threshold (Days):", Location = new Point(12, 17), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) }, numInactiveDays,
                btnFilterInactive, btnSendReturningOffer
            });

            gridInactiveCustomers = DialogHelper.CreateCenteredGrid();
            gridInactiveCustomers.AutoGenerateColumns = true;
            tabInactive.Controls.AddRange(new Control[] { gridInactiveCustomers, barInactive });
            gridInactiveCustomers.BringToFront();

            // TAB 3: Retention Audit Log 
            var tabAudit = new TabPage("📋 Retention Audit Log");
            var barAudit = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.White, Padding = new Padding(10) };
            var lblAuditInfo = new Label
            {
                Text = "Audit history of granted Loyalty Rewards & Returning Promos (Double-click any row to view full details):",
                Location = new Point(12, 17),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                ForeColor = textColor
            };
            var btnRefreshAudit = new Button { Text = "🔄 Refresh Log", Location = new Point(685, 12), Width = 130, Height = 29, BackColor = sidebarColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            btnRefreshAudit.FlatAppearance.BorderSize = 0;
            btnRefreshAudit.Click += async (_, _) => await LoadRetentions();
            barAudit.Controls.AddRange(new Control[] { lblAuditInfo, btnRefreshAudit });

            gridRetentionAuditLog = DialogHelper.CreateCenteredGrid();
            gridRetentionAuditLog.AutoGenerateColumns = true;
            gridRetentionAuditLog.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex < 0) return;
                var row = gridRetentionAuditLog.Rows[e.RowIndex];
                string dateVal = row.Cells["Date"]?.Value?.ToString() ?? "";
                string typeVal = row.Cells["Type"]?.Value?.ToString() ?? "";
                string targetVal = row.Cells["CustomerOrCampaign"]?.Value?.ToString() ?? "";
                string offerVal = row.Cells["OfferGiven"]?.Value?.ToString() ?? "";
                string reasonVal = row.Cells["AuditReason"]?.Value?.ToString() ?? "";
                string byVal = row.Cells["GrantedBy"]?.Value?.ToString() ?? "";

                ShowRetentionAuditDetailPopup(dateVal, typeVal, targetVal, offerVal, reasonVal, byVal);
            };

            tabAudit.Controls.AddRange(new Control[] { gridRetentionAuditLog, barAudit });
            gridRetentionAuditLog.BringToFront();

            retentionTabs.TabPages.AddRange(new[] { tabLoyal, tabInactive, tabAudit });
            pnl.Controls.Add(retentionTabs);
            retentionTabs.BringToFront();
            return pnl;
        }

        private void ShowRetentionAuditDetailPopup(string date, string type, string recipient, string offer, string reason, string grantedBy)
        {
            using Form popup = new Form
            {
                Text = "Retention Audit Details",
                ClientSize = new Size(440, 355),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = bgColor
            };

            var txtDetails = new TextBox
            {
                Location = new Point(20, 20),
                Width = 400,
                Height = 260,
                Multiline = true,
                ReadOnly = true,
                BackColor = Color.White,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 9.5f),
                Text =
                    $"Date & Time:          {date}\r\n" +
                    $"Retention Type:       {type}\r\n" +
                    $"Customer / Campaign:  {recipient}\r\n" +
                    $"Offer Given:          {offer}\r\n" +
                    $"Granted By:           {grantedBy}\r\n\r\n" +
                    $"Audit Reason:\r\n{reason}"
            };

            var btnClose = new Button
            {
                Text = "Close",
                Location = new Point(20, 295),
                Width = 400,
                Height = 40,
                BackColor = sidebarColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (_, _) => popup.Close();

            popup.Controls.AddRange(new Control[] { txtDetails, btnClose });
            popup.ShowDialog(this);
        }

        private async Task LoadRetentions()
        {
            try
            {
                int inactiveThreshold = numInactiveDays != null ? (int)numInactiveDays.Value : 30;
                _biDashboard = await _apiService.GetComprehensiveBiDashboardAsync(inactiveDays: inactiveThreshold);
                BindRetentionGridsFromServerDto();

                var rewards = await _apiService.GetLoyaltyRewardsAsync();
                var redemptions = await _apiService.GetRewardRedemptionsAsync();
                var promos = await _apiService.GetSegmentPromotionsAsync();

                var auditEntries = new List<RetentionAuditRow>();

                foreach (var r in redemptions)
                {
                    var matchingReward = rewards.FirstOrDefault(rw => rw.LoyaltyRewardId == r.LoyaltyRewardId || rw.RewardName == r.RewardName);
                    auditEntries.Add(new RetentionAuditRow
                    {
                        Timestamp = r.RedeemedAt,
                        RetentionType = "Loyal Customer Reward",
                        RecipientOrTarget = r.CustomerName,
                        OfferGiven = matchingReward != null ? $"{r.RewardName} ({matchingReward.RewardValueDisplay})" : r.RewardName,
                        AuditReason = matchingReward?.Description ?? "Loyalty reward granted to frequent/VIP customer.",
                        GrantedBy = string.IsNullOrWhiteSpace(r.RedeemedBy) ? _user : r.RedeemedBy
                    });
                }

                foreach (var rw in rewards)
                {
                    if (!redemptions.Any(rd => rd.LoyaltyRewardId == rw.LoyaltyRewardId || rd.RewardName == rw.RewardName))
                    {
                        auditEntries.Add(new RetentionAuditRow
                        {
                            Timestamp = DateTime.Now,
                            RetentionType = "Loyal Customer Reward",
                            RecipientOrTarget = rw.RewardName,
                            OfferGiven = rw.RewardValueDisplay,
                            AuditReason = rw.Description,
                            GrantedBy = _user
                        });
                    }
                }

                foreach (var p in promos)
                {
                    auditEntries.Add(new RetentionAuditRow
                    {
                        Timestamp = p.StartDate,
                        RetentionType = "Returning / Inactive Promo",
                        RecipientOrTarget = $"{p.PromoName} ({p.TargetSegment})",
                        OfferGiven = p.DiscountDisplay,
                        AuditReason = p.Description,
                        GrantedBy = _user
                    });
                }

                if (gridRetentionAuditLog != null)
                {
                    gridRetentionAuditLog.Columns.Clear();
                    gridRetentionAuditLog.DataSource = null;
                    gridRetentionAuditLog.AutoGenerateColumns = true;
                    gridRetentionAuditLog.DataSource = auditEntries
                        .OrderByDescending(a => a.Timestamp)
                        .Select(a => new
                        {
                            Date = a.Timestamp.ToString("yyyy-MM-dd HH:mm"),
                            Type = a.RetentionType,
                            CustomerOrCampaign = a.RecipientOrTarget,
                            OfferGiven = a.OfferGiven,
                            AuditReason = a.AuditReason,
                            GrantedBy = a.GrantedBy
                        })
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"LoadRetentions error: {ex.Message}");
            }
        }

        private void BindRetentionGridsFromServerDto()
        {
            if (numMinOrders == null || numMinSpend == null) return;
            int minOrders = (int)numMinOrders.Value;
            decimal minSpend = numMinSpend.Value;

            if (gridVipCustomers != null)
            {
                var vipList = _biDashboard.AllCustomerDetails
                    .Where(c => c.PurchaseCount >= minOrders && c.TotalSpent >= minSpend)
                    .OrderByDescending(c => c.TotalSpent)
                    .Select(c => new
                    {
                        ID = c.CustomerId,
                        CustomerName = c.CustomerName,
                        Email = c.EmailAddress,
                        Segment = c.Segment,
                        TotalOrders = c.PurchaseCount,
                        TotalSpent = c.TotalSpent.ToString("C2"),
                        CurrentPoints = c.LoyaltyPoints,
                        LastPurchase = c.LastPurchaseDate?.ToString("yyyy-MM-dd") ?? "N/A",
                        RecommendedAction = c.PreviousActivitySummary
                    })
                    .ToList();
                gridVipCustomers.Columns.Clear();
                gridVipCustomers.DataSource = null;
                gridVipCustomers.AutoGenerateColumns = true;
                gridVipCustomers.DataSource = vipList;
            }

            if (gridInactiveCustomers != null)
            {
                var inactiveList = _biDashboard.InactiveCustomerDetails
                    .Select(c => new
                    {
                        ID = c.CustomerId,
                        CustomerName = c.CustomerName,
                        Email = c.EmailAddress,
                        LastPurchase = c.LastPurchaseDate?.ToString("yyyy-MM-dd") ?? "Never Purchased",
                        DaysInactive = c.DaysSinceLastPurchase?.ToString() ?? "No Orders",
                        PastOrders = c.PurchaseCount,
                        PastSpent = c.TotalSpent.ToString("C2"),
                        RecommendedAction = c.PreviousActivitySummary
                    })
                    .ToList();
                gridInactiveCustomers.Columns.Clear();
                gridInactiveCustomers.DataSource = null;
                gridInactiveCustomers.AutoGenerateColumns = true;
                gridInactiveCustomers.DataSource = inactiveList;
            }
        }

        private async Task ShowLoyalRewardPopupAsync()
        {
            if (gridVipCustomers?.CurrentRow == null)
            {
                DialogHelper.ShowError("Please select a loyal customer from the list first.");
                return;
            }
            int customerId = Convert.ToInt32(gridVipCustomers.CurrentRow.Cells["ID"].Value);
            string customerName = gridVipCustomers.CurrentRow.Cells["CustomerName"].Value?.ToString() ?? "Customer";
            int currentPoints = Convert.ToInt32(gridVipCustomers.CurrentRow.Cells["CurrentPoints"].Value);

            using Form popup = new Form { Text = $"Grant Loyalty Reward — {customerName}", ClientSize = new Size(420, 345), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = bgColor };
            var lblCustomer = new Label { Text = "Loyal Customer:", Location = new Point(20, 18), AutoSize = true };
            var txtCustomer = new TextBox { Location = new Point(20, 40), Width = 375, ReadOnly = true, BackColor = Color.White, Text = $"{customerName} ({currentPoints} pts)" };

            var lblOffer = new Label { Text = "Select Loyalty Reward Offer *:", Location = new Point(20, 76), AutoSize = true };
            var cmbOffer = new ComboBox { Location = new Point(20, 98), Width = 375, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbOffer.Items.AddRange(RetentionOfferOptions);
            cmbOffer.SelectedIndex = 0;

            var lblAudit = new Label { Text = "Audit Reason for Loyalty Reward *:", Location = new Point(20, 136), AutoSize = true };
            var txtAuditReason = new TextBox
            {
                Location = new Point(20, 158),
                Width = 375,
                Height = 82,
                Multiline = true,
                Text = $"Loyalty appreciation reward granted to {customerName} for consistent repeat purchases."
            };

            var btnGrant = new Button { Text = "Grant Loyalty Reward", Location = new Point(20, 268), Width = 375, Height = 44, BackColor = Color.FromArgb(22, 163, 74), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnGrant.FlatAppearance.BorderSize = 0;
            btnGrant.Click += async (_, _) =>
            {
                if (cmbOffer.SelectedItem == null) return;
                if (string.IsNullOrWhiteSpace(txtAuditReason.Text))
                {
                    DialogHelper.ShowError("Please enter an audit reason for granting this loyalty reward.");
                    return;
                }
                btnGrant.Enabled = false;
                try
                {
                    string selectedOffer = cmbOffer.SelectedItem.ToString()!;
                    string auditEntry = $"[Audit - {_user}]: {txtAuditReason.Text.Trim()}";

                    var existingRewards = await _apiService.GetLoyaltyRewardsAsync();
                    var matchedReward = existingRewards.FirstOrDefault(r =>
                        r.IsActive &&
                        r.RewardValueDisplay.Equals(selectedOffer, StringComparison.OrdinalIgnoreCase) &&
                        r.PointsRequired <= Math.Max(0, currentPoints));

                    if (matchedReward == null)
                    {
                        await _apiService.SaveLoyaltyRewardAsync(new LoyaltyRewardDto
                        {
                            RewardName = $"{customerName} — {selectedOffer}",
                            Description = auditEntry,
                            PointsRequired = Math.Min(Math.Max(1, currentPoints), 50),
                            RewardValueDisplay = selectedOffer,
                            IsActive = true
                        });
                        existingRewards = await _apiService.GetLoyaltyRewardsAsync();
                        matchedReward = existingRewards.LastOrDefault(r => r.IsActive);
                    }

                    if (matchedReward != null && currentPoints >= matchedReward.PointsRequired)
                    {
                        await _apiService.RedeemLoyaltyRewardAsync(customerId, matchedReward.LoyaltyRewardId);
                    }

                    DialogHelper.ShowSuccess($"Loyalty reward '{selectedOffer}' granted to {customerName} and logged in Retention Audit Log.");
                    popup.DialogResult = DialogResult.OK;
                    await LoadRetentions();
                }
                catch (Exception ex)
                {
                    DialogHelper.ShowError(ex.Message);
                }
                finally
                {
                    btnGrant.Enabled = true;
                }
            };
            popup.Controls.AddRange(new Control[] { lblCustomer, txtCustomer, lblOffer, cmbOffer, lblAudit, txtAuditReason, btnGrant });
            popup.ShowDialog(this);
        }

        private async Task ShowReturningPromoPopupAsync()
        {
            string targetLabel = $"Inactive Customers ({numInactiveDays.Value}+ days)";
            if (gridInactiveCustomers?.CurrentRow != null)
            {
                targetLabel = gridInactiveCustomers.CurrentRow.Cells["CustomerName"].Value?.ToString() ?? targetLabel;
            }

            using Form popup = new Form { Text = $"Returning Offer — {targetLabel}", ClientSize = new Size(420, 345), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = bgColor };
            var lblTarget = new Label { Text = "Returning Customer / Group:", Location = new Point(20, 18), AutoSize = true };
            var txtTarget = new TextBox { Location = new Point(20, 40), Width = 375, ReadOnly = true, BackColor = Color.White, Text = targetLabel };

            var lblOffer = new Label { Text = "Select Returning Offer *:", Location = new Point(20, 76), AutoSize = true };
            var cmbOffer = new ComboBox { Location = new Point(20, 98), Width = 375, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbOffer.Items.AddRange(RetentionOfferOptions);
            cmbOffer.SelectedIndex = 0;

            var lblAudit = new Label { Text = "Audit Reason for Returning Promo *:", Location = new Point(20, 136), AutoSize = true };
            var txtAuditReason = new TextBox
            {
                Location = new Point(20, 158),
                Width = 375,
                Height = 82,
                Multiline = true,
                Text = $"Win-back returning offer sent to {targetLabel} after {numInactiveDays.Value}+ days without a purchase."
            };

            var btnLaunch = new Button { Text = "Send Returning Promo", Location = new Point(20, 268), Width = 375, Height = 44, BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnLaunch.FlatAppearance.BorderSize = 0;
            btnLaunch.Click += async (_, _) =>
            {
                if (cmbOffer.SelectedItem == null) return;
                if (string.IsNullOrWhiteSpace(txtAuditReason.Text))
                {
                    DialogHelper.ShowError("Please enter an audit reason for sending this returning promotion.");
                    return;
                }
                btnLaunch.Enabled = false;
                try
                {
                    string auditEntry = $"[Audit - {_user}]: {txtAuditReason.Text.Trim()}";
                    await _apiService.CreateReengagementCampaignAsync(new SegmentPromotionRequestDto
                    {
                        PromoName = $"Welcome Back — {targetLabel}",
                        Description = auditEntry,
                        DiscountDisplay = cmbOffer.SelectedItem.ToString()!,
                        DiscountPercent = 0,
                        TargetSegment = "Inactive",
                        StartDate = DateTime.Today,
                        EndDate = DateTime.Today.AddDays(30),
                        IsActive = true
                    });
                    DialogHelper.ShowSuccess($"Returning promo sent for {targetLabel} and logged in Retention Audit Log!");
                    popup.DialogResult = DialogResult.OK;
                    await LoadRetentions();
                }
                catch (Exception ex)
                {
                    DialogHelper.ShowError(ex.Message);
                }
                finally
                {
                    btnLaunch.Enabled = true;
                }
            };
            popup.Controls.AddRange(new Control[] { lblTarget, txtTarget, lblOffer, cmbOffer, lblAudit, txtAuditReason, btnLaunch });
            popup.ShowDialog(this);
        }

        // 3. REPORTS VIEW (100% BACKEND ReportsService + ReportExportHelper)

        private Panel CreateReportsView()
        {
            Panel pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 115));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tlp.Controls.Add(new Label { Text = "Generated BI Reports", Font = new Font("Segoe UI", 22f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);

            Panel toolbar = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8) };
            cmbReportType = new ComboBox { Location = new Point(12, 12), Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbReportType.Items.AddRange(new object[]
            {
                "Purchase History & Sales Report",
                "Customer Activity Report",
                "Product Preference Report",
                "Customer Retention Report",
                "Customer Support Report",
                "Promotions & Campaign Report"
            });
            cmbReportType.SelectedIndex = 0;

            dtpReportFrom = new DateTimePicker { Location = new Point(272, 12), Width = 125, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddMonths(-3) };
            dtpReportTo = new DateTimePicker { Location = new Point(405, 12), Width = 125, Format = DateTimePickerFormat.Short, Value = DateTime.Today };

            var btnGen = new Button { Text = "📊 Generate", Location = new Point(540, 10), Width = 120, Height = 30, BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnGen.FlatAppearance.BorderSize = 0;
            btnGen.Click += async (_, _) => await LoadReports();

            var btnCsv = new Button { Text = "📥 Export CSV", Location = new Point(668, 10), Width = 115, Height = 30, BackColor = sidebarColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnCsv.FlatAppearance.BorderSize = 0;
            btnCsv.Click += (_, _) =>
            {
                if (_lastGeneratedReport == null) return;
                using var sfd = new SaveFileDialog { Filter = "CSV File (*.csv)|*.csv", FileName = $"{_lastGeneratedReport.ReportType.Replace(" ", "_")}.csv" };
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    ReportExportHelper.ExportToExcelCsv(sfd.FileName, _lastGeneratedReport.ReportType, _lastGeneratedReport.SummaryText, _lastGeneratedReport.Columns, _lastGeneratedReport.Rows);
                    DialogHelper.ShowSuccess("CSV report exported.");
                }
            };

            var btnPdf = new Button { Text = "📄 Export PDF", Location = new Point(790, 10), Width = 115, Height = 30, BackColor = Color.FromArgb(22, 163, 74), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnPdf.FlatAppearance.BorderSize = 0;
            btnPdf.Click += (_, _) =>
            {
                if (_lastGeneratedReport == null) return;
                using var sfd = new SaveFileDialog { Filter = "PDF File (*.pdf)|*.pdf", FileName = $"{_lastGeneratedReport.ReportType.Replace(" ", "_")}.pdf" };
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    ReportExportHelper.ExportToPdf(sfd.FileName, _lastGeneratedReport.ReportType, _lastGeneratedReport.SummaryText, _lastGeneratedReport.Columns, _lastGeneratedReport.Rows);
                    DialogHelper.ShowSuccess("PDF report exported.");
                }
            };

            toolbar.Controls.AddRange(new Control[] { cmbReportType, dtpReportFrom, dtpReportTo, btnGen, btnCsv, btnPdf });
            tlp.Controls.Add(toolbar, 0, 1);

            txtFullReport = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 10f), BackColor = Color.White, ScrollBars = ScrollBars.Vertical };
            tlp.Controls.Add(txtFullReport, 0, 2);

            gridReportPreview = DialogHelper.CreateCenteredGrid();
            gridReportPreview.AutoGenerateColumns = false;
            tlp.Controls.Add(gridReportPreview, 0, 3);

            pnl.Controls.Add(tlp);
            return pnl;
        }

        private async Task LoadReports()
        {
            try
            {
                string selected = cmbReportType?.SelectedItem?.ToString() ?? "Purchase History & Sales Report";
                _lastGeneratedReport = await _apiService.GetStructuredReportAsync(
                    selected, dtpReportFrom?.Value, dtpReportTo?.Value);

                txtFullReport.Text = _lastGeneratedReport.SummaryText;
                gridReportPreview.Rows.Clear();
                gridReportPreview.Columns.Clear();
                foreach (var col in _lastGeneratedReport.Columns)
                {
                    gridReportPreview.Columns.Add(new DataGridViewTextBoxColumn
                    {
                        Name = col,
                        HeaderText = col
                    });
                }
                foreach (var rowDict in _lastGeneratedReport.Rows)
                {
                    var values = _lastGeneratedReport.Columns
                        .Select(c => rowDict.TryGetValue(c, out var val) ? val : string.Empty)
                        .ToArray<object>();
                    gridReportPreview.Rows.Add(values);
                }
            }
            catch { }
        }

        // =====================================================================
        // 4. EXISTING PURCHASES, PAYMENTS, PRODUCTS & CUSTOMER SUPPORT VIEWS
        // =====================================================================
        private Panel CreatePaymentsView()
        {
            Panel pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            _paymentsControl = new PaymentsViewControl(_apiService);
            pnl.Controls.Add(_paymentsControl);
            return pnl;
        }

        private Panel CreatePurchasesView()
        {
            Panel pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tlp.Controls.Add(new Label { Text = "Customer Purchases", Font = new Font("Segoe UI", 24f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);

            Panel toolbar = new Panel { Dock = DockStyle.Fill };
            Button btnAdd = new Button { Text = "➕ Record New Purchase", Dock = DockStyle.Right, Width = 200, BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (_, _) =>
            {
                if (await PurchaseEntryModal.ShowAsync(_apiService, null))
                {
                    await LoadPurchases();
                    await LoadDashboardData();
                }
            };
            toolbar.Controls.Add(btnAdd);
            tlp.Controls.Add(toolbar, 0, 1);

            Panel pnlCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            gridPurchases = DialogHelper.CreateCenteredGrid();
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { Name = "PurchaseId", DataPropertyName = "PurchaseId", HeaderText = "ID", FillWeight = 7 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TransactionId", HeaderText = "Transaction ID", FillWeight = 16 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 17 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentMethod", HeaderText = "Payment", FillWeight = 10 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { Name = "colItemsOrdered", DataPropertyName = "ItemsSummary", HeaderText = "Items Ordered", FillWeight = 24 });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalAmount", HeaderText = "Total", FillWeight = 10, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseDate", HeaderText = "Date & Time", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Format = "g" } });
            gridPurchases.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && gridPurchases.Columns[e.ColumnIndex].Name == "colItemsOrdered")
                {
                    if (gridPurchases.Rows[e.RowIndex].DataBoundItem is PurchaseDto purchase)
                    {
                        e.Value = FormatPurchaseItemsSummary(purchase);
                        e.FormattingApplied = true;
                    }
                }
            };

            DataGridViewButtonColumn btnEdit = new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 6, FlatStyle = FlatStyle.Flat };
            DataGridViewButtonColumn btnArchive = new DataGridViewButtonColumn { Name = "colArchive", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 6, FlatStyle = FlatStyle.Flat, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } };
            gridPurchases.Columns.Add(btnEdit);
            gridPurchases.Columns.Add(btnArchive);
            gridPurchases.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    var purchase = gridPurchases.Rows[e.RowIndex].DataBoundItem as PurchaseDto;
                    if (purchase == null) return;
                    if (gridPurchases.Columns[e.ColumnIndex].Name == "colArchive") await ConfirmAndArchive("Purchase", purchase.PurchaseId, $"Purchase #{purchase.PurchaseId}");
                    else if (gridPurchases.Columns[e.ColumnIndex].Name == "colEdit" && await PurchaseEntryModal.ShowAsync(_apiService, purchase))
                    {
                        await LoadPurchases();
                        await LoadDashboardData();
                    }
                }
            };
            pnlCard.Controls.Add(gridPurchases);
            tlp.Controls.Add(pnlCard, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private Panel CreateProductsView()
        {
            Panel pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tlp.Controls.Add(new Label { Text = "Coffee Products", Font = new Font("Segoe UI", 24f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);

            Panel toolbar = new Panel { Dock = DockStyle.Fill };
            Button btnAdd = new Button { Text = "➕ Add New Product", Dock = DockStyle.Right, Width = 180, BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += (_, _) => ShowAddProductPopup();
            toolbar.Controls.Add(btnAdd);
            tlp.Controls.Add(toolbar, 0, 1);

            Panel pnlCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            gridProducts = DialogHelper.CreateCenteredGrid();
            gridProducts.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductId", DataPropertyName = "ProductId", HeaderText = "ID", FillWeight = 8 });
            gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ProductCode", HeaderText = "Code", FillWeight = 16 });
            gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ProductName", HeaderText = "Product Name", FillWeight = 32 });
            gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Category", HeaderText = "Category", FillWeight = 16 });
            gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "UnitPrice", HeaderText = "Price", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });

            DataGridViewButtonColumn btnEdit = new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 7, FlatStyle = FlatStyle.Flat };
            DataGridViewButtonColumn btnArchive = new DataGridViewButtonColumn { Name = "colArchive", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 7, FlatStyle = FlatStyle.Flat, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } };
            gridProducts.Columns.Add(btnEdit);
            gridProducts.Columns.Add(btnArchive);
            gridProducts.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    var prod = gridProducts.Rows[e.RowIndex].DataBoundItem as Product;
                    if (prod == null) return;
                    if (gridProducts.Columns[e.ColumnIndex].Name == "colArchive") await ConfirmAndArchive("Product", prod.ProductId, prod.ProductName);
                    else if (gridProducts.Columns[e.ColumnIndex].Name == "colEdit") ShowEditProductPopup(prod);
                }
            };
            pnlCard.Controls.Add(gridProducts);
            tlp.Controls.Add(pnlCard, 0, 2);
            pnl.Controls.Add(tlp);
            return pnl;
        }

        private void ShowAddProductPopup()
        {
            using Form popup = new Form { Text = "Add New Product", ClientSize = new Size(380, 340), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = bgColor };
            Label lblCode = new Label { Text = "Product Code *:", Location = new Point(20, 18), AutoSize = true };
            TextBox txtCode = new TextBox { Location = new Point(20, 40), Width = 340, Text = $"{_apiService.TenantCode}-PRD-{DateTime.Now:HHmm}" };
            Label lblName = new Label { Text = "Product Name *:", Location = new Point(20, 76), AutoSize = true };
            TextBox txtName = new TextBox { Location = new Point(20, 98), Width = 340 };
            Label lblCat = new Label { Text = "Category *:", Location = new Point(20, 134), AutoSize = true };
            ComboBox cmbCat = new ComboBox { Location = new Point(20, 156), Width = 340, DropDownStyle = ComboBoxStyle.DropDown };
            cmbCat.Items.AddRange(new object[] { "Espresso", "Cold Brew", "Tea & Matcha", "Pastry", "Beverage" });
            cmbCat.SelectedIndex = 0;
            Label lblPrice = new Label { Text = "Price *:", Location = new Point(20, 192), AutoSize = true };
            TextBox txtPrice = new TextBox { Location = new Point(20, 214), Width = 340 };
            Button btnSave = new Button { Text = "Save Product", Location = new Point(20, 265), Size = new Size(340, 40), BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtCode.Text) || string.IsNullOrWhiteSpace(txtName.Text) || !decimal.TryParse(txtPrice.Text, out decimal price) || price <= 0)
                {
                    DialogHelper.ShowError("Please fill in all required fields.");
                    return;
                }
                btnSave.Enabled = false;
                var newProd = new Product { ProductCode = txtCode.Text.Trim(), ProductName = txtName.Text.Trim(), Category = string.IsNullOrWhiteSpace(cmbCat.Text) ? "Beverage" : cmbCat.Text.Trim(), UnitPrice = price, IsActive = true };
                var (success, error) = await _apiService.AddProductWithDetailsAsync(newProd);
                btnSave.Enabled = true;
                if (success) { DialogHelper.ShowSuccess("Product successfully added."); popup.DialogResult = DialogResult.OK; await LoadProducts(); }
                else DialogHelper.ShowError(error ?? "Failed to save product.");
            };
            popup.Controls.AddRange(new Control[] { lblCode, txtCode, lblName, txtName, lblCat, cmbCat, lblPrice, txtPrice, btnSave });
            popup.ShowDialog();
        }

        private void ShowEditProductPopup(Product product)
        {
            using Form popup = new Form { Text = "Edit Product", ClientSize = new Size(380, 380), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = bgColor };
            Label lblCode = new Label { Text = "Product Code *:", Location = new Point(20, 18), AutoSize = true };
            TextBox txtCode = new TextBox { Location = new Point(20, 40), Width = 340, Text = product.ProductCode };
            Label lblName = new Label { Text = "Product Name *:", Location = new Point(20, 76), AutoSize = true };
            TextBox txtName = new TextBox { Location = new Point(20, 98), Width = 340, Text = product.ProductName };
            Label lblCat = new Label { Text = "Category *:", Location = new Point(20, 134), AutoSize = true };
            ComboBox cmbCat = new ComboBox { Location = new Point(20, 156), Width = 340, DropDownStyle = ComboBoxStyle.DropDown, Text = product.Category };
            cmbCat.Items.AddRange(new object[] { "Espresso", "Cold Brew", "Tea & Matcha", "Pastry", "Beverage" });
            Label lblPrice = new Label { Text = "Price *:", Location = new Point(20, 192), AutoSize = true };
            TextBox txtPrice = new TextBox { Location = new Point(20, 214), Width = 340, Text = product.UnitPrice.ToString("0.00") };
            CheckBox chkActive = new CheckBox { Text = "Active", Location = new Point(20, 252), AutoSize = true, Checked = product.IsActive };
            Button btnSave = new Button { Text = "Save Changes", Location = new Point(20, 295), Size = new Size(340, 40), BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || !decimal.TryParse(txtPrice.Text, out decimal price) || price <= 0)
                {
                    DialogHelper.ShowError("Please fill in all required fields.");
                    return;
                }
                btnSave.Enabled = false;
                product.ProductCode = string.IsNullOrWhiteSpace(txtCode.Text) ? product.ProductCode : txtCode.Text.Trim();
                product.ProductName = txtName.Text.Trim();
                product.Category = string.IsNullOrWhiteSpace(cmbCat.Text) ? "Beverage" : cmbCat.Text.Trim();
                product.UnitPrice = price;
                product.IsActive = chkActive.Checked;
                var (success, error) = await _apiService.UpdateProductWithDetailsAsync(product);
                btnSave.Enabled = true;
                if (success) { DialogHelper.ShowSuccess("Product successfully updated."); popup.DialogResult = DialogResult.OK; await LoadProducts(); }
                else DialogHelper.ShowError(error ?? "Failed to update product.");
            };
            popup.Controls.AddRange(new Control[] { lblCode, txtCode, lblName, txtName, lblCat, cmbCat, lblPrice, txtPrice, chkActive, btnSave });
            popup.ShowDialog();
        }

        private Panel CreateTicketsView()
        {
            Panel pnl = new Panel { BackColor = bgColor, Dock = DockStyle.Fill };
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(30, 20, 30, 30) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            tlp.Controls.Add(new Label { Text = "Customer Support Tickets", Font = new Font("Segoe UI", 24f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);

            Panel toolbar = new Panel { Dock = DockStyle.Fill };
            Button btnAdd = new Button { Text = "➕ Log Customer Support", Dock = DockStyle.Right, Width = 200, BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnAdd.FlatAppearance.BorderSize = 0;
            btnAdd.Click += async (_, _) => await ShowAddInquiryPopup();
            toolbar.Controls.Add(btnAdd);
            tlp.Controls.Add(toolbar, 0, 1);

            Panel pnlUnresolved = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 10) };
            pnlUnresolved.Controls.Add(new Label { Text = "Pending / Unresolved", Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Top, Height = 25 });
            gridPendingTickets = DialogHelper.CreateCenteredGrid();
            gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { Name = "CustomerSupportId", DataPropertyName = "CustomerSupportId", HeaderText = "ID", FillWeight = 10 });
            gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 20 });
            gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 15 });
            gridPendingTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Message", FillWeight = 40 });
            DataGridViewButtonColumn btnResolve = new DataGridViewButtonColumn { Name = "colResolve", HeaderText = "Resolve", Text = "✔", UseColumnTextForButtonValue = true, FillWeight = 8 };
            DataGridViewButtonColumn btnRemove = new DataGridViewButtonColumn { Name = "colRemove", HeaderText = "Remove", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 7, FlatStyle = FlatStyle.Flat, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } };
            gridPendingTickets.Columns.Add(btnResolve);
            gridPendingTickets.Columns.Add(btnRemove);
            gridPendingTickets.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    var ticket = gridPendingTickets.Rows[e.RowIndex].DataBoundItem as CustomerSupport;
                    if (ticket == null) return;
                    if (gridPendingTickets.Columns[e.ColumnIndex].Name == "colResolve")
                    {
                        if (!DialogHelper.ShowConfirmation($"Mark {ticket.Type} #{ticket.CustomerSupportId} from '{ticket.CustomerName}' as Resolved?")) return;
                        var (success, error) = await _apiService.ResolveTicketWithDetailsAsync(ticket.CustomerSupportId);
                        if (success) { DialogHelper.ShowSuccess("Customer support ticket resolved."); await LoadTickets(); await LoadDashboardData(); }
                        else DialogHelper.ShowError(error ?? "Failed to resolve support ticket.");
                    }
                    else if (gridPendingTickets.Columns[e.ColumnIndex].Name == "colRemove" && DialogHelper.ShowConfirmation("Are you sure you want to archive this ticket?"))
                    {
                        await _apiService.DeleteTicketAsync(ticket.CustomerSupportId);
                        await LoadTickets();
                        await LoadDashboardData();
                    }
                }
            };
            pnlUnresolved.Controls.Add(gridPendingTickets);
            gridPendingTickets.BringToFront();
            tlp.Controls.Add(pnlUnresolved, 0, 2);

            Panel pnlResolved = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };
            pnlResolved.Controls.Add(new Label { Text = "Resolved Tickets", Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = textColor, Dock = DockStyle.Top, Height = 25 });
            gridResolvedTickets = DialogHelper.CreateCenteredGrid();
            gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { Name = "CustomerSupportId", DataPropertyName = "CustomerSupportId", HeaderText = "ID", FillWeight = 10 });
            gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 20 });
            gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Type", HeaderText = "Type", FillWeight = 15 });
            gridResolvedTickets.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Message", HeaderText = "Message", FillWeight = 55 });
            DataGridViewButtonColumn btnRemoveResolved = new DataGridViewButtonColumn { Name = "colRemove", HeaderText = "Remove", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 10, FlatStyle = FlatStyle.Flat, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } };
            gridResolvedTickets.Columns.Add(btnRemoveResolved);
            gridResolvedTickets.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex >= 0 && gridResolvedTickets.Columns[e.ColumnIndex].Name == "colRemove" && gridResolvedTickets.Rows[e.RowIndex].DataBoundItem is CustomerSupport ticket && DialogHelper.ShowConfirmation("Are you sure you want to archive this ticket?"))
                {
                    await _apiService.DeleteTicketAsync(ticket.CustomerSupportId);
                    await LoadTickets();
                }
            };
            pnlResolved.Controls.Add(gridResolvedTickets);
            gridResolvedTickets.BringToFront();
            tlp.Controls.Add(pnlResolved, 0, 3);

            pnl.Controls.Add(tlp);
            return pnl;
        }

        private async Task ShowAddInquiryPopup()
        {
            var customers = await _apiService.GetCustomersAsync();
            if (customers.Count == 0) { DialogHelper.ShowError("Please register a customer first."); return; }
            using Form popup = new Form { Text = "Log Customer Support", ClientSize = new Size(380, 310), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = bgColor };
            Label lblCust = new Label { Text = "Select Customer *:", Location = new Point(20, 20), AutoSize = true };
            ComboBox cmbCust = new ComboBox { Location = new Point(20, 45), Width = 340, DropDownStyle = ComboBoxStyle.DropDownList, DataSource = customers, DisplayMember = "FullName", ValueMember = "CustomerId" };
            Label lblType = new Label { Text = "Type *:", Location = new Point(20, 80), AutoSize = true };
            ComboBox cmbType = new ComboBox { Location = new Point(20, 105), Width = 340, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbType.Items.AddRange(new string[] { "Inquiry", "Complaint", "Feedback" });
            cmbType.SelectedIndex = 0;
            Label lblMessage = new Label { Text = "Message *:", Location = new Point(20, 140), AutoSize = true };
            TextBox txtMessage = new TextBox { Location = new Point(20, 165), Width = 340, Height = 65, Multiline = true };
            Button btnSave = new Button { Text = "Submit Ticket", Location = new Point(20, 245), Size = new Size(340, 40), BackColor = primaryColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtMessage.Text) || cmbCust.SelectedItem is not Customer c) { DialogHelper.ShowError("Please fill in all required fields."); return; }
                btnSave.Enabled = false;
                var (success, error) = await _apiService.AddSupportWithDetailsAsync(new CustomerSupport { CustomerName = c.FullName, Type = cmbType.SelectedItem?.ToString() ?? "Inquiry", Message = txtMessage.Text.Trim() });
                btnSave.Enabled = true;
                if (success) { DialogHelper.ShowSuccess("Customer support record successfully added."); popup.DialogResult = DialogResult.OK; await LoadTickets(); await LoadDashboardData(); }
                else DialogHelper.ShowError(error ?? "Failed to save customer support record.");
            };
            popup.Controls.AddRange(new Control[] { lblCust, cmbCust, lblType, cmbType, lblMessage, txtMessage, btnSave });
            popup.ShowDialog();
        }

        private async Task ConfirmAndArchive(string entityType, int id, string name)
        {
            string? reason = DialogHelper.ShowArchiveReasonPrompt(entityType, name);
            if (string.IsNullOrWhiteSpace(reason)) return;
            bool success = entityType switch
            {
                "Customer" => await _apiService.ArchiveCustomerAsync(id, reason),
                "Product" => await _apiService.ArchiveProductAsync(id, reason),
                "Purchase" => await _apiService.ArchivePurchaseAsync(id, reason),
                _ => false
            };
            if (success) { DialogHelper.ShowSuccess($"{entityType} archived successfully."); await LoadProducts(); await LoadPurchases(); await LoadDashboardData(); }
            else DialogHelper.ShowError($"Failed to archive {entityType.ToLowerInvariant()}.");
        }

        private async Task LoadProducts()
        {
            try
            {
                _cachedProducts = await _apiService.GetProductsAsync();
                if (gridProducts != null) gridProducts.DataSource = _cachedProducts;
            }
            catch { }
        }

        private async Task LoadPurchases()
        {
            try
            {
                if (_cachedProducts.Count == 0) _cachedProducts = await _apiService.GetProductsAsync();
                _allPurchases = await _apiService.GetPurchasesAsync();
                if (gridPurchases != null) gridPurchases.DataSource = _allPurchases;
            }
            catch { }
        }

        private async Task LoadTickets()
        {
            try
            {
                var list = await _apiService.GetTicketsAsync();
                if (gridPendingTickets != null) gridPendingTickets.DataSource = list.Where(t => t.Status != "Resolved").ToList();
                if (gridResolvedTickets != null) gridResolvedTickets.DataSource = list.Where(t => t.Status == "Resolved").ToList();
            }
            catch { }
        }

        private sealed class DoubleBufferedPanel : Panel
        {
            public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        private sealed class RetentionAuditRow
        {
            public DateTime Timestamp { get; set; }
            public string RetentionType { get; set; } = string.Empty;
            public string RecipientOrTarget { get; set; } = string.Empty;
            public string OfferGiven { get; set; } = string.Empty;
            public string AuditReason { get; set; } = string.Empty;
            public string GrantedBy { get; set; } = string.Empty;
        }
    }
}