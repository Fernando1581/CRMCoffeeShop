using System;
using System.Drawing;
using System.Windows.Forms;

namespace ManagerUI.UI.Shared
{
    public static class DialogHelper
    {
        public static readonly Color BgColor = Color.FromArgb(245, 247, 250);
        public static readonly Color HeaderColor = Color.FromArgb(92, 58, 33);
        public static readonly Color PrimaryColor = Color.FromArgb(245, 158, 11);
        public static readonly Color DangerColor = Color.FromArgb(220, 38, 38);
        public static readonly Color SuccessColor = Color.FromArgb(22, 163, 74);
        public static readonly Color TextColor = Color.FromArgb(30, 41, 59);
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);
        public static readonly Color SidebarTextColor = Color.FromArgb(245, 235, 225);
        public static readonly Font TitleFont = new Font("Segoe UI", 12f, FontStyle.Bold);
        public static readonly Font BodyFont = new Font("Segoe UI", 10f);
        public static readonly Font ButtonFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        public static readonly Size StandardWindowSize = new Size(1250, 820);

        public static void ApplyStandardWindowSize(Form form)
        {
            form.AutoScaleMode = AutoScaleMode.None;
            form.Size = StandardWindowSize;
            form.MinimumSize = new Size(1100, 720);
            form.StartPosition = FormStartPosition.CenterScreen;
        }

        public static TableLayoutPanel CreatePageLayout(string title, out Panel toolbar, int toolbarHeight = 48)
        {
            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(30, 20, 30, 30)
            };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, toolbarHeight));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tlp.Controls.Add(new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 22f, FontStyle.Bold),
                ForeColor = TextColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            }, 0, 0);
            toolbar = new Panel { Dock = DockStyle.Fill };
            tlp.Controls.Add(toolbar, 0, 1);
            return tlp;
        }

        public static Button CreateSidebarButton(Panel parent, string text, int yPos, Color sidebarColor, Color accentColor, EventHandler clickEvent, int height = 46)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(0, yPos),
                Size = new Size(250, height),
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(26, 0, 0, 0),
                Font = new Font("Segoe UI", 10.5f),
                ForeColor = SidebarTextColor,
                BackColor = sidebarColor,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, e) =>
            {
                ActivateSidebarButton(parent, btn, sidebarColor, accentColor);
                clickEvent(s, e);
            };
            parent.Controls.Add(btn);
            return btn;
        }

        public static void ActivateSidebarButton(Panel sidebar, Button activeButton, Color sidebarColor, Color accentColor)
        {
            foreach (Control c in sidebar.Controls)
            {
                if (c is Button b && b.Dock == DockStyle.None)
                {
                    b.BackColor = sidebarColor;
                    b.ForeColor = SidebarTextColor;
                    b.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);
                }
            }
            activeButton.BackColor = accentColor;
            activeButton.ForeColor = Color.White;
            activeButton.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        }

        public static DataGridView CreateCenteredGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowTemplate = { Height = 36 },
                ColumnHeadersHeight = 40,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                AutoGenerateColumns = false,
                GridColor = Color.FromArgb(226, 232, 240)
            };

            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextColor;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextColor;

            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            grid.DefaultCellStyle.ForeColor = TextColor;
            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);
            grid.DefaultCellStyle.SelectionForeColor = TextColor;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 252);
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);
            grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = TextColor;

            grid.DataBindingComplete += (_, _) =>
            {
                foreach (DataGridViewColumn col in grid.Columns)
                {
                    col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
                grid.ClearSelection();
            };

            return grid;
        }

        public static Form CreateStandardModal(string title, int width, int initialHeight = 220)
        {
            var modal = new Form
            {
                Text = title,
                AutoScaleMode = AutoScaleMode.None,
                ClientSize = new Size(width, initialHeight),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = BgColor,
                Font = BodyFont
            };

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = HeaderColor,
                Padding = new Padding(16, 0, 16, 0)
            };
            pnlHeader.Controls.Add(new Label
            {
                Text = title,
                ForeColor = Color.White,
                Font = TitleFont,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            });
            modal.Controls.Add(pnlHeader);
            return modal;
        }

        public static void FitModalHeightToContent(Form modal, int bottomPadding = 24)
        {
            modal.AutoScaleMode = AutoScaleMode.None;
            modal.PerformLayout();

            int maxBottom = 60;
            int maxRight = modal.ClientSize.Width;

            foreach (Control c in modal.Controls)
            {
                if (c.Dock == DockStyle.Top || !c.Visible) continue;
                var (bottom, right) = GetControlBoundsRelativeToForm(c, modal);
                maxBottom = Math.Max(maxBottom, bottom);
                maxRight = Math.Max(maxRight, right + 20);
            }

            int targetHeight = Math.Max(modal.ClientSize.Height, maxBottom + bottomPadding);
            modal.ClientSize = new Size(maxRight, targetHeight);
        }

        private static (int bottom, int right) GetControlBoundsRelativeToForm(Control control, Form rootForm)
        {
            int x = control.Left;
            int y = control.Top;
            Control? current = control.Parent;
            while (current != null && current != rootForm)
            {
                x += current.Left;
                y += current.Top;
                current = current.Parent;
            }

            int maxBottom = y + control.Height;
            int maxRight = x + control.Width;

            foreach (Control child in control.Controls)
            {
                if (!child.Visible) continue;
                var (childBottom, childRight) = GetControlBoundsRelativeToForm(child, rootForm);
                maxBottom = Math.Max(maxBottom, childBottom);
                maxRight = Math.Max(maxRight, childRight);
            }

            return (maxBottom, maxRight);
        }

        public static Button CreatePrimaryButton(string text, int width = 140, int height = 38)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, height),
                BackColor = PrimaryColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = ButtonFont,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        public static Button CreateSecondaryButton(string text, int width = 110, int height = 38)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, height),
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = TextColor,
                FlatStyle = FlatStyle.Flat,
                Font = ButtonFont,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        public static void ShowSuccess(string message, string title = "Notice") =>
            MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

        public static void ShowError(string message, string title = "Error") =>
            MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

        public static bool ShowConfirmation(string message, string title = "Confirm") =>
            MessageBox.Show(message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

        public static string? ShowArchiveReasonPrompt(string entityType, string recordName)
        {
            using var modal = CreateStandardModal($"Archive {entityType}", 420, 210);
            var lbl = new Label { Text = $"Enter reason to archive '{recordName}':", Location = new Point(20, 60), Size = new Size(380, 22), UseMnemonic = false };
            var txtReason = new TextBox { Location = new Point(20, 86), Size = new Size(380, 56), Multiline = true, BorderStyle = BorderStyle.FixedSingle };

            var btnCancel = CreateSecondaryButton("Cancel", 100, 34);
            btnCancel.Location = new Point(180, 156);
            btnCancel.Click += (_, _) => modal.DialogResult = DialogResult.Cancel;

            var btnArchive = CreatePrimaryButton("Archive", 110, 34);
            btnArchive.BackColor = DangerColor;
            btnArchive.Location = new Point(290, 156);
            btnArchive.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtReason.Text))
                {
                    ShowError("Please fill in all required fields.");
                    return;
                }
                modal.DialogResult = DialogResult.OK;
            };

            modal.Controls.AddRange(new Control[] { lbl, txtReason, btnCancel, btnArchive });
            FitModalHeightToContent(modal);
            return modal.ShowDialog() == DialogResult.OK ? txtReason.Text.Trim() : null;
        }
    }
}