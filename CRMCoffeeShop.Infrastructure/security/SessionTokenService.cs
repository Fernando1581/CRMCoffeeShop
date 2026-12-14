using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace CRMCoffeeShop.infrastructure.security
{
    public record AuthSessionPayload(int UserId, string Username, string FullName, string Role, string? TenantCode, DateTime ExpiresUtc);

    public class SessionTokenService
    {
        private readonly byte[] _key;

        public SessionTokenService(IConfiguration config)
        {
            var secret = config["Security:TokenSigningKey"];
            if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
                throw new InvalidOperationException(
                    "Security:TokenSigningKey must be configured with a strong value (>= 32 chars). Refusing to start with an insecure default.");
            _key = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        }

        public string CreateToken(AuthSessionPayload payload)
        {
            var json = JsonSerializer.Serialize(payload);
            var payloadB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
            using var hmac = new HMACSHA256(_key);
            var sigB64 = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadB64)));
            return $"{payloadB64}.{sigB64}";
        }

        public AuthSessionPayload? ValidateToken(string? token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            var parts = token.Split('.');
            if (parts.Length != 2) return null;

            try
            {
                using var hmac = new HMACSHA256(_key);
                var expectedSig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(parts[0])));
                if (!CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(expectedSig),
                        Encoding.UTF8.GetBytes(parts[1])))
                    return null;

                var json = Encoding.UTF8.GetString(Convert.FromBase64String(parts[0]));
                var payload = JsonSerializer.Deserialize<AuthSessionPayload>(json);
                if (payload is null || payload.ExpiresUtc < DateTime.UtcNow) return null;
                return payload;
            }
            catch (FormatException) { return null; }
            catch (JsonException) { return null; }
        }
    }
}