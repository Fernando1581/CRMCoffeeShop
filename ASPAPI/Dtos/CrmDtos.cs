using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRMCoffeeShop.api.Dtos;

public class ArchiveRequest
{
    [Required(ErrorMessage = "A reason is required to archive.")]
    public string Reason { get; set; } = string.Empty;
}


public class ArchivePromotionRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}

public class RestoreRequest
{
    public string Reason { get; set; } = "Restored by authorized user";
}

// ---------- Customers ----------
public class CustomerRequest
{
    [Required, MaxLength(100)] public string FirstName { get; set; } = string.Empty;
    [MaxLength(100)] public string? MiddleName { get; set; }
    [Required, MaxLength(100)] public string LastName { get; set; } = string.Empty;
    [Required, EmailAddress, MaxLength(256)] public string EmailAddress { get; set; } = string.Empty;
    public bool? EmailConsent { get; set; }
}

// ---------- Products ----------
public class ProductRequest
{
    [MaxLength(50)] public string? ProductCode { get; set; }
    [Required, MaxLength(200)] public string ProductName { get; set; } = string.Empty;
    [MaxLength(100)] public string Category { get; set; } = "Beverage";
    [Range(0.01, 1_000_000)] public decimal UnitPrice { get; set; }
    public bool IsActive { get; set; } = true;
}

// ---------- Purchases ----------
public class PurchaseItemRequest
{
    public int ProductId { get; set; }
    [Range(1, 10_000)] public int Quantity { get; set; }
}

public class PurchaseRequest
{
    public int CustomerId { get; set; }
    public int? PromotionId { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    [MaxLength(500)] public string? PaymentNotes { get; set; }
    [MinLength(1)] public List<PurchaseItemRequest> PurchaseItems { get; set; } = new();
}

public class PurchaseLineDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal SubTotal { get; set; }
}

public class PurchaseDto
{
    public int PurchaseId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string ItemsSummary { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public int? PromotionId { get; set; }
    public decimal PromotionDiscount { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public string TransactionId { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = "Completed";
    public string? PaymentNotes { get; set; }
    public int PointsEarned { get; set; }
    public DateTime PurchaseDate { get; set; }
    public bool IsArchived { get; set; }
    public string? ArchiveReason { get; set; }
    public List<PurchaseLineDto> Items { get; set; } = new();
}

// ---------- Payments ----------
public class PaymentDto
{
    public int PaymentId { get; set; }
    public string TransactionId { get; set; } = string.Empty;
    public int PurchaseId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public decimal AmountPaid { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public DateTime PaymentDate { get; set; }
    public string Status { get; set; } = "Completed";
    public string? Notes { get; set; }
    public string RecordedBy { get; set; } = string.Empty;
    public string? LastModifiedBy { get; set; }
    public DateTime? LastModifiedAt { get; set; }
    public string? LastActionReason { get; set; }
    public string ItemsSummary { get; set; } = string.Empty;
    public decimal PurchaseTotal { get; set; }
}

public class PaymentCorrectionRequest
{
    [Required, MaxLength(50)] public string PaymentMethod { get; set; } = "Cash";
    [Range(0.01, 1_000_000)] public decimal AmountPaid { get; set; }
    [MaxLength(500)] public string? Notes { get; set; }
    [Required(ErrorMessage = "A reason is required when correcting a payment.")]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class PaymentVoidRequest
{
    [Required(ErrorMessage = "A reason is required when voiding a payment.")]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class CustomerPaymentHistoryDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string EmailAddress { get; set; } = string.Empty;
    public decimal TotalAmountPaid { get; set; }
    public int CompletedPaymentCount { get; set; }
    public List<PaymentDto> Payments { get; set; } = new();
}

// ---------- Customer Support ----------
public class SupportTicketRequest
{
    [Required] public string CustomerName { get; set; } = string.Empty;
    [Required, MaxLength(50)] public string Type { get; set; } = "Inquiry";
    [Required] public string Message { get; set; } = string.Empty;
}

// ---------- BI & Cloud Sync ----------
public class ChartPointDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public int SecondaryCount { get; set; }
    public string DetailSummary { get; set; } = string.Empty;
}

public class SyncStatusDto
{
    public string TenantCode { get; set; } = string.Empty;
    public bool IsCloudReachable { get; set; }
    public int PendingLocalRecords { get; set; }
    public int SyncedRecordsCount { get; set; }
    public DateTime? LastSyncTime { get; set; }
    public string Message { get; set; } = string.Empty;
}