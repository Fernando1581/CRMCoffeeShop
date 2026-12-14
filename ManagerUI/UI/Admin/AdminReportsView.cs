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

namespace ManagerUI.UI.Admin
{
    public class AdminReportsViewControl : UserControl
    {
        private readonly ApiService _apiService;
        private readonly ComboBox _cmbReportType;
        private readonly DateTimePicker _dtpFrom;
        private readonly DateTimePicker _dtpTo;
        private readonly ComboBox _cmbCustomer;
        private readonly ComboBox _cmbReward;
        private readonly ComboBox _cmbActivityType;
        private readonly ComboBox _cmbStatus;
        private readonly ComboBox _cmbIssuedBy;
        private readonly Button _btnClearFilters;
        private readonly Button _btnViewDetails;

        private readonly DataGridView _gridReport;
        private readonly Label _lblEmptyState;
        private readonly Label _lblBannerSummary;

        private readonly Label[] _kpiTitles = new Label[4];
        private readonly Label[] _kpiValues = new Label[4];

        private DataTable _currentTable = new();
        private List<string> _currentRowKeys = new();
        private string _currentSummaryLine = string.Empty;
        private bool _suppressFilterEvents;

        public AdminReportsViewControl(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Admin Reports & Executive Summaries", out var toolbar);
            if (tlp.RowStyles.Count > 1)
                tlp.RowStyles[1] = new RowStyle(SizeType.Absolute, 92f);
            toolbar.Height = 92;
            toolbar.Padding = new Padding(0, 0, 12, 0);

            // Top row: Report type, Date Range, View Details, CSV & PDF Export
            var topToolbarRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(0, 0, 0, 4)
            };

            _cmbReportType = new ComboBox
            {
                Location = new Point(0, 4),
                Width = 275,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            _cmbReportType.Items.AddRange(new object[]
            {
                "Customer Loyalty & Retention Report",
                "Rewards & Promotions Issuance Report",
                "Promotions & Loyalty Campaigns Report",
                "Customer Activity Report",
                "Purchase and Sales Report",
                "Customer Support & Resolution Report"
            });
            _cmbReportType.SelectedIndex = 0;
            _cmbReportType.SelectedIndexChanged += async (_, _) =>
            {
                if (_suppressFilterEvents) return;
                await ReloadAsync(refreshFilterOptions: true);
            };

            var lblFrom = new Label
            {
                Text = "From:",
                Location = new Point(286, 8),
                AutoSize = true,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            _dtpFrom = new DateTimePicker
            {
                Location = new Point(328, 4),
                Width = 115,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today.AddMonths(-3)
            };
            _dtpFrom.ValueChanged += async (_, _) =>
            {
                if (_suppressFilterEvents) return;
                await ReloadAsync(refreshFilterOptions: false);
            };

            var lblTo = new Label
            {
                Text = "To:",
                Location = new Point(452, 8),
                AutoSize = true,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            _dtpTo = new DateTimePicker
            {
                Location = new Point(478, 4),
                Width = 115,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Today
            };
            _dtpTo.ValueChanged += async (_, _) =>
            {
                if (_suppressFilterEvents) return;
                await ReloadAsync(refreshFilterOptions: false);
            };

            _btnViewDetails = DialogHelper.CreateSecondaryButton("🔍 View Details", 125, 34);
            _btnViewDetails.Dock = DockStyle.Right;
            _btnViewDetails.UseMnemonic = false;
            _btnViewDetails.Click += async (_, _) => await OpenSelectedRowDetailsAsync();

            var spRight1 = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };

            var btnExportCsv = DialogHelper.CreatePrimaryButton("📊 Export CSV", 120, 34);
            btnExportCsv.Dock = DockStyle.Right;
            btnExportCsv.UseMnemonic = false;
            btnExportCsv.Click += (_, _) => ExportCurrentReportToCsv();

            var spRight2 = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };

            var btnExportPdf = new Button
            {
                Text = "📄 Export PDF",
                Width = 125,
                Height = 34,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(185, 28, 28),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnExportPdf.FlatAppearance.BorderSize = 0;
            btnExportPdf.Click += (_, _) => ExportCurrentReportToPdf();

            topToolbarRow.Controls.AddRange(new Control[]
            {
                _cmbReportType, lblFrom, _dtpFrom, lblTo, _dtpTo,
                _btnViewDetails, spRight1, btnExportCsv, spRight2, btnExportPdf
            });

            // Bottom row: Customer, Reward/Promotion, Activity Type, Status, Issued By, Clear Filters
            var bottomFilterRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0)
            };

