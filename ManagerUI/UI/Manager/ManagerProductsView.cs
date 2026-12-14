using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Manager
{
    public class ManagerProductsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridProducts;
        public event Func<Task>? DataChanged;

        public ManagerProductsView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Coffee Products", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add New Product", 180, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowProductModal(null);
            toolbar.Controls.Add(btnAdd);

            _gridProducts = DialogHelper.CreateCenteredGrid();
            _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ProductId", HeaderText = "ID", FillWeight = 8 });
            _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ProductCode", HeaderText = "Code", FillWeight = 16 });
            _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ProductName", HeaderText = "Product Name", FillWeight = 32 });
            _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Category", HeaderText = "Category", FillWeight = 16 });
            _gridProducts.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "UnitPrice", HeaderText = "Price", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            _gridProducts.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 7 });
            _gridProducts.Columns.Add(new DataGridViewButtonColumn { Name = "colArchive", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 7, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

            _gridProducts.CellContentClick += async (_, e) =>
            {
                if (e.RowIndex < 0 || _gridProducts.Rows[e.RowIndex].DataBoundItem is not Product prod) return;
                string col = _gridProducts.Columns[e.ColumnIndex].Name;
                if (col == "colEdit")
                {
                    ShowProductModal(prod);
                }
                else if (col == "colArchive")
                {
                    string? reason = DialogHelper.ShowArchiveReasonPrompt("Product", prod.ProductName);
                    if (string.IsNullOrWhiteSpace(reason)) return;
                    if (await _apiService.ArchiveProductAsync(prod.ProductId, reason))
                    {
                        DialogHelper.ShowSuccess("Product archived successfully.");
                        await ReloadAsync();
                        if (DataChanged != null) await DataChanged();
                    }
                    else
                    {
                        DialogHelper.ShowError("Failed to archive product.");
                    }
                }
            };

            tlp.Controls.Add(_gridProducts, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync() =>
            _gridProducts.DataSource = await _apiService.GetProductsAsync();

        private void ShowProductModal(Product? existing)
        {
            bool isEdit = existing != null;
            using var popup = DialogHelper.CreateStandardModal(isEdit ? "Edit Product" : "Add New Product", 420, isEdit ? 400 : 360);

            var lblCode = new Label { Text = "Product Code *:", Location = new Point(20, 58), AutoSize = true };
            var txtCode = new TextBox { Location = new Point(20, 80), Width = 380, Text = existing?.ProductCode ?? $"{_apiService.TenantCode}-PRD-{DateTime.Now:HHmm}" };
            var lblName = new Label { Text = "Product Name *:", Location = new Point(20, 116), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 138), Width = 380, Text = existing?.ProductName ?? "" };
            var lblCat = new Label { Text = "Category *:", Location = new Point(20, 174), AutoSize = true };
            var cmbCat = new ComboBox { Location = new Point(20, 196), Width = 380, DropDownStyle = ComboBoxStyle.DropDown, Text = existing?.Category ?? "Espresso" };
            cmbCat.Items.AddRange(new object[] { "Espresso", "Cold Brew", "Tea & Matcha", "Pastry", "Beverage" });
            var lblPrice = new Label { Text = "Price *:", Location = new Point(20, 232), AutoSize = true };
            var txtPrice = new TextBox { Location = new Point(20, 254), Width = 380, Text = existing != null ? existing.UnitPrice.ToString("0.00") : "" };
            var chkActive = new CheckBox { Text = "Active", Location = new Point(20, 290), AutoSize = true, Checked = existing?.IsActive ?? true, Visible = isEdit };

            var btnSave = DialogHelper.CreatePrimaryButton(isEdit ? "Save Changes" : "Save Product", 380, 40);
            btnSave.Location = new Point(20, isEdit ? 325 : 295);
            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text) || !decimal.TryParse(txtPrice.Text, out decimal price) || price <= 0)
                {
                    DialogHelper.ShowError("Please fill in all required fields.");
                    return;
                }

                btnSave.Enabled = false;
                var prod = existing ?? new Product();
                prod.ProductCode = string.IsNullOrWhiteSpace(txtCode.Text) ? prod.ProductCode : txtCode.Text.Trim();
                prod.ProductName = txtName.Text.Trim();
                prod.Category = string.IsNullOrWhiteSpace(cmbCat.Text) ? "Beverage" : cmbCat.Text.Trim();
                prod.UnitPrice = price;
                prod.IsActive = !isEdit || chkActive.Checked;

                var (success, error) = isEdit
                    ? await _apiService.UpdateProductWithDetailsAsync(prod)
                    : await _apiService.AddProductWithDetailsAsync(prod);
                btnSave.Enabled = true;

                if (success)
                {
                    DialogHelper.ShowSuccess(isEdit ? "Product successfully updated." : "Product successfully added.");
                    popup.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                    if (DataChanged != null) await DataChanged();
                }
                else
                {
                    DialogHelper.ShowError(error ?? "Failed to save product.");
                }
            };

            popup.Controls.AddRange(new Control[] { lblCode, txtCode, lblName, txtName, lblCat, cmbCat, lblPrice, txtPrice, chkActive, btnSave });
            DialogHelper.FitModalHeightToContent(popup);
            popup.ShowDialog();
        }
    }
}