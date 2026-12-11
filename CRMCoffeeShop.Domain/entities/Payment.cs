using System;

namespace CRMCoffeeShop.domain.entities
{
    public class Payment : SyncableEntity
    {
        public int PaymentId { get; set; }
        public string TransactionId { get; set; } = string.Empty;
        public int PurchaseId { get; set; }
        public int CustomerId { get; set; }
        public decimal AmountPaid { get; set; }
        public string PaymentMethod { get; set; } = "Cash";
        public DateTime PaymentDate { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = "Completed";
        public string? Notes { get; set; }

        // Audit metadata
        public string RecordedBy { get; set; } = "System";
        public string? LastModifiedBy { get; set; }
        public DateTime? LastModifiedAt { get; set; }
        public string? LastActionReason { get; set; }

        public Purchase? Purchase { get; set; }
        public Customer? Customer { get; set; }
    }
}