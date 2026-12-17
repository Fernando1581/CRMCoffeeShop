
using System;
using System.Collections.Generic;

namespace CRMCoffeeShop.domain.entities
{
    public class Customer : SyncableEntity
    {
        public int CustomerId { get; set; }

        public string FirstName { get; set; } = string.Empty;
        public string? MiddleName { get; set; }
        public string LastName { get; set; } = string.Empty;

        public string EmailAddress { get; set; } = string.Empty;

        public int LoyaltyPoints { get; set; } = 0;

        public bool EmailConsent { get; set; } = false;
        public DateTime? UnsubscribedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public string? ArchiveReason { get; set; }
        public string? ArchivedBy { get; set; }

        public string FullName =>
            $"{FirstName} {MiddleName} {LastName}".Replace("  ", " ").Trim();

        public ICollection<Purchase> Purchases { get; set; } = new List<Purchase>();

        public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    }
}
