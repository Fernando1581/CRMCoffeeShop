using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin
{
    public class AdminPromotionsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridPromotions;

        public AdminPromotionsView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Promotions Management", out var toolbar);
            var btnArchive = DialogHelper.CreateSecondaryButton("Archive Selected", 150, 38);
            btnArchive.Dock = DockStyle.Right;
            btnArchive.Click += async (_, _) => await ArchiveSelectedPromotionAsync();
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add Promotion", 180, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddPromotionModal();
            toolbar.Controls.Add(btnArchive);
            toolbar.Controls.Add(btnAdd);

            _gridPromotions = DialogHelper.CreateCenteredGrid();
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PromoName", HeaderText = "Promotion Name", FillWeight = 30 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TargetSegment", HeaderText = "Segment", FillWeight = 16 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DiscountDisplay", HeaderText = "Discount", FillWeight = 20 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ComputedStatus", HeaderText = "Status", FillWeight = 14 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TargetedCustomerCount", HeaderText = "Targeted", FillWeight = 10 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ConversionRatePercent", HeaderText = "Conv %", FillWeight = 10 });

            tlp.Controls.Add(_gridPromotions, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync() =>
            _gridPromotions.DataSource = await _apiService.GetSegmentPromotionsAsync();

        private async Task ArchiveSelectedPromotionAsync()
        {
            if (_gridPromotions.CurrentRow?.DataBoundItem is not ManagerUI.Services.SegmentPromotionDto promotion)
            {
                DialogHelper.ShowError("Select a promotion first.");
                return;
            }
            if (MessageBox.Show($"Archive '{promotion.PromoName}'? It will no longer be available for campaigns.", "Confirm archive", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            try
            {
                await _apiService.ArchiveSegmentPromotionAsync(promotion.PromotionId);
                DialogHelper.ShowSuccess("Promotion archived.");
                await ReloadAsync();
            }
            catch (Exception ex) { DialogHelper.ShowError(ex.Message); }
        }

        private void ShowAddPromotionModal()
        {
            using var modal = DialogHelper.CreateStandardModal("Add New Promotion", 400, 340);
            var lblName = new Label { Text = "Promotion Name:", Location = new Point(20, 60), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 82), Width = 360 };
            var lblSeg = new Label { Text = "Target Segment:", Location = new Point(20, 118), AutoSize = true };
            var cmbSeg = new ComboBox { Location = new Point(20, 140), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSeg.Items.AddRange(new object[] { "All", "New", "Regular", "High-Value", "Inactive", "Never Purchased" });
            cmbSeg.SelectedIndex = 0;
            var lblDisc = new Label { Text = "Discount Label (e.g., 20% OFF):", Location = new Point(20, 176), AutoSize = true };
            var txtDisc = new TextBox { Location = new Point(20, 198), Width = 360 };
            var btnSave = DialogHelper.CreatePrimaryButton("Save Promotion", 360, 40);
            btnSave.Location = new Point(20, 250);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtDisc.Text))
                {
                    DialogHelper.ShowError("Promotion name and discount label are required.");
                    return;
                }
                btnSave.Enabled = false;
                try
                {
                    await _apiService.CreateSegmentPromotionAsync(new SegmentPromotionRequestDto
                    {
                        PromoName = txtName.Text.Trim(),
                        Description = txtName.Text.Trim(),
                        ReasonForCreation = "Created as a customer promotion by the manager.",
                        SupportingEvidence = "No additional supporting evidence was entered.",
                        StrategicObjective = "Encourage repeat purchases from the selected customer segment.",
                        DiscountDisplay = txtDisc.Text.Trim(),
                        DiscountPercent = 0,
                        TargetSegment = cmbSeg.Text,
                        StartDate = DateTime.Today,
                        EndDate = DateTime.Today.AddDays(30),
                        IsActive = true
                    });
                    DialogHelper.ShowSuccess("Promotion created.");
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

            modal.Controls.AddRange(new Control[] { lblName, txtName, lblSeg, cmbSeg, lblDisc, txtDisc, btnSave });
            modal.ShowDialog();
        }
    }
}