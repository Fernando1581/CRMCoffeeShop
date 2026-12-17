
using System;
using System.Collections.Generic;

namespace CRMCoffeeShop.domain.entities
{
    public class Promotion : SyncableEntity
    {
        public int PromotionId { get; set; }
        public string PromoName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? StrategicObjective { get; set; }
        public string? ReasonForCreation { get; set; }
        public string? SupportingEvidence { get; set; }
        public string DiscountDisplay { get; set; } = string.Empty;
        public decimal DiscountPercent { get; set; }
        public string TargetSegment { get; set; } = "All";
        public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;
        public DateTime EndDate { get; set; } = DateTime.UtcNow.Date.AddDays(30);
        public bool IsActive { get; set; } = true;
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public string? ArchiveReason { get; set; }
        public ICollection<PromotionAssignment> Assignments { get; set; } = new List<PromotionAssignment>();
    }
}
