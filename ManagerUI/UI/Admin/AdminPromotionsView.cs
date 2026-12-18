using System;
using System.Drawing;
using System.Linq;
using CRMCoffeeShop.domain.entities;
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

            var tlp = DialogHelper.CreatePageLayout("Promotions & Rewards", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add Promotion", 180, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddPromotionModal();
            toolbar.Controls.Add(btnAdd);

            _gridPromotions = DialogHelper.CreateCenteredGrid();
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PromoName", HeaderText = "Promotion Name", FillWeight = 30 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TargetSegment", HeaderText = "Segment", FillWeight = 16 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DiscountDisplay", HeaderText = "Discount", FillWeight = 20 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ComputedStatus", HeaderText = "Status", FillWeight = 14 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TargetedCustomerCount", HeaderText = "Targeted", FillWeight = 10 });
            _gridPromotions.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ConversionRatePercent", HeaderText = "Post-Assignment Purchase %", FillWeight = 10 });

            tlp.Controls.Add(_gridPromotions, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync() =>
            _gridPromotions.DataSource = await _apiService.GetSegmentPromotionsAsync();

        private async void ShowAddPromotionModal()
        {
            var customers = await _apiService.GetCustomersAsync();
            using var modal = DialogHelper.CreateStandardModal("Add New Promotion", 420, 700);
            var lblName = new Label { Text = "Promotion Name:", Location = new Point(20, 60), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 82), Width = 360 };
            var lblSeg = new Label { Text = "Target Segment:", Location = new Point(20, 118), AutoSize = true };
            var cmbSeg = new ComboBox { Location = new Point(20, 140), Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSeg.Items.AddRange(new object[] { "All", "New", "Active", "Frequent", "Regular", "High-Value", "At-Risk", "Inactive", "Reactivated", "Never Purchased" });
            cmbSeg.SelectedIndex = 0;
            var lblDisc = new Label { Text = "Discount Label (e.g., 20% OFF):", Location = new Point(20, 176), AutoSize = true };
            var txtDisc = new TextBox { Location = new Point(20, 198), Width = 360 };
            var lblReason = new Label { Text = "Reason for Creation:", Location = new Point(20, 232), AutoSize = true };
            var txtReason = new TextBox { Location = new Point(20, 254), Width = 360, Height = 42, Multiline = true };
            var lblEvidence = new Label { Text = "Supporting Evidence (BI finding / customer records):", Location = new Point(20, 304), AutoSize = true };
            var txtEvidence = new TextBox { Location = new Point(20, 326), Width = 360, Height = 42, Multiline = true };
            var lblObjective = new Label { Text = "Strategic Objective:", Location = new Point(20, 376), AutoSize = true };
            var txtObjective = new TextBox { Location = new Point(20, 398), Width = 360, Height = 42, Multiline = true };
            var lblIndividuals = new Label { Text = "Optional: assign to specific customers (overrides segment):", Location = new Point(20, 450), AutoSize = true };
            var checkedCustomers = new CheckedListBox { Location = new Point(20, 472), Width = 360, Height = 135, CheckOnClick = true, DisplayMember = "FullName" };
            foreach (var customer in customers.Where(c => !c.IsArchived))
                checkedCustomers.Items.Add(customer, false);
            var btnSave = DialogHelper.CreatePrimaryButton("Save Promotion", 360, 40);
            btnSave.Location = new Point(20, 620);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtDisc.Text) ||
                    string.IsNullOrWhiteSpace(txtReason.Text) || string.IsNullOrWhiteSpace(txtObjective.Text))
                {
                    DialogHelper.ShowError("Promotion name, discount label, reason, and strategic objective are required.");
                    return;
                }
                btnSave.Enabled = false;
                try
                {
                    await _apiService.CreateSegmentPromotionAsync(new SegmentPromotionRequestDto
                    {
                        PromoName = txtName.Text.Trim(),
                        Description = txtName.Text.Trim(),
                        ReasonForCreation = txtReason.Text.Trim(),
                        SupportingEvidence = txtEvidence.Text.Trim(),
                        StrategicObjective = txtObjective.Text.Trim(),
                        DiscountDisplay = txtDisc.Text.Trim(),
                        DiscountPercent = 0,
                        TargetSegment = cmbSeg.Text,
                        StartDate = DateTime.Today,
                        EndDate = DateTime.Today.AddDays(30),
                        IsActive = true,
                        SpecificCustomerIds = checkedCustomers.CheckedItems.Cast<Customer>().Select(c => c.CustomerId).Distinct().ToList()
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

            modal.Controls.AddRange(new Control[] { lblName, txtName, lblSeg, cmbSeg, lblDisc, txtDisc, lblReason, txtReason, lblEvidence, txtEvidence, lblObjective, txtObjective, lblIndividuals, checkedCustomers, btnSave });
            modal.ShowDialog();
        }
    }
}