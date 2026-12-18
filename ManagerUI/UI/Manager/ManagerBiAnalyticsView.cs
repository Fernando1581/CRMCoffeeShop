using System.Drawing;
using System.Windows.Forms;
using ManagerUI.Services;

namespace ManagerUI.UI.Manager;

/// <summary>Manager-only BI analysis. Uses the existing tenant-scoped manager BI endpoint.</summary>
public sealed class ManagerBiAnalyticsViewControl : UserControl
{
    private readonly ApiService _api;
    private readonly DateTimePicker _from = new() { Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddMonths(-3), Width = 125 };
    private readonly DateTimePicker _to = new() { Format = DateTimePickerFormat.Short, Value = DateTime.Today, Width = 125 };
    private readonly NumericUpDown _inactiveDays = new() { Minimum = 1, Maximum = 365, Value = 30, Width = 72 };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly FlowLayoutPanel _kpis = new() { Dock = DockStyle.Top, Height = 112, WrapContents = false, AutoScroll = true, Padding = new Padding(4) };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _customers = MakeGrid();
    private readonly DataGridView _actions = MakeGrid();
    private readonly DataGridView _products = MakeGrid();
    private readonly DataGridView _support = MakeGrid();
    private readonly DataGridView _segments = MakeGrid();
    private readonly SimpleBiChart _growthChart = new() { Dock = DockStyle.Fill };
    private readonly SimpleBiChart _segmentChart = new() { Dock = DockStyle.Fill };
    private readonly SimpleBiChart _frequencyChart = new() { Dock = DockStyle.Fill };
    private readonly SimpleBiChart _productsChart = new() { Dock = DockStyle.Fill };
    private readonly SimpleBiChart _retentionChart = new() { Dock = DockStyle.Fill };
    private readonly SimpleBiChart _supportChart = new() { Dock = DockStyle.Fill };
    private ComprehensiveBiDashboardDto? _data;
    private ComprehensiveBiDashboardDto? _previousData;

    public ManagerBiAnalyticsViewControl(ApiService api)
    {
        _api = api;
        BackColor = Color.FromArgb(248, 246, 242);
        Dock = DockStyle.Fill;
        BuildUi();
    }

