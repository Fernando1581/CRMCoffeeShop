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
    public static class PurchaseEntryModal
    {
        private sealed record PromotionOption(int Id, string Name, decimal DiscountPercent)
        {
            public override string ToString() => $"{Name} ({DiscountPercent:N0}% off)";
        }

        private class CartEntry
        {
            public int ProductId { get; set; }
            public string ProductName { get; set; } = string.Empty;
            public int Quantity { get; set; }
            public decimal UnitPrice { get; set; }
            public decimal SubTotal => Math.Round(UnitPrice * Quantity, 2);
        }

        public static async Task<bool> ShowAsync(ApiService apiService, PurchaseDto? existing = null)
        {
            if (existing != null && apiService.Role is not ("Manager" or "Admin" or "Super Admin"))
            {
                DialogHelper.ShowError("Only authorized Managers or Admins can edit purchase records.");
                return false;
            }

            var customers = await apiService.GetCustomersAsync();
            var allProducts = await apiService.GetProductsAsync();
            var activeProducts = allProducts.Where(p => p.IsActive).ToList();
            var promotionRows = await apiService.GetSegmentPromotionsAsync();

            if (customers.Count == 0 || activeProducts.Count == 0)
            {
                DialogHelper.ShowError("You need at least one active Customer and one active Product before recording a purchase.");
                return false;
            }

            bool isEdit = existing != null;
            var cart = new List<CartEntry>();

            if (existing != null)
            {
                var lineItems = existing.Items;
                if ((lineItems == null || lineItems.Count == 0) && existing.PurchaseId > 0)
                {
                    var fullPurchase = await apiService.GetPurchaseByIdAsync(existing.PurchaseId);
                    lineItems = fullPurchase?.Items ?? new List<PurchaseLineDto>();
                }
                if (lineItems != null)
                {
                    foreach (var item in lineItems)
                    {
                        var prod = allProducts.FirstOrDefault(p => p.ProductId == item.ProductId);
                        cart.Add(new CartEntry
                        {
                            ProductId = item.ProductId,
                            ProductName = !string.IsNullOrWhiteSpace(item.ProductName)
                                ? item.ProductName
                                : (prod?.ProductName ?? $"Product #{item.ProductId}"),
                            Quantity = Math.Max(1, item.Quantity),
                            UnitPrice = item.UnitPrice > 0 ? item.UnitPrice : (prod?.UnitPrice ?? 0m)
                        });
                    }
                }
            }

            using var modal = DialogHelper.CreateStandardModal(isEdit ? "Edit Purchase" : "Record New Purchase", 520, 560);

            var lblCustomer = new Label { Text = "Customer:", Location = new Point(20, 58), AutoSize = true };
            var cmbCustomer = new ComboBox
            {
                Location = new Point(20, 80),
                Width = 480,
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            var lblPayment = new Label { Text = "Payment Method:", Location = new Point(20, 115), AutoSize = true };
            var cmbPayment = new ComboBox
            {
                Location = new Point(20, 137),
                Width = 220,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbPayment.Items.AddRange(new object[] { "Cash", "GCash", "Card", "Maya", "Bank Transfer" });

            var lblNotes = new Label { Text = "Payment Ref / Notes (Optional):", Location = new Point(252, 115), AutoSize = true };
            var txtNotes = new TextBox
            {
                Location = new Point(252, 137),
                Width = 248,
                PlaceholderText = "e.g. Receipt # or E-Wallet Ref",
                Text = existing?.PaymentNotes ?? string.Empty
            };

            var lblPromotion = new Label { Text = "Assigned Promotion (optional):", Location = new Point(20, 166), AutoSize = true };
            var cmbPromotion = new ComboBox { Location = new Point(20, 187), Width = 480, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = !isEdit };
            cmbPromotion.Items.Add("(No promotion)");
            cmbPromotion.SelectedIndex = 0;

            var lblProduct = new Label { Text = "Product:", Location = new Point(20, 202), AutoSize = true };
            var cmbProduct = new ComboBox
            {
                Location = new Point(20, 224),
                Width = 285,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FormattingEnabled = true
            };
            cmbProduct.Format += (_, e) =>
            {
                if (e.ListItem is Product p)
                    e.Value = $"{p.ProductName} ({p.UnitPrice:C2})";
            };

            var lblQty = new Label { Text = "Qty:", Location = new Point(315, 202), AutoSize = true };
            var numQty = new NumericUpDown
            {
                Location = new Point(315, 224),
                Width = 65,
                Minimum = 1,
                Maximum = 500,
                Value = 1
            };

            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add", 110, 30);
            btnAdd.Location = new Point(390, 222);

            var gridCart = new DataGridView
            {
                Location = new Point(20, 264),
                Size = new Size(480, 145),
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoGenerateColumns = false
            };
            gridCart.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ProductName", HeaderText = "Product", FillWeight = 44 });
            gridCart.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Quantity", HeaderText = "Qty", FillWeight = 14 });
            gridCart.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "UnitPrice", HeaderText = "Unit Price", FillWeight = 20, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });
            gridCart.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SubTotal", HeaderText = "Subtotal", FillWeight = 22, DefaultCellStyle = new DataGridViewCellStyle { Format = "C2" } });

            var btnRemove = new Button
            {
                Text = "🗑 Remove Selected",
                Location = new Point(20, 448),
                Size = new Size(155, 32),
                BackColor = Color.White,
                ForeColor = DialogHelper.DangerColor,
                FlatStyle = FlatStyle.Flat,
                Font = DialogHelper.ButtonFont,
                Cursor = Cursors.Hand
            };
            btnRemove.FlatAppearance.BorderColor = DialogHelper.DangerColor;

            var lblTotal = new Label
            {
                Location = new Point(250, 452),
                Size = new Size(250, 26),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = DialogHelper.TextColor,
                Text = "Total: ₱0.00"
            };

            var btnComplete = DialogHelper.CreatePrimaryButton(isEdit ? "Save Purchase Changes" : "Complete Purchase & Record Payment", 480, 42);
            btnComplete.Location = new Point(20, 490);

            modal.Controls.AddRange(new Control[]
            {
                lblCustomer, cmbCustomer,
                lblPayment, cmbPayment, lblNotes, txtNotes,
                lblPromotion, cmbPromotion,
                lblProduct, cmbProduct, lblQty, numQty, btnAdd,
                gridCart, btnRemove, lblTotal, btnComplete
            });

            cmbCustomer.DisplayMember = "FullName";
            cmbCustomer.ValueMember = "CustomerId";
            cmbCustomer.DataSource = customers;
            if (cmbCustomer.Items.Count > 0)
            {
                int idx = existing != null ? customers.FindIndex(c => c.CustomerId == existing.CustomerId) : 0;
                cmbCustomer.SelectedIndex = idx >= 0 && idx < cmbCustomer.Items.Count ? idx : 0;
            }

            void RefreshAssignedPromotions()
            {
                var selected = cmbCustomer.SelectedItem as Customer;
                var current = cmbPromotion.SelectedItem as PromotionOption;
                cmbPromotion.Items.Clear();
                cmbPromotion.Items.Add("(No promotion)");
                if (selected != null && !isEdit)
                {
                    foreach (var promo in promotionRows.Where(p => p.IsActive && p.ComputedStatus == "Active"))
                    {
                        var assignment = promo.Participants.FirstOrDefault(a => a.CustomerId == selected.CustomerId && !a.HasPurchasedAfter);
                        if (assignment != null)
                            cmbPromotion.Items.Add(new PromotionOption(promo.PromotionId, promo.PromoName, promo.DiscountPercent));
                    }
                }
                cmbPromotion.SelectedIndex = 0;
                if (current != null)
                    for (int i = 1; i < cmbPromotion.Items.Count; i++)
                        if (cmbPromotion.Items[i] is PromotionOption option && option.Id == current.Id) cmbPromotion.SelectedIndex = i;
            }
            cmbCustomer.SelectedIndexChanged += (_, _) => RefreshAssignedPromotions();
            RefreshAssignedPromotions();

            if (cmbPayment.Items.Count > 0)
            {
                int payIdx = !string.IsNullOrWhiteSpace(existing?.PaymentMethod)
                    ? cmbPayment.Items.IndexOf(existing.PaymentMethod)
                    : 0;
                cmbPayment.SelectedIndex = payIdx >= 0 && payIdx < cmbPayment.Items.Count ? payIdx : 0;
            }

            cmbProduct.DataSource = activeProducts;
            if (cmbProduct.Items.Count > 0)
                cmbProduct.SelectedIndex = 0;

            void RefreshCartGrid()
            {
                gridCart.DataSource = null;
                gridCart.DataSource = cart.ToList();
                decimal total = cart.Sum(x => x.SubTotal);
                var selectedPromotion = cmbPromotion.SelectedItem as PromotionOption;
                decimal discount = selectedPromotion == null ? 0m : Math.Round(total * selectedPromotion.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);
                lblTotal.Text = $"Total: {Math.Max(0m, total - discount):C2}" + (discount > 0 ? $"  (Discount: {discount:C2})" : string.Empty);
            }

            cmbPromotion.SelectedIndexChanged += (_, _) => RefreshCartGrid();

            btnAdd.Click += (_, _) =>
            {
                if (cmbProduct.SelectedItem is not Product selectedProd) return;
                int qty = Math.Clamp((int)numQty.Value, 1, 500);
                var existingLine = cart.FirstOrDefault(c => c.ProductId == selectedProd.ProductId);
                if (existingLine != null)
                {
                    existingLine.Quantity += qty;
                }
                else
                {
                    cart.Add(new CartEntry
                    {
                        ProductId = selectedProd.ProductId,
                        ProductName = selectedProd.ProductName,
                        Quantity = qty,
                        UnitPrice = selectedProd.UnitPrice
                    });
                }
                numQty.Value = 1;
                RefreshCartGrid();
            };

            btnRemove.Click += (_, _) =>
            {
                CartEntry? entry = gridCart.CurrentRow?.DataBoundItem as CartEntry
                    ?? (gridCart.SelectedRows.Count > 0 ? gridCart.SelectedRows[0].DataBoundItem as CartEntry : null);
                if (entry == null) return;
                cart.Remove(entry);
                RefreshCartGrid();
            };

            bool saved = false;
            btnComplete.Click += async (_, _) =>
            {
                if (cmbCustomer.SelectedItem is not Customer selectedCust)
                {
                    DialogHelper.ShowError("Please select a customer.");
                    return;
                }
                if (cart.Count == 0)
                {
                    DialogHelper.ShowError("Please add at least one product to the cart before completing the purchase.");
                    return;
                }

                string paymentMethod = cmbPayment.SelectedItem?.ToString() ?? "Cash";
                var payload = new
                {
                    CustomerId = selectedCust.CustomerId,
                    PromotionId = isEdit ? existing!.PromotionId : (cmbPromotion.SelectedItem as PromotionOption)?.Id,
                    PaymentMethod = paymentMethod,
                    PaymentNotes = string.IsNullOrWhiteSpace(txtNotes.Text) ? null : txtNotes.Text.Trim(),
                    PurchaseItems = cart.Select(c => new
                    {
                        c.ProductId,
                        c.Quantity
                    }).ToList()
                };

                btnComplete.Enabled = false;
                var (success, error) = isEdit
                    ? await apiService.UpdatePurchaseWithDetailsAsync(payload, existing!.PurchaseId)
                    : await apiService.AddPurchaseWithDetailsAsync(payload);
                btnComplete.Enabled = true;

                if (success)
                {
                    saved = true;
                    DialogHelper.ShowSuccess(isEdit
                        ? "Purchase and linked payment record successfully updated."
                        : $"Purchase & {paymentMethod} payment recorded for {selectedCust.FullName} ({cart.Sum(c => c.SubTotal):C2}).");
                    modal.DialogResult = DialogResult.OK;
                }
                else
                {
                    DialogHelper.ShowError(string.IsNullOrWhiteSpace(error)
                        ? "Failed to save purchase."
                        : $"Failed to save purchase: {error}");
                }
            };

            RefreshCartGrid();
            DialogHelper.FitModalHeightToContent(modal);
            modal.ShowDialog();
            return saved;
        }
    }
}