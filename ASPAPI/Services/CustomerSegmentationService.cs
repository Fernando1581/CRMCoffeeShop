using System;
using System.Collections.Generic;
using System.Linq;
using CRMCoffeeShop.domain.entities;

namespace CRMCoffeeShop.api.Services
{
    public sealed class CustomerSegmentationOptions
    {
        public int NewCustomerDays { get; set; } = 30;
        public int FrequentPurchaseWindowDays { get; set; } = 90;
        public int FrequentPurchaseMinimum { get; set; } = 4;
        public decimal HighValuePercentile { get; set; } = 75m;
    }

    public interface ICustomerSegmentationService
    {
        IReadOnlyDictionary<int, CustomerSegmentResult> Classify(
            IReadOnlyCollection<CustomerPurchaseProfile> customers,
            DateTime asOfUtc,
            int inactivityDays,
            CustomerSegmentationOptions? options = null);
    }

    public sealed class CustomerSegmentationService : ICustomerSegmentationService
    {
        public IReadOnlyDictionary<int, CustomerSegmentResult> Classify(
            IReadOnlyCollection<CustomerPurchaseProfile> customers,
            DateTime asOfUtc,
            int inactivityDays,
            CustomerSegmentationOptions? options = null)
        {
            options ??= new CustomerSegmentationOptions();
            inactivityDays = Math.Max(1, inactivityDays);
            int newDays = Math.Max(1, options.NewCustomerDays);
            int frequentWindow = Math.Max(1, options.FrequentPurchaseWindowDays);
            int frequentMinimum = Math.Max(2, options.FrequentPurchaseMinimum);
            decimal percentile = Math.Clamp(options.HighValuePercentile, 0m, 100m);

            var normalized = customers.Select(c => new
            {
                Profile = c,
                Dates = c.PurchaseDates.Where(d => d <= asOfUtc).Select(NormalizeUtc).OrderBy(d => d).ToArray()
            }).ToList();

            var spenders = normalized.Where(x => x.Dates.Length > 0)
                .Select(x => x.Profile.TotalSpent).OrderBy(x => x).ToArray();
            int percentileIndex = spenders.Length == 0
                ? 0
                : Math.Clamp((int)Math.Ceiling((double)percentile / 100d * spenders.Length) - 1, 0, spenders.Length - 1);
            decimal highValueCutoff = spenders.Length == 0 ? decimal.MaxValue : spenders[percentileIndex];

            var results = new Dictionary<int, CustomerSegmentResult>();
            foreach (var item in normalized)
            {
                var dates = item.Dates;
                int count = dates.Length;
                DateTime? last = count == 0 ? null : dates[^1];
                int? daysSince = last.HasValue ? Math.Max(0, (int)(asOfUtc.Date - last.Value.Date).TotalDays) : null;
                int recentCount = dates.Count(d => d >= asOfUtc.AddDays(-frequentWindow));
                double? averageGap = count < 2 ? null : dates.Zip(dates.Skip(1), (a, b) => (b - a).TotalDays).Average();
                bool inactive = count > 0 && daysSince >= inactivityDays;
                bool frequent = !inactive && recentCount >= frequentMinimum;
                bool highValue = !inactive && count > 0 && item.Profile.TotalSpent >= highValueCutoff;

                string segment;
                if (count == 0)
                    segment = (asOfUtc.Date - item.Profile.CreatedAt.ToUniversalTime().Date).TotalDays <= newDays
                        ? "New" : "Never Purchased";
                else if (inactive)
                    segment = "Inactive";
                else if (frequent)
                    segment = "Frequent";
                else if (highValue)
                    segment = "High-Value";
                else if (count >= 2)
                    segment = "Regular";
                else
                    segment = (asOfUtc.Date - dates[0].Date).TotalDays <= newDays ? "New" : "Regular";

                results[item.Profile.CustomerId] = new CustomerSegmentResult
                {
                    CustomerId = item.Profile.CustomerId,
                    Segment = segment,
                    IsInactive = inactive,
                    IsFrequent = frequent,
                    IsHighValue = highValue,
                    PurchaseCount = count,
                    RecentPurchaseCount = recentCount,
                    DaysSinceLastPurchase = daysSince,
                    AverageDaysBetweenPurchases = averageGap
                };
            }

            return results;
        }

        private static DateTime NormalizeUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
