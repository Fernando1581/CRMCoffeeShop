using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;

namespace ManagerUI.UI.Shared
{
    public class PurchasesView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridPurchases;
        private List<Product> _cachedProducts = new();
        public event Func<Task>? DataChanged;

        public PurchasesView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            bool canManage = _apiService.Role is ("Manager" or "Admin" or "Super Admin");
            var tlp = DialogHelper.CreatePageLayout("Customer Purchases", out var toolbar);

            var btnAdd = DialogHelper.CreatePrimaryButton(canManage ? "➕ Record New Purchase" : "➕ Add New Purchase", 200, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += async (_, _) =>
            {
                if (await PurchaseEntryModal.ShowAsync(_apiService, null))
                {
                    await ReloadAsync();
                    if (DataChanged != null) await DataChanged();
                }
            };
            toolbar.Controls.Add(btnAdd);

            _gridPurchases = DialogHelper.CreateCenteredGrid();
            _gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseId", HeaderText = "ID", FillWeight = 7 });
            _gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TransactionId", HeaderText = "Transaction ID", FillWeight = 16 });
            _gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CustomerName", HeaderText = "Customer", FillWeight = 17 });
            _gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PaymentMethod", HeaderText = "Payment", FillWeight = 10 });
            _gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { Name = "colItemsOrdered", DataPropertyName = "ItemsSummary", HeaderText = "Items Ordered", FillWeight = 24 });
            _gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "TotalAmount", HeaderText = "Total", FillWeight = 10, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            _gridPurchases.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PurchaseDate", HeaderText = "Date & Time", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Format = "g" } });

            _gridPurchases.CellFormatting += (_, e) =>
            {
                if (e.RowIndex >= 0 && _gridPurchases.Columns[e.ColumnIndex].Name == "colItemsOrdered" &&
                    _gridPurchases.Rows[e.RowIndex].DataBoundItem is PurchaseDto purchase)
                {
                    if (purchase.Items != null && purchase.Items.Count > 0)
                    {
                        e.Value = string.Join(", ", purchase.Items.Select(i =>
                        {
                            var name = !string.IsNullOrWhiteSpace(i.ProductName) && !i.ProductName.StartsWith("Product #", StringComparison.OrdinalIgnoreCase)
                                ? i.ProductName
                                : _cachedProducts.FirstOrDefault(p => p.ProductId == i.ProductId)?.ProductName ?? $"Product #{i.ProductId}";
                            return $"{i.Quantity}x {name}";
                        }));
                        e.FormattingApplied = true;
                    }
                }
            };

            if (canManage)
            {
                _gridPurchases.Columns.Add(new DataGridViewButtonColumn { Name = "colEdit", HeaderText = "Edit", Text = "✏️", UseColumnTextForButtonValue = true, FillWeight = 6 });
                _gridPurchases.Columns.Add(new DataGridViewButtonColumn { Name = "colArchive", HeaderText = "Archive", Text = "🗑", UseColumnTextForButtonValue = true, FillWeight = 6, DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Color.Red } });

                _gridPurchases.CellContentClick += async (_, e) =>
                {
                    if (e.RowIndex < 0 || e.RowIndex >= _gridPurchases.Rows.Count) return;
                    if (_gridPurchases.Rows[e.RowIndex].DataBoundItem is not PurchaseDto purchase) return;

                    string colName = _gridPurchases.Columns[e.ColumnIndex].Name;
                    if (colName == "colEdit")
                    {
                        if (await PurchaseEntryModal.ShowAsync(_apiService, purchase))
                        {
                            await ReloadAsync();
                            if (DataChanged != null) await DataChanged();
                        }
                    }
                    else if (colName == "colArchive")
                    {
                        string? reason = DialogHelper.ShowArchiveReasonPrompt("Purchase", $"Purchase #{purchase.PurchaseId}");
                        if (string.IsNullOrWhiteSpace(reason)) return;
                        if (await _apiService.ArchivePurchaseAsync(purchase.PurchaseId, reason))
                        {
                            DialogHelper.ShowSuccess("Purchase archived successfully.");
                            await ReloadAsync();
                            if (DataChanged != null) await DataChanged();
                        }
                        else
                        {
                            DialogHelper.ShowError("Failed to archive purchase.");
                        }
                    }
                };
            }

            tlp.Controls.Add(_gridPurchases, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync()
        {
            if (_cachedProducts.Count == 0)
                _cachedProducts = await _apiService.GetProductsAsync();
            _gridPurchases.DataSource = await _apiService.GetPurchasesAsync();
        }
    }
}