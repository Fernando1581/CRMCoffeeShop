using System.Security.Cryptography;
using System.Text;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public sealed class EmailUnsubscribeController : ControllerBase
{
    private readonly ITenantContextProvider _tenantProvider;
    private readonly IConfiguration _configuration;

    public EmailUnsubscribeController(ITenantContextProvider tenantProvider, IConfiguration configuration)
    {
        _tenantProvider = tenantProvider;
        _configuration = configuration;
    }

    [HttpGet("public/email/unsubscribe")]
    public IActionResult ConfirmUnsubscribe([FromQuery] string tenant, [FromQuery] int customerId, [FromQuery] string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return BadRequest("Invalid unsubscribe link.");
        var safeTenant = System.Net.WebUtility.HtmlEncode(tenant);
        var safeToken = System.Net.WebUtility.HtmlEncode(token);
        var html = $"<!doctype html><html><head><meta charset=\"utf-8\"><title>Email preferences</title></head><body style=\"font-family:Arial,sans-serif;max-width:560px;margin:60px auto;padding:24px\"><h2>Unsubscribe from marketing emails</h2><p>Confirm that you no longer want to receive marketing emails from this coffee shop.</p><form method=\"post\" action=\"/public/email/unsubscribe\"><input type=\"hidden\" name=\"tenant\" value=\"{safeTenant}\"><input type=\"hidden\" name=\"customerId\" value=\"{customerId}\"><input type=\"hidden\" name=\"token\" value=\"{safeToken}\"><button type=\"submit\">Confirm unsubscribe</button></form></body></html>";
        return Content(html, "text/html");
    }

    [HttpPost("public/email/unsubscribe")]
    public async Task<IActionResult> Unsubscribe([FromForm] string tenant, [FromForm] int customerId, [FromForm] string token)
    {
        var secret = _configuration["Security:TokenSigningKey"];
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32 || string.IsNullOrWhiteSpace(token))
            return BadRequest(new { message = "Unsubscribe link is invalid or unavailable." });

        try
        {
            _tenantProvider.CurrentTenant = tenant;
            _tenantProvider.IsAuthenticated = true;
            _tenantProvider.CurrentActor = "EmailUnsubscribe";
            _tenantProvider.CurrentRole = "System";
            using var db = _tenantProvider.CreateActiveDbContext();
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == customerId && !c.IsArchived);
            if (customer is null) return NotFound(new { message = "Customer record not found." });

            var payload = $"{_tenantProvider.CurrentTenant}|{customer.CustomerId}|{customer.EmailAddress}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var expected = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
            byte[] expectedBytes = Encoding.UTF8.GetBytes(expected);
            byte[] suppliedBytes = Encoding.UTF8.GetBytes(token);
            if (expectedBytes.Length != suppliedBytes.Length || !CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
                return BadRequest(new { message = "Unsubscribe link is invalid or expired." });

            if (customer.UnsubscribedAt is null)
            {
                customer.UnsubscribedAt = DateTime.UtcNow;
                customer.EmailConsent = false;
                await db.SaveChangesAsync();
            }
            return Ok(new { message = "You have been unsubscribed from marketing emails." });
        }
        catch (Exception)
        {
            return BadRequest(new { message = "Unsubscribe link is invalid or unavailable." });
        }
    }

}
