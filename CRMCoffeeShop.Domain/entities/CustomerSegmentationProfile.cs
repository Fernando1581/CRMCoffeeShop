using System;
using System.Collections.Generic;

namespace CRMCoffeeShop.domain.entities
{
    public sealed class CustomerPurchaseProfile
    {
        public int CustomerId { get; init; }
        public DateTime CreatedAt { get; init; }
        public IReadOnlyList<DateTime> PurchaseDates { get; init; } = Array.Empty<DateTime>();
        public decimal TotalSpent { get; init; }
    }

    public sealed class CustomerSegmentResult
    {
        public int CustomerId { get; init; }
        public string Segment { get; init; } = "New";
        public bool IsInactive { get; init; }
        public bool IsFrequent { get; init; }
        public bool IsHighValue { get; init; }
        public int PurchaseCount { get; init; }
        public int RecentPurchaseCount { get; init; }
        public int? DaysSinceLastPurchase { get; init; }
        public double? AverageDaysBetweenPurchases { get; init; }
    }
}