    private void BuildUi()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 100, Padding = new Padding(20, 12, 20, 8) };
        var title = new Label { Text = "BUSINESS INTELLIGENCE & KPI ANALYSIS", Font = new Font("Segoe UI", 17, FontStyle.Bold), AutoSize = true, Location = new Point(18, 8), ForeColor = Color.FromArgb(75, 48, 30) };
        var filter = new FlowLayoutPanel { Location = new Point(18, 48), Height = 38, Width = 1100, WrapContents = false, Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
        filter.Controls.AddRange(new Control[] { new Label { Text = "From", AutoSize = true, Padding = new Padding(0, 8, 0, 0) }, _from, new Label { Text = "To", AutoSize = true, Padding = new Padding(0, 8, 0, 0) }, _to, new Label { Text = "Inactive after (days)", AutoSize = true, Padding = new Padding(0, 8, 0, 0) }, _inactiveDays, MakeButton("Apply analysis", async (_, _) => await ReloadAsync()), MakeButton("Refresh", async (_, _) => await ReloadAsync()), _status });
        header.Controls.Add(title); header.Controls.Add(filter);
        _kpis.Location = new Point(0, 100);
        var main = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 0, 16, 14) };
        _tabs.TabPages.Add(MakeTab("Charts & trends", BuildChartsPage()));
        _tabs.TabPages.Add(MakeTab("Customer segments", _segments));
        _tabs.TabPages.Add(MakeTab("Customer records", _customers));
        _tabs.TabPages.Add(MakeTab("Product performance", _products));
        _tabs.TabPages.Add(MakeTab("Support analysis", _support));
        _tabs.TabPages.Add(MakeTab("Recommended actions", _actions));
        main.Controls.Add(_tabs);
        Controls.Add(main); Controls.Add(_kpis); Controls.Add(header);
    }

    private Control BuildChartsPage()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(6), BackColor = Color.White };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (int i = 0; i < 3; i++) layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.333f));
        layout.Controls.Add(ChartCard("Customer growth over time", _growthChart, "NewCustomers"), 0, 0);
        layout.Controls.Add(ChartCard("Customer segmentation", _segmentChart, "InactiveCustomers"), 1, 0);
        layout.Controls.Add(ChartCard("Purchase frequency distribution", _frequencyChart, "AveragePurchaseFrequency"), 0, 1);
        layout.Controls.Add(ChartCard("Most preferred products", _productsChart, "ProductRevenue"), 1, 1);
        layout.Controls.Add(ChartCard("Retention vs. customer loss", _retentionChart, "CustomerRetentionRate"), 0, 2);
        layout.Controls.Add(ChartCard("Customer support analysis", _supportChart, "SupportTickets"), 1, 2);
        return layout;
    }

    private Control ChartCard(string title, Control chart, string metric)
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8), Margin = new Padding(5), BorderStyle = BorderStyle.FixedSingle, Cursor = Cursors.Hand };
        var heading = new Label { Text = title + "  •  Click for analysis", Dock = DockStyle.Top, Height = 24, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.FromArgb(75, 48, 30), Cursor = Cursors.Hand };
        EventHandler click = async (_, _) => await AnalyzeMetricAsync(metric);
        card.Click += click; chart.Click += click; heading.Click += click;
        card.Controls.Add(chart); card.Controls.Add(heading);
        return card;
    }

    private static TabPage MakeTab(string name, Control grid)
    {
        var page = new TabPage(name) { BackColor = Color.White, Padding = new Padding(8) };
        page.Controls.Add(grid); return page;
    }

    private static Button MakeButton(string text, EventHandler click)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(111, 72, 42), ForeColor = Color.White, Padding = new Padding(10, 2, 10, 2) };
        b.FlatAppearance.BorderSize = 0; b.Click += click; return b;
    }

    private static DataGridView MakeGrid() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None,
        EnableHeadersVisualStyles = false,
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(238, 230, 220), ForeColor = Color.FromArgb(65, 45, 30), Font = new Font("Segoe UI", 9, FontStyle.Bold) },
        DefaultCellStyle = new DataGridViewCellStyle { Font = new Font("Segoe UI", 9), SelectionBackColor = Color.FromArgb(245, 220, 185), SelectionForeColor = Color.Black }
    };

    public async Task ReloadAsync()
    {
        if (_from.Value.Date > _to.Value.Date) { MessageBox.Show("The From date must be on or before the To date.", "Invalid date range", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        _status.Text = "Loading BI data...";
        try
        {
            _data = await _api.GetComprehensiveBiDashboardAsync(_from.Value.Date, _to.Value.Date, (int)_inactiveDays.Value);
            var periodDays = Math.Max(1, (_to.Value.Date - _from.Value.Date).Days + 1);
            var previousTo = _from.Value.Date.AddDays(-1);
            var previousFrom = previousTo.AddDays(-periodDays + 1);
            _previousData = await _api.GetComprehensiveBiDashboardAsync(previousFrom, previousTo, (int)_inactiveDays.Value);
            RenderKpis(); RenderSegments(); RenderCustomers(); RenderProducts(); RenderSupport(); RenderActions(); RenderCharts();
            _status.Text = $"Period: {_data.FromDate:d} – {_data.ToDate:d}  |  Inactivity threshold: {_data.InactivityThresholdDays} days";
        }
        catch (Exception ex) { _status.Text = "Unable to load analysis"; MessageBox.Show(ex.Message, "BI Analytics", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void RenderKpis()
    {
        _kpis.Controls.Clear(); if (_data == null) return;
        AddKpi("TOTAL CUSTOMERS", _data.TotalCustomers.ToString("N0"), "All active customer records", _previousData?.TotalCustomers, _data.TotalCustomers, "TotalCustomers");
        AddKpi("NEW CUSTOMERS", _data.NewCustomers.ToString("N0"), "New in selected period", _previousData?.NewCustomers, _data.NewCustomers, "NewCustomers");
        AddKpi("REPEAT CUSTOMERS", _data.RepeatCustomers.ToString("N0"), "Customers with repeat purchases", _previousData?.RepeatCustomers, _data.RepeatCustomers, "RepeatCustomers");
        AddKpi("RETENTION RATE", $"{_data.CustomerRetentionRate:N1}%", "Retained customer share", _previousData?.CustomerRetentionRate, _data.CustomerRetentionRate, "CustomerRetentionRate", "pp");
        AddKpi("INACTIVE CUSTOMERS", _data.InactiveCustomers.ToString("N0"), $"No recent purchase: {_data.InactivityThresholdDays}+ days", _previousData?.InactiveCustomers, _data.InactiveCustomers, "InactiveCustomers");
        AddKpi("AVG. PURCHASE FREQUENCY", _data.AveragePurchaseFrequency.ToString("N2"), "Purchases per customer", _previousData?.AveragePurchaseFrequency, _data.AveragePurchaseFrequency, "AveragePurchaseFrequency");
    }

    private void AddKpi(string heading, string value, string note, decimal? previous, decimal current, string metric, string unit = "")
    {
        var comparison = previous.HasValue ? $"Previous period: {(current - previous.Value >= 0 ? "+" : "")}{(current - previous.Value):N1}{unit}" : "Previous-period comparison unavailable";
        var card = new Panel { Width = 190, Height = 88, BackColor = Color.White, Margin = new Padding(5), Padding = new Padding(10), BorderStyle = BorderStyle.FixedSingle };
        card.Controls.Add(new Label { Text = heading, AutoSize = true, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8, FontStyle.Bold), Location = new Point(9, 7) });
        card.Controls.Add(new Label { Text = value, AutoSize = true, ForeColor = Color.FromArgb(90, 55, 30), Font = new Font("Segoe UI", 19, FontStyle.Bold), Location = new Point(9, 25) });
        card.Controls.Add(new Label { Text = note + "  •  " + comparison, AutoSize = false, Width = 170, Height = 30, ForeColor = Color.Gray, Font = new Font("Segoe UI", 7f), Location = new Point(9, 60) });
        card.Cursor = Cursors.Hand;
        EventHandler click = async (_, _) => await AnalyzeMetricAsync(metric);
        card.Click += click;
        foreach (Control child in card.Controls) child.Click += click;
        _kpis.Controls.Add(card);
    }

    private async Task AnalyzeMetricAsync(string metric)
    {
        try
        {
            var result = await _api.AnalyzeBiKpiAsync(metric, _from.Value.Date, _to.Value.Date);
            var percent = result.ChangePercent.HasValue ? $"{result.ChangePercent:+0.##;-0.##;0}%" : "N/A (previous period was zero)";
            var message = $"{result.MetricName}\n\n" +
                $"Current period ({result.FromDate:d} – {result.ToDate:d}): {result.CurrentValue:N2}\n" +
                $"Previous period ({result.PreviousFromDate:d} – {result.PreviousToDate:d}): {result.PreviousValue:N2}\n" +
                $"Change: {result.ChangeValue:+0.##;-0.##;0} ({percent})\n\n" +
                $"Interpretation\n{result.Interpretation}\n\n" +
                $"Business observation\n{result.BusinessObservation}\n\n" +
                $"Recommended action\n{result.RecommendedAction}\n\nRelated module: {result.RelatedModule}";
            if (MessageBox.Show(message + "\\n\\nCreate a promotion based on this analysis?", "Business Intelligence Analysis", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                await CreatePromotionFromAnalysisAsync(result);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "BI analysis", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task CreatePromotionFromAnalysisAsync(BiKpiAnalysisClientDto analysis)
    {
        var segment = analysis.MetricKey.ToLowerInvariant() switch
        {
            "inactivecustomers" => "Inactive",
            "customerretentionrate" or "retentionrate" or "repeatcustomers" or "averagepurchasefrequency" => "At-Risk",
            "newcustomers" => "New",
            _ => "Active"
        };
        using var form = new Form
        {
            Text = "Create Promotion from BI Analysis",
            Width = 560,
            Height = 560,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 8, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var name = new TextBox { Text = $"{analysis.MetricName} Improvement Offer", Dock = DockStyle.Fill };
        var objective = new TextBox { Text = analysis.RecommendedAction, Multiline = true, Height = 65, Dock = DockStyle.Fill };
        var reason = new TextBox { Text = analysis.BusinessObservation, Multiline = true, Height = 65, Dock = DockStyle.Fill };
        var offer = new TextBox { Text = "10% OFF", Dock = DockStyle.Fill };
        var percent = new NumericUpDown { Minimum = 0, Maximum = 100, Value = 10, Dock = DockStyle.Left };
        var target = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Left, Width = 180 };
        target.Items.AddRange(new object[] { "All", "New", "Active", "Frequent", "High-Value", "At-Risk", "Inactive", "Reactivated", "Never Purchased" });
        target.SelectedItem = segment;
        if (target.SelectedIndex < 0) target.SelectedIndex = 0;
        var start = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = DateTime.Today, Dock = DockStyle.Left };
        var end = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(30), Dock = DockStyle.Left };
        void Add(string label, Control control) { var row = layout.RowCount - 8 + layout.Controls.Count / 2; layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); layout.Controls.Add(control, 1, row); }
        Add("Promotion name", name); Add("Objective / action", objective); Add("Business reason", reason); Add("Offer display", offer); Add("Discount percent", percent); Add("Target audience", target); Add("Start date", start); Add("End date", end);
        var save = new Button { Text = "Save Promotion", Dock = DockStyle.Bottom, Height = 38 };
        save.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(reason.Text) || string.IsNullOrWhiteSpace(objective.Text))
            { MessageBox.Show("Promotion name, objective, and reason are required."); return; }
            if (end.Value.Date < start.Value.Date) { MessageBox.Show("End date cannot be earlier than start date."); return; }
            try
            {
                await _api.CreateSegmentPromotionAsync(new SegmentPromotionRequestDto
                {
                    PromoName = name.Text.Trim(),
                    Description = $"Created from BI analysis for {analysis.MetricName}.",
                    ReasonForCreation = reason.Text.Trim(),
                    SupportingEvidence = $"Current: {analysis.CurrentValue:N2}; Previous: {analysis.PreviousValue:N2}; Change: {analysis.ChangeValue:N2}.",
                    StrategicObjective = objective.Text.Trim(),
                    SourceKpi = analysis.MetricKey,
                    BiAnalysisDate = DateTime.UtcNow,
                    BiFromDate = analysis.FromDate,
                    BiToDate = analysis.ToDate,
                    DiscountDisplay = offer.Text.Trim(),
                    DiscountPercent = percent.Value,
                    TargetSegment = target.SelectedItem?.ToString() ?? "All",
                    StartDate = start.Value.Date,
                    EndDate = end.Value.Date,
                    IsActive = false
                });
                MessageBox.Show("Promotion saved as inactive draft. Review and activate it in the Promotion module before distribution.", "Promotion saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                form.DialogResult = DialogResult.OK;
                form.Close();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Save promotion", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        form.Controls.Add(layout); form.Controls.Add(save);
        form.ShowDialog(this);
    }

    private void RenderCharts()
    {
        if (_data == null) return;
        _growthChart.SetData("Customers", _data.CustomerGrowthOverTime.Select(x => (x.Label, x.Value)));
        _segmentChart.SetData("Customers", _data.CustomerSegmentation.Select(x => (x.Label, x.Value)));
        _frequencyChart.SetData("Purchases", _data.PurchaseFrequencyDistribution.Select(x => (x.Label, x.Value)));
        _productsChart.SetData("Revenue", _data.MostPreferredProducts.Select(x => (x.Label, x.Value)));
        _retentionChart.SetData("Retention %", _data.RetentionVsLossTrend.Select(x => (x.MonthLabel, x.RetentionRatePercent)));
        _supportChart.SetData("Tickets", _data.SupportAnalysis.Select(x => (x.Label, x.Value)));
    }

    private void RenderSegments()
    {
        if (_data == null) return;
        _segments.DataSource = _data.CustomerSegmentation.Select(x => new { Segment = x.Label, Customers = x.Value, Detail = x.DetailSummary }).ToList();
    }
    private void RenderCustomers()
    {
        if (_data == null) return;
        _customers.DataSource = _data.AllCustomerDetails.Select(x => new { x.CustomerId, Customer = x.CustomerName, x.EmailAddress, x.Segment, Purchases = x.PurchaseCount, TotalSpent = x.TotalSpent, x.LoyaltyPoints, LastPurchase = x.LastPurchaseDate, DaysInactive = x.DaysSinceLastPurchase }).ToList();
    }
    private void RenderProducts()
    {
        if (_data == null) return;
        _products.DataSource = _data.ProductDrilldowns.Select(x => new { x.ProductId, Product = x.ProductName, QuantitySold = x.TotalQuantity, Revenue = x.TotalRevenue, PurchaseRecords = x.Purchases.Count }).ToList();
    }
    private void RenderSupport()
    {
        if (_data == null) return;
        _support.DataSource = _data.SupportRecords.Select(x => new { x.CustomerSupportId, Customer = x.CustomerName, Type = x.Type, Status = x.Status, Message = x.Message, Created = x.CreatedAt }).ToList();
    }
    private void RenderActions()
    {
        if (_data == null) return;
        _actions.Columns.Clear();
        _actions.DataSource = _data.RecommendedActions.Select(x => new BiActionGridRow
        {
            ActionKey = x.ActionKey,
            Title = x.Title,
            Finding = x.BiFinding,
            Recommendation = x.RecommendedAction,
            Evidence = x.SupportingEvidence,
            ExpectedOutcome = x.ExpectedOutcome,
            Status = x.Status
        }).ToList();
        var col = new DataGridViewComboBoxColumn { Name = "ActionStatus", HeaderText = "Update status", DataPropertyName = "Status", DataSource = new[] { "Pending", "In Progress", "Completed", "Rejected" }, FlatStyle = FlatStyle.Flat };
        _actions.Columns.Add(col);
        if (_actions.Columns.Contains("Status")) _actions.Columns["Status"].Visible = false;
        _actions.CellValueChanged -= ActionsCellValueChanged;
        _actions.CellValueChanged += ActionsCellValueChanged;
        _actions.CurrentCellDirtyStateChanged -= ActionsDirty;
        _actions.CurrentCellDirtyStateChanged += ActionsDirty;
        if (_actions.Columns.Contains("ActionKey")) _actions.Columns["ActionKey"].Visible = false;
    }
    private void ActionsDirty(object? sender, EventArgs e) { if (_actions.IsCurrentCellDirty) _actions.CommitEdit(DataGridViewDataErrorContexts.Commit); }
    private async void ActionsCellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _data == null || e.ColumnIndex != _actions.Columns["ActionStatus"].Index) return;
        var key = Convert.ToString(_actions.Rows[e.RowIndex].Cells["ActionKey"].Value) ?? "";
        var status = Convert.ToString(_actions.Rows[e.RowIndex].Cells["ActionStatus"].Value) ?? "Pending";
        try { await _api.UpdateBiActionStatusAsync(key, status); var item = _data.RecommendedActions.FirstOrDefault(x => x.ActionKey == key); if (item != null) item.Status = status; }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Update recommendation", MessageBoxButtons.OK, MessageBoxIcon.Error); await ReloadAsync(); }
    }
}


internal sealed class SimpleBiChart : Panel
{
    private readonly List<(string Label, decimal Value)> _items = new();
    private string _seriesName = "Value";
    public SimpleBiChart() { DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true; }
    public void SetData(string seriesName, IEnumerable<(string Label, decimal Value)> values)
    {
        _seriesName = seriesName; _items.Clear(); _items.AddRange(values.Take(12)); Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var area = new Rectangle(42, 8, Math.Max(10, Width - 56), Math.Max(10, Height - 48));
        using var axis = new Pen(Color.LightGray, 1); g.DrawLine(axis, area.Left, area.Bottom, area.Right, area.Bottom);
        if (_items.Count == 0) { TextRenderer.DrawText(g, "No data for selected period", Font, area, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
        var max = Math.Max(1m, _items.Max(x => x.Value));
        var slot = (float)area.Width / _items.Count; var barWidth = Math.Max(8f, slot * .58f);
        using var brush = new SolidBrush(Color.FromArgb(177, 112, 62)); using var valueBrush = new SolidBrush(Color.FromArgb(70, 55, 42));
        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i]; var h = (float)(item.Value / max) * (area.Height - 18); var x = area.Left + i * slot + (slot - barWidth) / 2f; var y = area.Bottom - h;
            g.FillRectangle(brush, x, y, barWidth, h);
            var valueText = item.Value.ToString("0.##");
            TextRenderer.DrawText(g, valueText, new Font("Segoe UI", 7), new Rectangle((int)x - 6, Math.Max(0, (int)y - 16), (int)barWidth + 12, 16), valueBrush.Color, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            var label = item.Label.Length > 11 ? item.Label[..11] : item.Label;
            TextRenderer.DrawText(g, label, new Font("Segoe UI", 7), new Rectangle((int)(area.Left + i * slot - 4), area.Bottom + 3, (int)slot + 8, 30), Color.DimGray, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
        }
        TextRenderer.DrawText(g, _seriesName, new Font("Segoe UI", 7, FontStyle.Italic), new Rectangle(0, 0, 40, 16), Color.Gray, TextFormatFlags.Right);
    }
}


internal sealed class BiActionGridRow
{
    public string ActionKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Finding { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public string ExpectedOutcome { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
}
