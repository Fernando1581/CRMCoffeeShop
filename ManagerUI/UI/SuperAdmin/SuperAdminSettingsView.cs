using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin
{
    public class SuperAdminSettingsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly string _tenant;
        private readonly Label _lblSyncStatus;
        private readonly DataGridView _grid;
        private List<SystemSettingItemClientDto> _settings = new();

        public SuperAdminSettingsView(ApiService apiService) : this(apiService, "ALL") { }

        public SuperAdminSettingsView(ApiService apiService, string tenant)
        {
            _apiService = apiService;
            _tenant = tenant;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("System Settings & Cloud Synchronization", out var toolbar);

            // 2-column layout inside toolbar so long Sync Status text NEVER overlaps the button
            var statusLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _lblSyncStatus = new Label
            {
                Text = $"Sync Status ({_tenant}): Checking...",
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(0, 0, 12, 0)
            };

            var btnSyncNow = DialogHelper.CreatePrimaryButton("☁️ Run Cloud Sync Now", 200, 38);
            btnSyncNow.Margin = new Padding(0, 2, 0, 2);
            btnSyncNow.Click += async (_, _) =>
            {
                btnSyncNow.Enabled = false;
                try
                {
                    var msg = await _apiService.TriggerCloudSyncAsync(runAll: true);
                    DialogHelper.ShowSuccess(msg);
                    await RefreshSyncBannerAsync();
                }
                catch (Exception ex)
                {
                    DialogHelper.ShowError(ex.Message);
                }
                finally
                {
                    btnSyncNow.Enabled = true;
                }
            };

            statusLayout.Controls.Add(_lblSyncStatus, 0, 0);
            statusLayout.Controls.Add(btnSyncNow, 1, 0);
            toolbar.Controls.Add(statusLayout);

            _grid = DialogHelper.CreateCenteredGrid();
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SettingKey", HeaderText = "Parameter Key", FillWeight = 25 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SettingValue", HeaderText = "Current Value", FillWeight = 18 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Description", HeaderText = "Description", FillWeight = 45 });
            _grid.Columns.Add(new DataGridViewButtonColumn
            {
                HeaderText = "Edit",
                Text = "Edit",
                UseColumnTextForButtonValue = true,
                FillWeight = 12
            });

            _grid.CellContentClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 3 &&
                    _grid.Rows[e.RowIndex].DataBoundItem is SystemSettingItemClientDto item)
                {
                    ShowEditSettingModal(item);
                }
            };

            tlp.Controls.Add(_grid, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            _settings = await _apiService.GetSystemSettingsListAsync();
            _grid.DataSource = null;
            _grid.DataSource = _settings;
            await RefreshSyncBannerAsync();
        }

        private async Task RefreshSyncBannerAsync()
        {
            var sync = await _apiService.GetSyncStatusAsync();
            _lblSyncStatus.Text = $"Sync Status ({_tenant}): {sync.Message}";
        }

        private void ShowEditSettingModal(SystemSettingItemClientDto item)
        {
            using var modal = DialogHelper.CreateStandardModal($"Edit Setting: {item.SettingKey}", 420, 260);

            var lblDesc = new Label
            {
                Text = item.Description,
                Location = new Point(20, 55),
                Width = 370,
                Height = 40
            };

            var lblVal = new Label { Text = "Setting Value:", Location = new Point(20, 102), AutoSize = true };
            var txtVal = new TextBox
            {
                Location = new Point(20, 124),
                Width = 370,
                Text = item.SettingValue
            };

            var btnSave = DialogHelper.CreatePrimaryButton("Save Value", 370, 40);
            btnSave.Location = new Point(20, 168);
            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtVal.Text))
                {
                    DialogHelper.ShowError("Setting value cannot be empty.");
                    return;
                }

                btnSave.Enabled = false;
                try
                {
                    await _apiService.UpdateSystemSettingItemAsync(item.SystemSettingId, txtVal.Text.Trim());
                    DialogHelper.ShowSuccess($"Updated '{item.SettingKey}'.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                }
                catch (Exception ex)
                {
                    DialogHelper.ShowError(ex.Message);
                }
                finally
                {
                    btnSave.Enabled = true;
                }
            };

            modal.Controls.AddRange(new Control[] { lblDesc, lblVal, txtVal, btnSave });
            modal.ShowDialog();
        }
    }
}