            _cmbCustomer = CreateFilterCombo(165, "All Customers");
            _cmbReward = CreateFilterCombo(175, "All Rewards / Promos");
            _cmbActivityType = CreateFilterCombo(155, "All Activities");
            _cmbStatus = CreateFilterCombo(135, "All Statuses");
            _cmbIssuedBy = CreateFilterCombo(145, "All Issuers");

            _btnClearFilters = DialogHelper.CreateSecondaryButton("✖ Clear Filters", 115, 30);
            _btnClearFilters.Margin = new Padding(6, 0, 0, 0);
            _btnClearFilters.UseMnemonic = false;
            _btnClearFilters.Click += async (_, _) => await ResetFiltersAsync();

            bottomFilterRow.Controls.AddRange(new Control[]
            {
                _cmbCustomer, _cmbReward, _cmbActivityType, _cmbStatus, _cmbIssuedBy, _btnClearFilters
            });

            toolbar.Controls.Add(bottomFilterRow);
            toolbar.Controls.Add(topToolbarRow);

            // Body: 4 KPI Cards + Summary Banner + Detailed Table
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
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 53, 15),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            summaryPanel.Controls.Add(_lblBannerSummary);

            var gridHost = new Panel { Dock = DockStyle.Fill };

            _gridReport = DialogHelper.CreateCenteredGrid();
            _gridReport.AutoGenerateColumns = true;
            _gridReport.CellDoubleClick += async (_, e) =>
            {
                if (e.RowIndex >= 0)
                    await OpenSelectedRowDetailsAsync();
            };

