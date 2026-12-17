using System;
using System.Collections.Generic;

namespace CRMCoffeeShop.domain.entities
{
    public class Purchase : SyncableEntity
    {
        public int PurchaseId { get; set; }
        public int CustomerId { get; set; }
        public DateTime PurchaseDate { get; set; } = DateTime.UtcNow;
        public decimal TotalAmount { get; set; }
        public decimal SubtotalBeforeDiscount { get; set; }
        public decimal DiscountAmount { get; set; }
        public int? PromotionId { get; set; }
        public string PaymentMethod { get; set; } = "Cash";
        public int PointsEarned { get; set; }
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public string? ArchiveReason { get; set; }
        public string? ArchivedBy { get; set; }
        public Customer? Customer { get; set; }
        public ICollection<PurchaseItem> PurchaseItems { get; set; } = new List<PurchaseItem>();
        public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    }
}