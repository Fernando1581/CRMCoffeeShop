using System;
using System.ComponentModel.DataAnnotations;

namespace CRMCoffeeShop.api.Dtos;

public class StoreBranchDto
{
    public int StoreBranchId { get; set; }
    public string BranchCode { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string BranchManagerName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class StoreBranchSaveRequest
{
    public int StoreBranchId { get; set; }
    [Required, MaxLength(150)] public string BranchName { get; set; } = string.Empty;
    [Required, MaxLength(300)] public string Address { get; set; } = string.Empty;
    [MaxLength(30)] public string ContactNumber { get; set; } = string.Empty;
    [MaxLength(150)] public string BranchManagerName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
