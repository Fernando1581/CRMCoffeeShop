using System;

namespace CRMCoffeeShop.domain.entities
{
    public class AppUser : SyncableEntity
    {
        public int AppUserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "Staff"; // Super Admin, Admin, Manager, Staff
        public string? TenantCode { get; set; } // Null only for Super Admin; required for Admin, Manager, Staff
        public bool IsActive { get; set; } = true;
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public string? ArchiveReason { get; set; }
    }

    public class FunctionRoom : SyncableEntity
    {
        public int FunctionRoomId { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public int Capacity { get; set; }
        public string Status { get; set; } = "Available";
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public string? ArchiveReason { get; set; }
    }

    public class SystemSetting
    {
        public int SystemSettingId { get; set; }
        public string SettingKey { get; set; } = string.Empty;
        public string SettingValue { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}