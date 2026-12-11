using System;

namespace CRMCoffeeShop.domain.entities
{
    public class AuditLog : SyncableEntity
    {
        public int AuditLogId { get; set; }
        public string TenantCode { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public int EntityId { get; set; }
        public string EntityName { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string? PreviousValues { get; set; }
        public string? UpdatedValues { get; set; }
        public string PerformedBy { get; set; } = "System";
        public string ActorRole { get; set; } = "System";
        public DateTime PerformedAt { get; set; } = DateTime.UtcNow;
    }
}