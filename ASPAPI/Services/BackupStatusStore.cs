using CRMCoffeeShop.api.Dtos;

namespace CRMCoffeeShop.api.Services;

public interface IBackupStatusStore
{
    SyncStatusDto Last { get; set; }
}

public sealed class BackupStatusStore : IBackupStatusStore
{
    private SyncStatusDto _last = new()
    {
        TenantCode = "ALL",
        IsCloudReachable = false,
        Message = "Initial automatic cloud backup starting..."
    };

    public SyncStatusDto Last
    {
        get => _last;
        set => _last = value;
    }
}