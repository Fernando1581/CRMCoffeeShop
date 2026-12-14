using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.SuperAdmin
{
    public class SuperAdminSubscriptionsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridTenantSubs;
        private readonly DataGridView _gridPlans;

        private List<FeatureCatalogItemClientDto> _catalog = new();
        private List<SubscriptionPlanClientDto> _plans = new();
        private List<TenantSubscriptionClientDto> _tenantSubs = new();

        public SuperAdminSubscriptionsView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Tenant Subscriptions & Plan Entitlements", out var toolbar);

            var btnAssign = DialogHelper.CreatePrimaryButton("+ Assign Tenant Plan", 200, 38);
            btnAssign.Dock = DockStyle.Right;
            btnAssign.Click += (_, _) => ShowAssignTenantModal(null);
            toolbar.Controls.Add(btnAssign);

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 240
            };

            // Upper Table: Tenant Subscriptions with inline Edit button
            _gridTenantSubs = DialogHelper.CreateCenteredGrid();
            _gridTenantSubs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenantCode", HeaderText = "Tenant Code", FillWeight = 14 });
            _gridTenantSubs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TenantName", HeaderText = "Tenant Organization", FillWeight = 28 });
            _gridTenantSubs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PlanName", HeaderText = "Assigned Plan", FillWeight = 20 });
            _gridTenantSubs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EffectiveStatus", HeaderText = "Effective Status", FillWeight = 14 });
            _gridTenantSubs.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EndDate", HeaderText = "Expires (UTC)", FillWeight = 16 });
            _gridTenantSubs.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colEditSub",
                HeaderText = "Edit",
                Text = "✏️",
                UseColumnTextForButtonValue = true,
                FillWeight = 8
            });
            _gridTenantSubs.CellContentClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && _gridTenantSubs.Columns[e.ColumnIndex].Name == "colEditSub" &&
                    _gridTenantSubs.Rows[e.RowIndex].DataBoundItem is TenantSubscriptionClientDto selected)
                {
                    ShowAssignTenantModal(selected);
                }
            };
            split.Panel1.Controls.Add(_gridTenantSubs);

            // Lower Section Header + "+ Create Plan" button
            var pnlLowerHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                Padding = new Padding(0, 6, 0, 6),
                BackColor = DialogHelper.BgColor
            };

            var lblPlansTitle = new Label
            {
                Text = "Subscription Plans & Feature Tiers",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft
            };

            var btnNewPlan = DialogHelper.CreatePrimaryButton("+ Create Plan", 150, 36);
            btnNewPlan.Dock = DockStyle.Right;
            btnNewPlan.Click += (_, _) => ShowPlanEditorModal(null);

            pnlLowerHeader.Controls.Add(lblPlansTitle);
            pnlLowerHeader.Controls.Add(btnNewPlan);

            // Lower Table: Subscription Plans with inline Edit button
            _gridPlans = DialogHelper.CreateCenteredGrid();
            _gridPlans.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PlanCode", HeaderText = "Plan Code", FillWeight = 14 });
            _gridPlans.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PlanName", HeaderText = "Plan Name", FillWeight = 22 });
            _gridPlans.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "MonthlyPrice", HeaderText = "Monthly Price", FillWeight = 14 });
            _gridPlans.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "IsActive", HeaderText = "Active", FillWeight = 10 });
            _gridPlans.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Description", HeaderText = "Description", FillWeight = 32 });
            _gridPlans.Columns.Add(new DataGridViewButtonColumn
            {
                Name = "colEditPlan",
                HeaderText = "Edit",
                Text = "✏️",
                UseColumnTextForButtonValue = true,
                FillWeight = 8
            });
            _gridPlans.CellContentClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && _gridPlans.Columns[e.ColumnIndex].Name == "colEditPlan" &&
                    _gridPlans.Rows[e.RowIndex].DataBoundItem is SubscriptionPlanClientDto selected)
                {
                    ShowPlanEditorModal(selected);
                }
            };

            split.Panel2.Controls.Add(_gridPlans);
            split.Panel2.Controls.Add(pnlLowerHeader);

            tlp.Controls.Add(split, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            _catalog = await _apiService.GetFeatureCatalogAsync();
            _plans = await _apiService.GetSubscriptionPlansAsync();
            _tenantSubs = await _apiService.GetAllTenantSubscriptionsAsync();

            _gridTenantSubs.DataSource = null;
            _gridTenantSubs.DataSource = _tenantSubs;

            _gridPlans.DataSource = null;
            _gridPlans.DataSource = _plans;
        }

        private void ShowAssignTenantModal(TenantSubscriptionClientDto? selected)
        {
            if (_tenantSubs.Count == 0 || _plans.Count == 0)
            {
                DialogHelper.ShowError("No tenants or subscription plans available.");
                return;
            }

            var current = selected
                          ?? _gridTenantSubs.CurrentRow?.DataBoundItem as TenantSubscriptionClientDto
                          ?? _tenantSubs[0];

            using var modal = DialogHelper.CreateStandardModal("Assign / Update Tenant Subscription", 440, 390);

            var lblTenant = new Label { Text = "Tenant:", Location = new Point(20, 55), AutoSize = true };
            var cmbTenant = new ComboBox { Location = new Point(20, 77), Width = 390, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var t in _tenantSubs)
                cmbTenant.Items.Add(t.TenantCode);
            cmbTenant.SelectedItem = current.TenantCode;

            var lblPlan = new Label { Text = "Subscription Plan:", Location = new Point(20, 115), AutoSize = true };
            var cmbPlan = new ComboBox
            {
                Location = new Point(20, 137),
                Width = 390,
                DropDownStyle = ComboBoxStyle.DropDownList,
                DisplayMember = "PlanName",
                ValueMember = "SubscriptionPlanId",
                DataSource = _plans.Where(p => p.IsActive).ToList()
            };
            if (current.SubscriptionPlanId > 0)
                cmbPlan.SelectedValue = current.SubscriptionPlanId;

            var lblStatus = new Label { Text = "Subscription Status:", Location = new Point(20, 175), AutoSize = true };
            var cmbStatus = new ComboBox { Location = new Point(20, 197), Width = 390, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbStatus.Items.AddRange(new object[] { "Active", "Suspended", "Expired", "Cancelled" });
            cmbStatus.SelectedItem = cmbStatus.Items.Contains(current.Status) ? current.Status : "Active";

            var lblEnd = new Label { Text = "Expiration Date:", Location = new Point(20, 235), AutoSize = true };
            var dtpEnd = new DateTimePicker
            {
                Location = new Point(20, 257),
                Width = 390,
                Format = DateTimePickerFormat.Short,
                Value = current.EndDate > DateTime.Today ? current.EndDate : DateTime.Today.AddYears(1)
            };

            var btnSave = DialogHelper.CreatePrimaryButton("Save Subscription Assignment", 390, 40);
            btnSave.Location = new Point(20, 302);

            btnSave.Click += async (_, _) =>
            {
                if (cmbPlan.SelectedValue is not int planId)
                {
                    DialogHelper.ShowError("Please select a subscription plan.");
                    return;
                }

                btnSave.Enabled = false;
                try
                {
                    await _apiService.AssignTenantSubscriptionAsync(new AssignTenantSubscriptionClientRequest
                    {
                        TenantCode = cmbTenant.Text,
                        SubscriptionPlanId = planId,
                        Status = cmbStatus.Text,
                        StartDate = DateTime.UtcNow.Date,
                        EndDate = dtpEnd.Value.Date.AddDays(1).AddTicks(-1)
                    });
                    DialogHelper.ShowSuccess($"Subscription updated for {cmbTenant.Text}.");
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

            modal.Controls.AddRange(new Control[] { lblTenant, cmbTenant, lblPlan, cmbPlan, lblStatus, cmbStatus, lblEnd, dtpEnd, btnSave });
            modal.ClientSize = new Size(modal.ClientSize.Width, btnSave.Bottom + 20);
            modal.ShowDialog();
        }

        private void ShowPlanEditorModal(SubscriptionPlanClientDto? existing)
        {
            using var modal = DialogHelper.CreateStandardModal(
                existing == null ? "Create Subscription Plan" : $"Edit Plan: {existing.PlanName}",
                460,
                500);

            var lblCode = new Label { Text = "Plan Code (e.g., BASIC, PRO):", Location = new Point(20, 55), AutoSize = true };
            var txtCode = new TextBox { Location = new Point(20, 77), Width = 410, Text = existing?.PlanCode ?? string.Empty };

            var lblName = new Label { Text = "Plan Name:", Location = new Point(20, 112), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 134), Width = 410, Text = existing?.PlanName ?? string.Empty };

            var lblPrice = new Label { Text = "Monthly Price:", Location = new Point(20, 169), AutoSize = true };
            var numPrice = new NumericUpDown
            {
                Location = new Point(20, 191),
                Width = 200,
                DecimalPlaces = 2,
                Maximum = 100000,
                Value = existing?.MonthlyPrice ?? 49.00m
            };

            var chkActive = new CheckBox
            {
                Text = "Plan Active",
                Location = new Point(240, 193),
                AutoSize = true,
                Checked = existing?.IsActive ?? true
            };

            var lblDesc = new Label { Text = "Description:", Location = new Point(20, 226), AutoSize = true };
            var txtDesc = new TextBox { Location = new Point(20, 248), Width = 410, Text = existing?.Description ?? string.Empty };

            var lblFeatures = new Label { Text = "Included Subscription Modules:", Location = new Point(20, 285), AutoSize = true };
            var chkList = new CheckedListBox { Location = new Point(20, 307), Width = 410, Height = 105, CheckOnClick = true };

            foreach (var item in _catalog)
            {
                bool isChecked = existing?.EnabledFeatures.Contains(item.FeatureKey, StringComparer.OrdinalIgnoreCase) ?? false;
                chkList.Items.Add($"{item.FeatureKey} - {item.DisplayName}", isChecked);
            }

            var btnSave = DialogHelper.CreatePrimaryButton("Save Plan", 410, 40);
            btnSave.Location = new Point(20, 422);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtCode.Text) || string.IsNullOrWhiteSpace(txtName.Text))
                {
                    DialogHelper.ShowError("Plan code and plan name are required.");
                    return;
                }

                var selectedKeys = chkList.CheckedItems
                    .Cast<string>()
                    .Select(s => s.Split(" - ")[0].Trim())
                    .ToList();

                btnSave.Enabled = false;
                try
                {
                    await _apiService.SaveSubscriptionPlanAsync(new SubscriptionPlanSaveClientRequest
                    {
                        PlanCode = txtCode.Text.Trim(),
                        PlanName = txtName.Text.Trim(),
                        Description = txtDesc.Text.Trim(),
                        MonthlyPrice = numPrice.Value,
                        IsActive = chkActive.Checked,
                        EnabledFeatures = selectedKeys
                    }, existing?.SubscriptionPlanId);

                    DialogHelper.ShowSuccess("Subscription plan saved.");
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

            modal.Controls.AddRange(new Control[]
            {
                lblCode, txtCode, lblName, txtName, lblPrice, numPrice, chkActive,
                lblDesc, txtDesc, lblFeatures, chkList, btnSave
            });
            modal.ClientSize = new Size(modal.ClientSize.Width, btnSave.Bottom + 20);
            modal.ShowDialog();
        }
    }
}