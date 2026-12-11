using System;

namespace CRMCoffeeShop.domain.entities
{
    public class LoyaltyReward : SyncableEntity
    {
        public int LoyaltyRewardId { get; set; }
        public string RewardName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int PointsRequired { get; set; }
        public string RewardValueDisplay { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class RewardRedemption : SyncableEntity
    {
        public int RewardRedemptionId { get; set; }
        public int CustomerId { get; set; }
        public int LoyaltyRewardId { get; set; }
        public string RewardName { get; set; } = string.Empty;
        public int PointsUsed { get; set; }
        public DateTime RedeemedAt { get; set; } = DateTime.UtcNow;
        public string RedeemedBy { get; set; } = "System";

        public Customer? Customer { get; set; }
        public LoyaltyReward? LoyaltyReward { get; set; }
    }

    public class PromotionAssignment : SyncableEntity
    {
        public int PromotionAssignmentId { get; set; }
        public int PromotionId { get; set; }
        public int CustomerId { get; set; }
        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
        public string AssignedBy { get; set; } = "System";
        public bool HasPurchasedAfter { get; set; }
        public int? ResultingPurchaseId { get; set; }
        public DateTime? ResultingPurchaseDate { get; set; }

        public Promotion? Promotion { get; set; }
        public Customer? Customer { get; set; }
    }

    public class BiActionRecord : SyncableEntity
    {
        public int BiActionRecordId { get; set; }
        public string ActionKey { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending"; // Pending, In Progress, Completed
        public string UpdatedBy { get; set; } = "System";
    }
}