            _lblEmptyState = new Label
            {
                Text = "No records found matching the selected report and filters.",
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 11f, FontStyle.Italic),
                ForeColor = DialogHelper.TextMuted,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false,
                UseMnemonic = false
            };

            gridHost.Controls.Add(_gridReport);
            gridHost.Controls.Add(_lblEmptyState);

            bodyPanel.Controls.Add(kpiGrid, 0, 0);
            bodyPanel.Controls.Add(summaryPanel, 0, 1);
            bodyPanel.Controls.Add(gridHost, 0, 2);

            tlp.Controls.Add(bodyPanel, 0, 2);
            Controls.Add(tlp);
        }

        private ComboBox CreateFilterCombo(int width, string defaultLabel)
        {
            var cmb = new ComboBox
            {
                Width = width,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 8.8f),
                Margin = new Padding(0, 1, 6, 0)
            };
            cmb.Items.Add(defaultLabel);
            cmb.SelectedIndex = 0;
            cmb.SelectedIndexChanged += async (_, _) =>
            {
                if (_suppressFilterEvents) return;
                await ReloadAsync(refreshFilterOptions: false);
            };
            return cmb;
        }

        public Task ReloadAsync() => ReloadAsync(refreshFilterOptions: true);

        public async Task ReloadAsync(bool refreshFilterOptions)
        {
            if (_dtpTo.Value.Date < _dtpFrom.Value.Date)
            {
                DialogHelper.ShowError("'To' date cannot be earlier than 'From' date.");
                return;
            }

            if (refreshFilterOptions)
                await LoadFilterOptionsAsync();

            string selectedReport = _cmbReportType.SelectedItem?.ToString() ?? "Customer Loyalty & Retention Report";
            DateTime fromDate = _dtpFrom.Value.Date;
            DateTime toDate = _dtpTo.Value.Date;

            string? customer = _cmbCustomer.SelectedIndex > 0 ? _cmbCustomer.SelectedItem?.ToString() : null;
            string? reward = _cmbReward.SelectedIndex > 0 ? _cmbReward.SelectedItem?.ToString() : null;
            string? activityType = _cmbActivityType.SelectedIndex > 0 ? _cmbActivityType.SelectedItem?.ToString() : null;
            string? status = _cmbStatus.SelectedIndex > 0 ? _cmbStatus.SelectedItem?.ToString() : null;
            string? issuedBy = _cmbIssuedBy.SelectedIndex > 0 ? _cmbIssuedBy.SelectedItem?.ToString() : null;

            _lblBannerSummary.Text = "Generating report from database...";

            try
            {
                var report = await _apiService.GetStructuredReportAsync(
                    reportType: selectedReport,
                    from: fromDate,
                    to: toDate,
                    customer: customer,
                    reward: reward,
                    activityType: activityType,
                    status: status,
                    issuedBy: issuedBy);

                for (int i = 0; i < 4; i++)
                {
                    if (i < report.Kpis.Count)
                    {
                        _kpiTitles[i].Text = report.Kpis[i].Title.ToUpperInvariant();
                        _kpiValues[i].Text = report.Kpis[i].Value;
                    }
                    else
                    {
                        _kpiTitles[i].Text = "METRIC";
                        _kpiValues[i].Text = "—";
                    }
                }

                var dt = new DataTable();
                foreach (var col in report.Columns)
                    dt.Columns.Add(col, typeof(string));

                foreach (var rowDict in report.Rows)
                {
                    var values = new object[report.Columns.Count];
                    for (int c = 0; c < report.Columns.Count; c++)
                    {
                        string colName = report.Columns[c];
                        values[c] = rowDict.TryGetValue(colName, out var val) ? val : string.Empty;
                    }
                    dt.Rows.Add(values);
                }

                _currentTable = dt;
                _currentRowKeys = report.RowKeys ?? new List<string>();
                _currentSummaryLine = !string.IsNullOrWhiteSpace(report.HeadlineSummary)
                    ? report.HeadlineSummary
                    : $"{selectedReport}  |  {fromDate:MMM dd, yyyy} – {toDate:MMM dd, yyyy}  |  {dt.Rows.Count:N0} record(s)";

                _lblBannerSummary.Text = $"{_currentSummaryLine}   (Double-click any row or click 'View Details' to inspect)";

                _gridReport.DataSource = null;
                _gridReport.DataSource = _currentTable;

                bool hasRows = _currentTable.Rows.Count > 0;
                _gridReport.Visible = hasRows;
                _lblEmptyState.Visible = !hasRows;
                if (!hasRows) _lblEmptyState.BringToFront();
            }
            catch (Exception ex)
            {
                _currentTable = new DataTable();
                _currentRowKeys = new List<string>();
                _currentSummaryLine = $"Unable to load report data: {ex.Message}";
                _lblBannerSummary.Text = _currentSummaryLine;
                _gridReport.DataSource = null;
                _gridReport.Visible = false;
                _lblEmptyState.Visible = true;
                _lblEmptyState.BringToFront();
            }
        }

        private async Task LoadFilterOptionsAsync()
        {
            try
            {
                var options = await _apiService.GetReportFilterOptionsAsync();
                _suppressFilterEvents = true;

                PopulateComboPreservingSelection(_cmbCustomer, "All Customers", options.Customers);
                PopulateComboPreservingSelection(_cmbReward, "All Rewards / Promos", options.RewardsAndPromotions);
                PopulateComboPreservingSelection(_cmbActivityType, "All Activities", options.ActivityTypes);
                PopulateComboPreservingSelection(_cmbStatus, "All Statuses", options.Statuses);
                PopulateComboPreservingSelection(_cmbIssuedBy, "All Issuers", options.IssuedByUsers);
            }
            catch
            {
                // Keep existing dropdown options if refresh fails transiently
            }
            finally
            {
                _suppressFilterEvents = false;
            }
        }

        private static void PopulateComboPreservingSelection(ComboBox cmb, string defaultItem, IEnumerable<string>? items)
        {
            string? previous = cmb.SelectedIndex > 0 ? cmb.SelectedItem?.ToString() : null;
            cmb.Items.Clear();
            cmb.Items.Add(defaultItem);

            if (items != null)
            {
                foreach (var item in items.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase))
                    cmb.Items.Add(item);
            }

            if (!string.IsNullOrWhiteSpace(previous) && cmb.Items.Contains(previous))
                cmb.SelectedItem = previous;
            else
                cmb.SelectedIndex = 0;
        }

        private async Task ResetFiltersAsync()
        {
            _suppressFilterEvents = true;
            try
            {
                _dtpFrom.Value = DateTime.Today.AddMonths(-3);
                _dtpTo.Value = DateTime.Today;
                _cmbCustomer.SelectedIndex = 0;
                _cmbReward.SelectedIndex = 0;
                _cmbActivityType.SelectedIndex = 0;
                _cmbStatus.SelectedIndex = 0;
                _cmbIssuedBy.SelectedIndex = 0;
            }
            finally
            {
                _suppressFilterEvents = false;
            }

            await ReloadAsync(refreshFilterOptions: true);
        }

        private async Task OpenSelectedRowDetailsAsync()
        {
            if (_currentTable.Rows.Count == 0)
            {
                DialogHelper.ShowError("No report records are currently available to inspect.");
                return;
            }

            int rowIdx = _gridReport.CurrentRow?.Index ?? 0;
            if (rowIdx < 0 || rowIdx >= _currentTable.Rows.Count)
                rowIdx = 0;

            string reportType = _cmbReportType.SelectedItem?.ToString() ?? "Customer Loyalty & Retention Report";
            string recordKey = rowIdx < _currentRowKeys.Count ? _currentRowKeys[rowIdx] : string.Empty;

            if (string.IsNullOrWhiteSpace(recordKey))
            {
                ShowFallbackRowSummaryModal(reportType, _currentTable, rowIdx);
                return;
            }

            _btnViewDetails.Enabled = false;
            try
            {
                var detail = await _apiService.GetReportRecordDetailsAsync(
                    reportType: reportType,
                    recordKey: recordKey,
                    from: _dtpFrom.Value.Date,
                    to: _dtpTo.Value.Date);

                ShowReportDetailModal(detail);
            }
            catch (Exception ex)
            {
                DialogHelper.ShowError($"Unable to load record details: {ex.Message}");
            }
            finally
            {
                _btnViewDetails.Enabled = true;
            }
        }

        private static void ShowReportDetailModal(ReportDetailDto detail)
        {
            using var modal = DialogHelper.CreateStandardModal(
                string.IsNullOrWhiteSpace(detail.Title) ? "Report Record Details" : detail.Title,
                920,
                580);
            modal.FormBorderStyle = FormBorderStyle.Sizable;
            modal.MinimumSize = new Size(800, 480);
            modal.MaximizeBox = true;

            var root = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 12, 16, 14),
                BackColor = DialogHelper.BgColor
            };

            if (!string.IsNullOrWhiteSpace(detail.Subtitle))
            {
                var lblSub = new Label
                {
                    Text = detail.Subtitle,
                    Dock = DockStyle.Top,
                    Height = 26,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Italic),
                    ForeColor = DialogHelper.TextMuted,
                    TextAlign = ContentAlignment.MiddleLeft,
                    UseMnemonic = false
                };
                root.Controls.Add(lblSub);
            }

            if (detail.SummaryFields.Count > 0)
            {
                var summaryCard = new FlowLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    MaximumSize = new Size(880, 180),
                    BackColor = Color.White,
                    Padding = new Padding(12, 8, 12, 8),
                    Margin = new Padding(0, 4, 0, 10)
                };
                summaryCard.Paint += (_, e) => ControlPaint.DrawBorder(e.Graphics, summaryCard.ClientRectangle, Color.FromArgb(226, 232, 240), ButtonBorderStyle.Solid);

                foreach (var kv in detail.SummaryFields)
                {
                    var fieldBox = new Panel
                    {
                        Width = 265,
                        Height = 42,
                        Margin = new Padding(4, 2, 10, 4),
                        BackColor = Color.FromArgb(248, 250, 252),
                        Padding = new Padding(8, 4, 8, 4)
                    };
                    fieldBox.Controls.Add(new Label
                    {
                        Text = kv.Value,
                        Dock = DockStyle.Fill,
                        Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                        ForeColor = DialogHelper.TextColor,
                        TextAlign = ContentAlignment.MiddleLeft,
                        UseMnemonic = false
                    });
                    fieldBox.Controls.Add(new Label
                    {
                        Text = kv.Key.ToUpperInvariant(),
                        Dock = DockStyle.Top,
                        Height = 14,
                        Font = new Font("Segoe UI", 7.2f, FontStyle.Bold),
                        ForeColor = DialogHelper.TextMuted,
                        UseMnemonic = false
                    });
                    summaryCard.Controls.Add(fieldBox);
                }

                root.Controls.Add(summaryCard);
                summaryCard.BringToFront();
            }

            if (!string.IsNullOrWhiteSpace(detail.DetailTableTitle))
            {
                var lblTableTitle = new Label
                {
                    Text = detail.DetailTableTitle,
                    Dock = DockStyle.Top,
                    Height = 30,
                    Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                    ForeColor = DialogHelper.HeaderColor,
                    TextAlign = ContentAlignment.BottomLeft,
                    Padding = new Padding(0, 6, 0, 4),
                    UseMnemonic = false
                };
                root.Controls.Add(lblTableTitle);
                lblTableTitle.BringToFront();
            }

            var detailTable = new DataTable();
            foreach (var col in detail.Columns)
                detailTable.Columns.Add(col, typeof(string));

            foreach (var rowDict in detail.Rows)
            {
                var values = new object[detail.Columns.Count];
                for (int c = 0; c < detail.Columns.Count; c++)
                {
                    string colName = detail.Columns[c];
                    values[c] = rowDict.TryGetValue(colName, out var val) ? val : string.Empty;
                }
                detailTable.Rows.Add(values);
            }

            var grid = DialogHelper.CreateCenteredGrid();
            grid.AutoGenerateColumns = true;
            grid.DataSource = detailTable;

            var gridContainer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 8) };
            if (detailTable.Rows.Count > 0)
            {
                gridContainer.Controls.Add(grid);
            }
            else
            {
                gridContainer.Controls.Add(new Label
                {
                    Text = "No associated sub-records found for this entry.",
                    Dock = DockStyle.Fill,
                    Font = new Font("Segoe UI", 10f, FontStyle.Italic),
                    ForeColor = DialogHelper.TextMuted,
                    BackColor = Color.White,
                    TextAlign = ContentAlignment.MiddleCenter,
                    UseMnemonic = false
                });
            }

            var bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 6, 0, 0) };
            var btnClose = DialogHelper.CreateSecondaryButton("Close", 105, 34);
            btnClose.Dock = DockStyle.Right;
            btnClose.Click += (_, _) => modal.Close();
            bottomBar.Controls.Add(btnClose);

            root.Controls.Add(gridContainer);
            gridContainer.BringToFront();
            root.Controls.Add(bottomBar);
            modal.Controls.Add(root);
            root.BringToFront();

            modal.ShowDialog();
        }

        private static void ShowFallbackRowSummaryModal(string reportType, DataTable table, int rowIdx)
        {
            var detail = new ReportDetailDto
            {
                Title = $"{reportType} — Record Details",
                Subtitle = "Complete field values for the selected report row."
            };
            for (int c = 0; c < table.Columns.Count; c++)
                detail.SummaryFields[table.Columns[c].ColumnName] = table.Rows[rowIdx][c]?.ToString() ?? string.Empty;

            ShowReportDetailModal(detail);
        }

        private void ExportCurrentReportToCsv()
        {
            if (_currentTable.Columns.Count == 0)
            {
                DialogHelper.ShowError("No report data available to export.");
                return;
            }

            string reportName = (_cmbReportType.SelectedItem?.ToString() ?? "Report").Replace(" ", "_").Replace("&", "And");
            using var sfd = new SaveFileDialog
            {
                Filter = "CSV File (*.csv)|*.csv",
                FileName = $"KopiCo_Admin_{reportName}_{DateTime.Now:yyyyMMdd_HHmm}.csv"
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
                FileName = $"KopiCo_Admin_{safeFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf"
            };

            if (sfd.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                var kpis = new List<(string Label, string Value)>();
                for (int i = 0; i < 4; i++)
                    kpis.Add((_kpiTitles[i].Text, _kpiValues[i].Text));

                string tenant = string.IsNullOrWhiteSpace(_apiService.TenantCode) ? "Branch" : _apiService.TenantCode;
                string generatedBy = string.IsNullOrWhiteSpace(_apiService.Username) ? "Admin" : _apiService.Username;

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
                    sb.AppendLine($"BT /F2 14 Tf {margin + 14} {pageHeight - 58} Td ({EscapePdf($"KOPI & CO - {reportTitle.ToUpperInvariant()}")}) Tj ET");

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
                        string colText = TruncateForWidth(table.Columns[c].ColumnName, colWidths[c], 8f);
                        sb.AppendLine($"BT /F2 8 Tf {x.ToString("0.##", CultureInfo.InvariantCulture)} {topY - 14} Td ({EscapePdf(colText)}) Tj ET");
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
                    sb.AppendLine($"BT /F2 7 Tf {(cx + 8).ToString("0.##", CultureInfo.InvariantCulture)} {y - 15} Td ({EscapePdf(TruncateForWidth(kpis[i].Label, cardWidth - 12, 7f))}) Tj ET");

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
                        string cellText = TruncateForWidth(val, colWidths[c], 7.5f);
                        sb.AppendLine($"BT /F1 7.5 Tf {x.ToString("0.##", CultureInfo.InvariantCulture)} {y - 12} Td ({EscapePdf(cellText)}) Tj ET");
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