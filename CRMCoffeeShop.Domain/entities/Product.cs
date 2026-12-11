using System;

namespace CRMCoffeeShop.domain.entities
{
    public class Product : SyncableEntity
    {
        public int ProductId { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string Category { get; set; } = "Beverage";
        public decimal UnitPrice { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public string? ArchiveReason { get; set; }
        public string? ArchivedBy { get; set; }
    }
}