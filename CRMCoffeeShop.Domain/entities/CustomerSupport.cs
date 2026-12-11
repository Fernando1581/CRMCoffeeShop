using System;

namespace CRMCoffeeShop.domain.entities
{
    public class CustomerSupport : SyncableEntity
    {
        public int CustomerSupportId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Type { get; set; } = "Inquiry";
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ResolvedAt { get; set; }

        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public string? ArchiveReason { get; set; }
        public string? ArchivedBy { get; set; }
    }
}