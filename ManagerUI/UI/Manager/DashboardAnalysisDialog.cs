using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

namespace ManagerUI.UI.Manager
{
    internal static class DashboardAnalysisDialog
    {
        public static void Show(
            IWin32Window owner,
            string title,
            string definition,
            string currentValue,
            string interpretation,
            string observation,
            IReadOnlyList<(string Label, string Value)> rows,
            Action? detailsAction = null)
        {
            using var dialog = new Form
            {
                Text = title,
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(760, 680),
                MinimumSize = new Size(620, 520),
                BackColor = Color.FromArgb(248, 246, 242),
                Font = new Font("Segoe UI", 9f),
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false
            };

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 112,
                BackColor = Color.White,
                Padding = new Padding(22, 14, 22, 12)
            };
            var heading = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 34,
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Color.FromArgb(75, 48, 30),
                AutoEllipsis = true
            };
            var value = new Label
            {
                Text = currentValue,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 21f, FontStyle.Bold),
                ForeColor = Color.FromArgb(145, 94, 35),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            header.Controls.Add(value);
            header.Controls.Add(heading);

            var body = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(20, 16, 20, 16),
                BackColor = Color.FromArgb(248, 246, 242)
            };

            AddSection(body, "WHAT THIS MEASURES", definition, 82);
            AddSection(body, "HOW TO INTERPRET THE RESULT", interpretation, 94);
            AddSection(body, "MANAGER OBSERVATION", observation, 104);

            if (rows.Count > 0)
            {
                var dataSection = new Panel
                {
                    Width = 690,
                    Height = 250,
                    Margin = new Padding(0, 0, 0, 12),
                    BackColor = Color.White,
                    Padding = new Padding(12),
                    BorderStyle = BorderStyle.FixedSingle
                };
                var dataTitle = new Label
                {
                    Text = "ACTUAL DASHBOARD DATA",
                    Dock = DockStyle.Top,
                    Height = 24,
                    Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(145, 94, 35)
                };
                var grid = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    ReadOnly = true,
                    AllowUserToAddRows = false,
                    AllowUserToDeleteRows = false,
                    AutoGenerateColumns = false,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    RowHeadersVisible = false,
                    BackgroundColor = Color.White,
                    BorderStyle = BorderStyle.None,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    MultiSelect = false,
                    EnableHeadersVisualStyles = false
                };
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Category / Period", DataPropertyName = "Label", FillWeight = 60 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Value", DataPropertyName = "Value", FillWeight = 40 });
                grid.DataSource = rows.Select(x => new AnalysisRow { Label = x.Label, Value = x.Value }).ToList();
                grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(238, 230, 220);
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(65, 45, 30);
                grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                grid.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
                grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(245, 220, 185);
                grid.DefaultCellStyle.SelectionForeColor = Color.Black;
                dataSection.Controls.Add(grid);
                dataSection.Controls.Add(dataTitle);
                body.Controls.Add(dataSection);
            }

            bool openDetails = false;
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Color.White,
                Padding = new Padding(14)
            };
            var close = new Button
            {
                Text = "Close",
                Width = 104,
                Height = 32,
                Dock = DockStyle.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(111, 72, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            close.FlatAppearance.BorderSize = 0;
            close.Click += (_, _) => dialog.Close();
            footer.Controls.Add(close);

            if (detailsAction != null)
            {
                var details = new Button
                {
                    Text = "View detailed records",
                    Width = 164,
                    Height = 32,
                    Dock = DockStyle.Right,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(238, 230, 220),
                    ForeColor = Color.FromArgb(75, 48, 30),
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Margin = new Padding(0, 0, 10, 0)
                };
                details.FlatAppearance.BorderColor = Color.FromArgb(210, 195, 176);
                details.Click += (_, _) =>
                {
                    openDetails = true;
                    dialog.Close();
                };
                footer.Controls.Add(details);
            }

            dialog.Controls.Add(body);
            dialog.Controls.Add(footer);
            dialog.Controls.Add(header);
            dialog.ShowDialog(owner);
            if (openDetails)
                detailsAction?.Invoke();
        }

        private static void AddSection(FlowLayoutPanel host, string heading, string text, int height)
        {
            var section = new Panel
            {
                Width = 690,
                Height = height,
                Margin = new Padding(0, 0, 0, 12),
                BackColor = Color.White,
                Padding = new Padding(12),
                BorderStyle = BorderStyle.FixedSingle
            };
            var title = new Label
            {
                Text = heading,
                Dock = DockStyle.Top,
                Height = 22,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(145, 94, 35)
            };
            var content = new Label
            {
                Text = string.IsNullOrWhiteSpace(text) ? "No additional information is available." : text,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(65, 52, 42),
                AutoEllipsis = false
            };
            section.Controls.Add(content);
            section.Controls.Add(title);
            host.Controls.Add(section);
        }

        private sealed class AnalysisRow
        {
            public string Label { get; set; } = string.Empty;
            public string Value { get; set; } = string.Empty;
        }
    }
}
