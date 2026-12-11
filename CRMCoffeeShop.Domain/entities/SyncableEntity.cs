using System;

namespace CRMCoffeeShop.domain.entities
{
    public abstract class SyncableEntity
    {
        public Guid SyncId { get; set; } = Guid.NewGuid();
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public bool IsSynced { get; set; } = false;
    }
}