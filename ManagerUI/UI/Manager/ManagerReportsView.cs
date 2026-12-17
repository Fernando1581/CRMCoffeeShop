using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Manager
{
    public class ManagerReportsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly ComboBox _cmbReportType;
        private readonly DateTimePicker _dtpFrom;
        private readonly DateTimePicker _dtpTo;
        private readonly DataGridView _gridReport;
        private readonly Label _lblBannerSummary;
        private readonly Label[] _kpiTitles = new Label[4];
        private readonly Label[] _kpiValues = new Label[4];
        private DataTable _currentTable = new();
        private string _currentSummaryLine = string.Empty;

        public ManagerReportsView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Branch Reports & Executive Summaries", out var toolbar);
            toolbar.Padding = new Padding(0, 0, 12, 0);

            _cmbReportType = new ComboBox
            {
                Width = 250,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            _cmbReportType.Items.AddRange(new object[]
            {
                "Purchase and Sales Report",
                "Customer Retention Report",
                "Payment Methods & Revenue Report",
                "Products Catalog & Menu Report",
                "Customer Support & Resolution Report",
                "Promotions Performance Report"
            });
            _cmbReportType.SelectedIndex = 0;
            _cmbReportType.SelectedIndexChanged += async (_, _) => await ReloadAsync();

            var lblFrom = new Label
            {
                Text = "From:",
                AutoSize = true,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Padding = new Padding(8, 8, 2, 0)
            };
            _dtpFrom = new DateTimePicker
            {
                Width = 115,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today.AddMonths(-3)
            };

            var lblTo = new Label
            {
                Text = "To:",
                AutoSize = true,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Padding = new Padding(6, 8, 2, 0)
            };
            _dtpTo = new DateTimePicker
            {
                Width = 115,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today
            };

            var btnRefresh = new Button
            {
                Text = "🔄 Generate",
                Width = 105,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(92, 58, 33),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += async (_, _) => await ReloadAsync();

            var btnExportPdf = new Button
            {
                Text = "📄 Export to PDF",
                Width = 140,
                Height = 36,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(185, 28, 28),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnExportPdf.FlatAppearance.BorderSize = 0;
            btnExportPdf.Click += (_, _) => ExportCurrentReportToPdf();

            var spRight = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            var btnExportCsv = DialogHelper.CreatePrimaryButton("📊 Export CSV", 125, 36);
            btnExportCsv.Dock = DockStyle.Right;
            btnExportCsv.UseMnemonic = false;
            btnExportCsv.Click += (_, _) => ExportCurrentReportToCsv();

            var leftFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 2, 0, 0)
            };
            leftFilters.Controls.AddRange(new Control[] { _cmbReportType, lblFrom, _dtpFrom, lblTo, _dtpTo, btnRefresh });

            toolbar.Controls.Add(leftFilters);
            toolbar.Controls.Add(btnExportCsv);
            toolbar.Controls.Add(spRight);
            toolbar.Controls.Add(btnExportPdf);

            // Body Container: 4 KPI Cards + Summary Banner + Detailed Report Table
            var bodyPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0),
                Padding = new Padding(0, 0, 12, 0)
            };
            bodyPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bodyPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 96f));
            bodyPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
            bodyPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 8)
            };
            Color[] accents =
            {
                Color.FromArgb(245, 158, 11),
                Color.FromArgb(92, 58, 33),
                Color.FromArgb(16, 185, 129),
                Color.FromArgb(59, 130, 246)
            };

            for (int i = 0; i < 4; i++)
            {
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
                var card = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.White,
                    Margin = new Padding(i == 0 ? 0 : 6, 0, i == 3 ? 0 : 6, 0),
                    Padding = new Padding(14, 10, 14, 10)
                };
                var topAccent = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 4,
                    BackColor = accents[i]
                };
                _kpiTitles[i] = new Label
                {
                    Text = "METRIC",
                    Dock = DockStyle.Top,
                    Height = 22,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(100, 116, 139),
                    TextAlign = ContentAlignment.BottomLeft,
                    UseMnemonic = false
                };
                _kpiValues[i] = new Label
                {
                    Text = "—",
                    Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 41, 59),
                    TextAlign = ContentAlignment.MiddleLeft,
                    UseMnemonic = false
                };
                card.Controls.Add(_kpiValues[i]);
                card.Controls.Add(_kpiTitles[i]);
                card.Controls.Add(topAccent);
                kpiGrid.Controls.Add(card, i, 0);
            }

            var summaryPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(254, 243, 199),
                Padding = new Padding(12, 0, 12, 0),
                Margin = new Padding(0, 0, 0, 8)
            };
            _lblBannerSummary = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 53, 15),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            summaryPanel.Controls.Add(_lblBannerSummary);

            _gridReport = DialogHelper.CreateCenteredGrid();
            _gridReport.AutoGenerateColumns = true;

            bodyPanel.Controls.Add(kpiGrid, 0, 0);
            bodyPanel.Controls.Add(summaryPanel, 0, 1);
            bodyPanel.Controls.Add(_gridReport, 0, 2);
            tlp.Controls.Add(bodyPanel, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            string selectedReport = _cmbReportType.SelectedItem?.ToString() ?? "Purchase and Sales Report";
            DateTime fromDate = _dtpFrom.Value.Date;
            DateTime toDate = _dtpTo.Value.Date.AddDays(1).AddTicks(-1);
            string tenant = string.IsNullOrWhiteSpace(_apiService.TenantCode) ? "Branch" : _apiService.TenantCode;
            var dt = new DataTable();

            try
            {
                switch (selectedReport)
                {
                    case "Customer Retention Report":
                        {
                            var customers = await _apiService.GetCustomersListAsync();
                            int totalCust = customers.Count;
                            int highValueCount = customers.Count(c => string.Equals(c.SegmentTag, "High-Value", StringComparison.OrdinalIgnoreCase));
                            int inactiveCount = customers.Count(c => c.IsInactive);
                            int neverPurchasedCount = customers.Count(c => string.Equals(c.SegmentTag, "Never Purchased", StringComparison.OrdinalIgnoreCase));

                            SetKpis(
                                ("TOTAL CUSTOMERS", totalCust.ToString("N0")),
                                ("HIGH-VALUE CUSTOMERS", highValueCount.ToString("N0")),
                                ("INACTIVE AT-RISK", inactiveCount.ToString("N0")),
                                ("NEVER PURCHASED", neverPurchasedCount.ToString("N0")));

                            _currentSummaryLine = $"{selectedReport} ({tenant}) — {totalCust} customers | {highValueCount} High-Value | {inactiveCount} Inactive | {neverPurchasedCount} Never Purchased";

                            dt.Columns.Add("Customer ID", typeof(int));
                            dt.Columns.Add("Customer Name", typeof(string));
                            dt.Columns.Add("Segment", typeof(string));
                            dt.Columns.Add("Last Activity", typeof(string));

                            foreach (var c in customers.OrderBy(x => x.FullName))
                                dt.Rows.Add(c.CustomerId, c.FullName, c.SegmentTag, c.LastActivityDisplay);
                            break;
                        }

                    case "Payment Methods & Revenue Report":
                        {
                            var payments = (await _apiService.GetPaymentsReportListAsync())
                                .Where(p => p.PaymentDate >= fromDate && p.PaymentDate <= toDate)
                                .ToList();

                            decimal totalCollected = payments.Sum(p => p.Amount);
                            decimal avgPayment = payments.Count > 0 ? totalCollected / payments.Count : 0m;
                            var topMethod = payments
                                .GroupBy(p => string.IsNullOrWhiteSpace(p.PaymentMethod) ? "Cash" : p.PaymentMethod)
                                .OrderByDescending(g => g.Count())
                                .Select(g => g.Key)
                                .FirstOrDefault() ?? "N/A";

                            SetKpis(
                                ("PAYMENT TRANSACTIONS", payments.Count.ToString("N0")),
                                ("TOTAL REVENUE", $"₱{totalCollected:N2}"),
                                ("AVG TRANSACTION", $"₱{avgPayment:N2}"),
                                ("TOP PAYMENT METHOD", topMethod));

                            _currentSummaryLine = $"{selectedReport} ({tenant}) | {fromDate:MMM dd, yyyy} – {toDate:MMM dd, yyyy} | Collected: ₱{totalCollected:N2} across {payments.Count} transactions";

                            dt.Columns.Add("Payment ID", typeof(int));
                            dt.Columns.Add("Date", typeof(string));
                            dt.Columns.Add("Customer", typeof(string));
                            dt.Columns.Add("Method", typeof(string));
                            dt.Columns.Add("Status", typeof(string));
                            dt.Columns.Add("Amount", typeof(string));

                            foreach (var p in payments.OrderByDescending(x => x.PaymentDate))
                                dt.Rows.Add(p.PaymentId, p.PaymentDate.ToString("yyyy-MM-dd"), p.CustomerName, p.PaymentMethod, p.Status, $"₱{p.Amount:N2}");
                            break;
                        }

                    case "Products Catalog & Menu Report":
                        {
                            var products = await _apiService.GetProductsReportListAsync();
                            decimal avgPrice = products.Count > 0 ? products.Average(p => p.Price) : 0m;
                            decimal maxPrice = products.Count > 0 ? products.Max(p => p.Price) : 0m;
                            int categoryCount = products
                                .Select(p => string.IsNullOrWhiteSpace(p.Category) ? "General" : p.Category.Trim())
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .Count();

                            SetKpis(
                                ("MENU ITEMS", products.Count.ToString("N0")),
                                ("CATEGORIES", categoryCount.ToString("N0")),
                                ("AVERAGE PRICE", $"₱{avgPrice:N2}"),
                                ("HIGHEST PRICE", $"₱{maxPrice:N2}"));

                            _currentSummaryLine = $"{selectedReport} ({tenant}) — {products.Count} catalog products across {categoryCount} categories | Avg Price: ₱{avgPrice:N2}";

                            dt.Columns.Add("Product ID", typeof(int));
                            dt.Columns.Add("Product Name", typeof(string));
                            dt.Columns.Add("Category", typeof(string));
                            dt.Columns.Add("Unit Price", typeof(string));

                            foreach (var p in products.OrderBy(x => x.Category).ThenBy(x => x.ProductName))
                                dt.Rows.Add(p.ProductId, p.ProductName, p.Category, $"₱{p.Price:N2}");
                            break;
                        }

                    case "Customer Support & Resolution Report":
                        {
                            var tickets = await _apiService.GetSupportTicketsNormalizedAsync();
                            int resolved = tickets.Count(t => t.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase));
                            int pending = tickets.Count - resolved;
                            decimal rate = tickets.Count > 0 ? (decimal)resolved / tickets.Count * 100m : 0m;

                            SetKpis(
                                ("TOTAL TICKETS", tickets.Count.ToString("N0")),
                                ("OPEN / PENDING", pending.ToString("N0")),
                                ("RESOLVED & LOCKED", resolved.ToString("N0")),
                                ("RESOLUTION RATE", $"{rate:N1}%"));

                            _currentSummaryLine = $"{selectedReport} ({tenant}) — {tickets.Count} tickets | {resolved} Resolved ({rate:N1}%) | {pending} Pending";

                            dt.Columns.Add("Ticket ID", typeof(int));
                            dt.Columns.Add("Customer", typeof(string));
                            dt.Columns.Add("Type", typeof(string));
                            dt.Columns.Add("Status", typeof(string));
                            dt.Columns.Add("Message", typeof(string));

                            foreach (var t in tickets.OrderByDescending(x => x.Id))
                                dt.Rows.Add(t.Id, t.CustomerName, t.Type, t.Status, t.Message);
                            break;
                        }

                    case "Promotions Performance Report":
                        {
                            var promos = await _apiService.GetPromotionsNormalizedAsync();
                            int active = promos.Count(p => p.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
                            int targeted = promos.Sum(p => p.TargetedCount);
                            decimal avgConv = promos.Count > 0 ? promos.Average(p => p.ConversionRate) : 0m;

                            SetKpis(
                                ("TOTAL CAMPAIGNS", promos.Count.ToString("N0")),
                                ("ACTIVE PROMOS", active.ToString("N0")),
                                ("CUSTOMERS TARGETED", targeted.ToString("N0")),
                                ("AVG CONVERSION", $"{avgConv:N1}%"));

                            _currentSummaryLine = $"{selectedReport} ({tenant}) — {promos.Count} campaigns | {targeted:N0} customers targeted";

                            dt.Columns.Add("Campaign ID", typeof(int));
                            dt.Columns.Add("Promotion Name", typeof(string));
                            dt.Columns.Add("Target Segment", typeof(string));
                            dt.Columns.Add("Reward / Discount", typeof(string));
                            dt.Columns.Add("Status", typeof(string));
                            dt.Columns.Add("Targeted", typeof(int));

                            foreach (var pr in promos)
                                dt.Rows.Add(pr.PromotionId, pr.PromotionName, pr.TargetSegment, pr.DiscountOffer, pr.Status, pr.TargetedCount);
                            break;
                        }

                    default: // Purchase and Sales Report
                        {
                            var purchases = (await _apiService.GetPurchasesReportListAsync())
                                .Where(p => p.PurchaseDate >= fromDate && p.PurchaseDate <= toDate)
                                .ToList();
                            var customers = await _apiService.GetCustomersListAsync();

                            decimal grossSales = purchases.Sum(p => p.TotalAmount);
                            decimal avgTicket = purchases.Count > 0 ? grossSales / purchases.Count : 0m;
                            decimal avgFreq = customers.Count > 0 ? (decimal)purchases.Count / customers.Count : 0m;

                            SetKpis(
                                ("TOTAL PURCHASES", purchases.Count.ToString("N0")),
                                ("GROSS SALES", $"₱{grossSales:N2}"),
                                ("AVG ORDER VALUE", $"₱{avgTicket:N2}"),
                                ("AVG FREQUENCY", $"{avgFreq:N2}x"));

                            _currentSummaryLine = $"Period: {fromDate:MMM dd, yyyy} to {toDate:MMM dd, yyyy}  |  Total Purchases: {purchases.Count}  |  Gross Sales: ₱{grossSales:N2}  |  Avg Frequency: {avgFreq:N2}";

                            dt.Columns.Add("Order ID", typeof(int));
                            dt.Columns.Add("Date", typeof(string));
                            dt.Columns.Add("Customer", typeof(string));
                            dt.Columns.Add("Item / Summary", typeof(string));
                            dt.Columns.Add("Qty", typeof(int));
                            dt.Columns.Add("Total Amount", typeof(string));

                            foreach (var p in purchases.OrderByDescending(x => x.PurchaseDate))
                                dt.Rows.Add(p.PurchaseId, p.PurchaseDate.ToString("yyyy-MM-dd"), p.CustomerName, p.ProductSummary, p.Quantity, $"₱{p.TotalAmount:N2}");
                            break;
                        }
                }
            }
            catch (Exception ex)
            {
                _currentSummaryLine = $"Unable to load report data: {ex.Message}";
            }

            _currentTable = dt;
            _lblBannerSummary.Text = _currentSummaryLine;
            _gridReport.DataSource = null;
            _gridReport.DataSource = _currentTable;
        }

        private void SetKpis(
            (string Title, string Value) k1,
            (string Title, string Value) k2,
            (string Title, string Value) k3,
            (string Title, string Value) k4)
        {
            _kpiTitles[0].Text = k1.Title; _kpiValues[0].Text = k1.Value;
            _kpiTitles[1].Text = k2.Title; _kpiValues[1].Text = k2.Value;
            _kpiTitles[2].Text = k3.Title; _kpiValues[2].Text = k3.Value;
            _kpiTitles[3].Text = k4.Title; _kpiValues[3].Text = k4.Value;
        }

        private void ExportCurrentReportToCsv()
        {
            if (_currentTable.Columns.Count == 0)
            {
                DialogHelper.ShowError("No report data available to export.");
                return;
            }

            string reportName = (_cmbReportType.SelectedItem?.ToString() ?? "Report").Replace(" ", "_");
            using var sfd = new SaveFileDialog
            {
                Filter = "CSV File (*.csv)|*.csv",
                FileName = $"KopiCo_{reportName}_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };
            if (sfd.ShowDialog() != DialogResult.OK)
                return;

            var sb = new StringBuilder();
            sb.AppendLine($"\"{_currentSummaryLine.Replace("\"", "\"\"")}\"");
            sb.AppendLine(string.Join(",", _currentTable.Columns.Cast<DataColumn>().Select(c => $"\"{c.ColumnName}\"")));
            foreach (DataRow row in _currentTable.Rows)
            {
                var cells = row.ItemArray.Select(v => $"\"{(v?.ToString() ?? string.Empty).Replace("\"", "\"\"")}\"");
                sb.AppendLine(string.Join(",", cells));
            }
            File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
            DialogHelper.ShowSuccess($"CSV report exported to:\n{sfd.FileName}");
        }

        private void ExportCurrentReportToPdf()
        {
            if (_currentTable.Columns.Count == 0)
            {
                DialogHelper.ShowError("No report data available to export.");
                return;
            }

            string reportTitle = _cmbReportType.SelectedItem?.ToString() ?? "CRM Report";
            string safeFileName = reportTitle.Replace(" ", "_").Replace("&", "And");
            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Document (*.pdf)|*.pdf",
                FileName = $"KopiCo_{safeFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
            };
            if (sfd.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                var kpis = new List<(string Label, string Value)>();
                for (int i = 0; i < 4; i++)
                    kpis.Add((_kpiTitles[i].Text, _kpiValues[i].Text));

                string tenant = string.IsNullOrWhiteSpace(_apiService.TenantCode) ? "Branch" : _apiService.TenantCode;
                string generatedBy = string.IsNullOrWhiteSpace(_apiService.Username) ? "Manager" : _apiService.Username;

                SimplePdfReportWriter.WriteReportPdf(
                    filePath: sfd.FileName,
                    reportTitle: reportTitle,
                    tenantCode: tenant,
                    generatedBy: generatedBy,
                    summaryLine: _currentSummaryLine,
                    kpis: kpis,
                    table: _currentTable);

                if (MessageBox.Show(
                        $"PDF report exported successfully:\n{sfd.FileName}\n\nWould you like to open it now?",
                        "Export to PDF Complete",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError($"Failed to export PDF: {ex.Message}");
            }
        }

        private static class SimplePdfReportWriter
        {
            public static void WriteReportPdf(
                string filePath,
                string reportTitle,
                string tenantCode,
                string generatedBy,
                string summaryLine,
                List<(string Label, string Value)> kpis,
                DataTable table)
            {
                const int pageWidth = 612;
                const int pageHeight = 792;
                const int margin = 36;
                const int contentWidth = pageWidth - (margin * 2);

                var pageStreams = new List<string>();
                var sb = new StringBuilder();

                void DrawHeaderBanner()
                {
                    sb.AppendLine("0.36 0.23 0.13 rg");
                    sb.AppendLine($"{margin} {pageHeight - 86} {contentWidth} 52 re f");
                    sb.AppendLine("1 1 1 rg");
                    sb.AppendLine($"BT /F2 15 Tf {margin + 14} {pageHeight - 58} Td ({EscapePdf($"KOPI & CO - {reportTitle.ToUpperInvariant()}")}) Tj ET");
                    sb.AppendLine("0.98 0.78 0.35 rg");
                    string sub = $"Branch: {tenantCode}  |  Generated By: {generatedBy}  |  Date: {DateTime.Now:MMM dd, yyyy hh:mm tt}";
                    sb.AppendLine($"BT /F1 8.5 Tf {margin + 14} {pageHeight - 75} Td ({EscapePdf(sub)}) Tj ET");
                }

                void DrawTableHeader(int topY, float[] colWidths)
                {
                    sb.AppendLine("0.96 0.62 0.04 rg");
                    sb.AppendLine($"{margin} {topY - 20} {contentWidth} 20 re f");
                    sb.AppendLine("1 1 1 rg");
                    float x = margin + 6;
                    for (int c = 0; c < table.Columns.Count; c++)
                    {
                        string colText = TruncateForWidth(table.Columns[c].ColumnName, colWidths[c], 8.5f);
                        sb.AppendLine($"BT /F2 8.5 Tf {x.ToString("0.##", CultureInfo.InvariantCulture)} {topY - 14} Td ({EscapePdf(colText)}) Tj ET");
                        x += colWidths[c];
                    }
                }

                int colCount = Math.Max(1, table.Columns.Count);
                float[] colWidths = new float[colCount];
                for (int c = 0; c < colCount; c++)
                    colWidths[c] = (float)contentWidth / colCount;

                DrawHeaderBanner();
                int y = pageHeight - 102;
                float cardGap = 8f;
                float cardWidth = (contentWidth - (cardGap * 3)) / 4f;

                for (int i = 0; i < Math.Min(4, kpis.Count); i++)
                {
                    float cx = margin + i * (cardWidth + cardGap);
                    sb.AppendLine("0.96 0.97 0.98 rg");
                    sb.AppendLine($"{cx.ToString("0.##", CultureInfo.InvariantCulture)} {y - 44} {cardWidth.ToString("0.##", CultureInfo.InvariantCulture)} 44 re f");
                    sb.AppendLine("0.85 0.87 0.90 RG 0.5 w");
                    sb.AppendLine($"{cx.ToString("0.##", CultureInfo.InvariantCulture)} {y - 44} {cardWidth.ToString("0.##", CultureInfo.InvariantCulture)} 44 re S");
                    sb.AppendLine("0.40 0.45 0.53 rg");
                    sb.AppendLine($"BT /F2 7 Tf {(cx + 8).ToString("0.##", CultureInfo.InvariantCulture)} {y - 15} Td ({EscapePdf(kpis[i].Label)}) Tj ET");
                    sb.AppendLine("0.12 0.16 0.23 rg");
                    sb.AppendLine($"BT /F2 11 Tf {(cx + 8).ToString("0.##", CultureInfo.InvariantCulture)} {y - 34} Td ({EscapePdf(kpis[i].Value)}) Tj ET");
                }

                y -= 56;
                sb.AppendLine("0.99 0.95 0.78 rg");
                sb.AppendLine($"{margin} {y - 22} {contentWidth} 22 re f");
                sb.AppendLine("0.47 0.21 0.06 rg");
                sb.AppendLine($"BT /F2 8.5 Tf {margin + 8} {y - 14} Td ({EscapePdf(TruncateForWidth(summaryLine, contentWidth - 16, 8.5f))}) Tj ET");

                y -= 32;
                DrawTableHeader(y, colWidths);
                y -= 20;

                int rowIndex = 0;
                foreach (DataRow row in table.Rows)
                {
                    if (y - 18 < margin + 24)
                    {
                        pageStreams.Add(sb.ToString());
                        sb.Clear();
                        DrawHeaderBanner();
                        y = pageHeight - 104;
                        DrawTableHeader(y, colWidths);
                        y -= 20;
                    }

                    if (rowIndex % 2 == 1)
                    {
                        sb.AppendLine("0.97 0.98 0.99 rg");
                        sb.AppendLine($"{margin} {y - 18} {contentWidth} 18 re f");
                    }

                    sb.AppendLine("0.88 0.90 0.92 RG 0.4 w");
                    sb.AppendLine($"{margin} {y - 18} m {margin + contentWidth} {y - 18} l S");
                    sb.AppendLine("0.15 0.18 0.24 rg");

                    float x = margin + 6;
                    for (int c = 0; c < colCount; c++)
                    {
                        string val = row[c]?.ToString() ?? string.Empty;
                        string cellText = TruncateForWidth(val, colWidths[c], 8f);
                        sb.AppendLine($"BT /F1 8 Tf {x.ToString("0.##", CultureInfo.InvariantCulture)} {y - 12} Td ({EscapePdf(cellText)}) Tj ET");
                        x += colWidths[c];
                    }

                    y -= 18;
                    rowIndex++;
                }

                pageStreams.Add(sb.ToString());
                int totalPages = pageStreams.Count;
                for (int p = 0; p < totalPages; p++)
                {
                    var footer = $"\n0.45 0.50 0.56 rg\nBT /F1 8 Tf {margin} 20 Td ({EscapePdf($"Kopi & Co CRM System  •  Page {p + 1} of {totalPages}")}) Tj ET\n";
                    pageStreams[p] += footer;
                }

                using var ms = new MemoryStream();
                void WriteAscii(string text)
                {
                    var bytes = Encoding.ASCII.GetBytes(text);
                    ms.Write(bytes, 0, bytes.Length);
                }

                var offsets = new List<long> { 0 };
                WriteAscii("%PDF-1.4\n");

                offsets.Add(ms.Position);
                WriteAscii("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

                offsets.Add(ms.Position);
                var kids = new StringBuilder();
                for (int p = 0; p < totalPages; p++)
                    kids.Append($"{5 + (p * 2)} 0 R ");
                WriteAscii($"2 0 obj\n<< /Type /Pages /Kids [ {kids}] /Count {totalPages} >>\nendobj\n");

                offsets.Add(ms.Position);
                WriteAscii("3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>\nendobj\n");

                offsets.Add(ms.Position);
                WriteAscii("4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>\nendobj\n");

                for (int p = 0; p < totalPages; p++)
                {
                    int pageObjId = 5 + (p * 2);
                    int contentObjId = pageObjId + 1;
                    byte[] streamBytes = Encoding.ASCII.GetBytes(pageStreams[p]);

                    offsets.Add(ms.Position);
                    WriteAscii($"{pageObjId} 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pageWidth} {pageHeight}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObjId} 0 R >>\nendobj\n");

                    offsets.Add(ms.Position);
                    WriteAscii($"{contentObjId} 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n");
                    ms.Write(streamBytes, 0, streamBytes.Length);
                    WriteAscii("\nendstream\nendobj\n");
                }

                long xrefPos = ms.Position;
                WriteAscii($"xref\n0 {offsets.Count}\n");
                WriteAscii("0000000000 65535 f \n");
                for (int i = 1; i < offsets.Count; i++)
                    WriteAscii($"{offsets[i]:D10} 00000 n \n");

                WriteAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF");
                File.WriteAllBytes(filePath, ms.ToArray());
            }

            private static string EscapePdf(string input)
            {
                if (string.IsNullOrEmpty(input)) return string.Empty;
                string normalized = input.Replace("₱", "PHP ").Replace("—", "-").Replace("–", "-");
                var clean = new StringBuilder(normalized.Length);
                foreach (char ch in normalized)
                {
                    if (ch == '\\') clean.Append("\\\\");
                    else if (ch == '(') clean.Append("\\(");
                    else if (ch == ')') clean.Append("\\)");
                    else if (ch >= 32 && ch <= 126) clean.Append(ch);
                    else clean.Append(' ');
                }
                return clean.ToString();
            }

            private static string TruncateForWidth(string text, float colWidth, float fontSize)
            {
                if (string.IsNullOrEmpty(text)) return string.Empty;
                int maxChars = Math.Max(4, (int)((colWidth - 10f) / (fontSize * 0.52f)));
                return text.Length <= maxChars ? text : text[..(maxChars - 2)] + "..";
            }
        }
    }
}