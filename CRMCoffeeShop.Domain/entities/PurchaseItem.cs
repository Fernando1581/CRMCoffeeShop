namespace CRMCoffeeShop.domain.entities
{
    public class PurchaseItem : SyncableEntity
    {
        public int PurchaseItemId { get; set; }
        public int PurchaseId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal SubTotal { get; set; }

        public Purchase? Purchase { get; set; }
        public Product? Product { get; set; }
    }
}