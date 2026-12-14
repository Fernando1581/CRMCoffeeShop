using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services
{
    public interface IPaymentService
    {
        Task<List<PaymentDto>> GetAllAsync(string? search = null, string? paymentMethod = null, DateTime? fromDate = null, DateTime? toDate = null);
        Task<PaymentDto?> GetByIdAsync(int id);
        Task<CustomerPaymentHistoryDto?> GetCustomerHistoryAsync(int customerId);
        Task<PaymentDto?> CorrectPaymentAsync(int id, PaymentCorrectionRequest request);
        Task<PaymentDto?> VoidPaymentAsync(int id, PaymentVoidRequest request);
    }

    public class PaymentService(ITenantContextProvider tenantProvider) : IPaymentService
    {
        private static IQueryable<Payment> BaseQuery(TenantCrmDbContext db) =>
            db.Payments
              .Include(p => p.Customer)
              .Include(p => p.Purchase)
              .ThenInclude(pur => pur!.PurchaseItems);

        private static bool IsAllMethodsFilter(string? paymentMethod)
        {
            if (string.IsNullOrWhiteSpace(paymentMethod)) return true;
            var trimmed = paymentMethod.Trim();
            return trimmed.Equals("All", StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals("All Methods", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("All ", StringComparison.OrdinalIgnoreCase);
        }

        private async Task EnsurePaymentsBackfilledAsync(TenantCrmDbContext db)
        {
            var missingPurchases = await db.Purchases
                .Where(pur => !db.Payments.Any(pay => pay.PurchaseId == pur.PurchaseId))
                .ToListAsync();

            if (missingPurchases.Count == 0)
                return;

            string tenantPrefix = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant).ToUpperInvariant();
            var now = DateTime.UtcNow;

            foreach (var pur in missingPurchases)
            {
                db.Payments.Add(new Payment
                {
                    TransactionId = $"TXN-{tenantPrefix}-{pur.PurchaseDate:yyyyMMdd}-{pur.PurchaseId:D4}",
                    PurchaseId = pur.PurchaseId,
                    CustomerId = pur.CustomerId,
                    AmountPaid = pur.TotalAmount,
                    PaymentMethod = string.IsNullOrWhiteSpace(pur.PaymentMethod) ? "Cash" : pur.PaymentMethod.Trim(),
                    PaymentDate = pur.PurchaseDate,
                    Status = pur.IsArchived ? "Voided" : "Completed",
                    RecordedBy = "System",
                    UpdatedAt = now,
                    IsSynced = false
                });
            }

            await db.SaveChangesAsync();
        }

        public async Task<List<PaymentDto>> GetAllAsync(string? search = null, string? paymentMethod = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            using var db = tenantProvider.CreateActiveDbContext();
            await EnsurePaymentsBackfilledAsync(db);

            var query = BaseQuery(db).AsNoTracking();

            if (!IsAllMethodsFilter(paymentMethod))
            {
                var method = paymentMethod!.Trim();
                query = query.Where(p => p.PaymentMethod == method);
            }

            if (fromDate.HasValue)
            {
                var start = fromDate.Value.Date;
                query = query.Where(p => p.PaymentDate >= start);
            }

            if (toDate.HasValue)
            {
                var endExclusive = toDate.Value.Date.AddDays(1);
                query = query.Where(p => p.PaymentDate < endExclusive);
            }

            var list = await query
                .OrderByDescending(p => p.PaymentDate)
                .ThenByDescending(p => p.PaymentId)
                .ToListAsync();

            var dtos = list.Select(ToDto).ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                dtos = dtos.Where(p =>
                    p.TransactionId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    $"#{p.PurchaseId}".Contains(term, StringComparison.OrdinalIgnoreCase)
                ).ToList();
            }

            return dtos;
        }

        public async Task<PaymentDto?> GetByIdAsync(int id)
        {
            using var db = tenantProvider.CreateActiveDbContext();
            await EnsurePaymentsBackfilledAsync(db);
            var payment = await BaseQuery(db).AsNoTracking().FirstOrDefaultAsync(p => p.PaymentId == id);
            return payment is null ? null : ToDto(payment);
        }

        public async Task<CustomerPaymentHistoryDto?> GetCustomerHistoryAsync(int customerId)
        {
            using var db = tenantProvider.CreateActiveDbContext();
            await EnsurePaymentsBackfilledAsync(db);

            var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == customerId);
            if (customer is null) return null;

            var payments = await BaseQuery(db)
                .AsNoTracking()
                .Where(p => p.CustomerId == customerId)
                .OrderByDescending(p => p.PaymentDate)
                .ThenByDescending(p => p.PaymentId)
                .ToListAsync();

            var paymentDtos = payments.Select(ToDto).ToList();
            var validPayments = paymentDtos.Where(p => !p.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase)).ToList();

            return new CustomerPaymentHistoryDto
            {
                CustomerId = customer.CustomerId,
                CustomerName = customer.FullName,
                EmailAddress = customer.EmailAddress,
                TotalAmountPaid = validPayments.Sum(p => p.AmountPaid),
                CompletedPaymentCount = validPayments.Count,
                Payments = paymentDtos
            };
        }

        public async Task<PaymentDto?> CorrectPaymentAsync(int id, PaymentCorrectionRequest request)
        {
            if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only authorized Managers or Admins can correct payment records.");

            if (string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException("A reason is required when correcting a payment.");

            using var db = tenantProvider.CreateActiveDbContext();
            var payment = await BaseQuery(db).FirstOrDefaultAsync(p => p.PaymentId == id);
            if (payment is null) return null;

            if (payment.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Cannot correct a voided payment record.");

            string before = $"Method={payment.PaymentMethod}; Amount={payment.AmountPaid:C2}; Status={payment.Status}; Notes={payment.Notes ?? "None"}";

            payment.PaymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod) ? payment.PaymentMethod : request.PaymentMethod.Trim();
            payment.AmountPaid = Math.Round(request.AmountPaid, 2);
            payment.Notes = string.IsNullOrWhiteSpace(request.Notes) ? payment.Notes : request.Notes.Trim();
            payment.Status = "Corrected";
            payment.LastModifiedBy = tenantProvider.CurrentActor;
            payment.LastModifiedAt = DateTime.UtcNow;
            payment.LastActionReason = request.Reason.Trim();
            payment.UpdatedAt = DateTime.UtcNow;
            payment.IsSynced = false;

            if (payment.Purchase != null)
            {
                payment.Purchase.PaymentMethod = payment.PaymentMethod;
                payment.Purchase.UpdatedAt = DateTime.UtcNow;
                payment.Purchase.IsSynced = false;
            }

            string after = $"Method={payment.PaymentMethod}; Amount={payment.AmountPaid:C2}; Status={payment.Status}; Notes={payment.Notes ?? "None"}";

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = tenantProvider.CurrentTenant,
                EntityType = "Payment",
                EntityId = payment.PaymentId,
                EntityName = $"{payment.TransactionId} ({payment.Customer?.FullName ?? "Customer"})",
                Action = "Corrected",
                Reason = request.Reason.Trim(),
                PreviousValues = before,
                UpdatedValues = after,
                PerformedBy = tenantProvider.CurrentActor,
                ActorRole = tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            return ToDto(payment);
        }

        public async Task<PaymentDto?> VoidPaymentAsync(int id, PaymentVoidRequest request)
        {
            if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only authorized Managers or Admins can void payment records.");

            if (string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException("A reason is required when voiding a payment.");

            using var db = tenantProvider.CreateActiveDbContext();
            var payment = await BaseQuery(db).FirstOrDefaultAsync(p => p.PaymentId == id);
            if (payment is null) return null;

            if (payment.Status.Equals("Voided", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("This payment record is already voided.");

            string before = $"Method={payment.PaymentMethod}; Amount={payment.AmountPaid:C2}; Status={payment.Status}";

            payment.Status = "Voided";
            payment.LastModifiedBy = tenantProvider.CurrentActor;
            payment.LastModifiedAt = DateTime.UtcNow;
            payment.LastActionReason = request.Reason.Trim();
            payment.UpdatedAt = DateTime.UtcNow;
            payment.IsSynced = false;

            string after = $"Method={payment.PaymentMethod}; Amount={payment.AmountPaid:C2}; Status=Voided";

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = tenantProvider.CurrentTenant,
                EntityType = "Payment",
                EntityId = payment.PaymentId,
                EntityName = $"{payment.TransactionId} ({payment.Customer?.FullName ?? "Customer"})",
                Action = "Voided",
                Reason = request.Reason.Trim(),
                PreviousValues = before,
                UpdatedValues = after,
                PerformedBy = tenantProvider.CurrentActor,
                ActorRole = tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            return ToDto(payment);
        }

        public static PaymentDto ToDto(Payment p) => new()
        {
            PaymentId = p.PaymentId,
            TransactionId = p.TransactionId,
            PurchaseId = p.PurchaseId,
            CustomerId = p.CustomerId,
            CustomerName = p.Customer?.FullName ?? string.Empty,
            CustomerEmail = p.Customer?.EmailAddress ?? string.Empty,
            AmountPaid = p.AmountPaid,
            PaymentMethod = p.PaymentMethod,
            PaymentDate = p.PaymentDate,
            Status = p.Status,
            Notes = p.Notes,
            RecordedBy = p.RecordedBy,
            LastModifiedBy = p.LastModifiedBy,
            LastModifiedAt = p.LastModifiedAt,
            LastActionReason = p.LastActionReason,
            ItemsSummary = p.Purchase != null
                ? string.Join(", ", p.Purchase.PurchaseItems.Select(i => $"{i.Quantity}x {i.ProductName}"))
                : string.Empty,
            PurchaseTotal = p.Purchase?.TotalAmount ?? p.AmountPaid
        };
    }
}