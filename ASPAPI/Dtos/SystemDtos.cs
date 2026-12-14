using System.ComponentModel.DataAnnotations;

namespace CRMCoffeeShop.api.Dtos;

public class LoginRequest
{
    [Required] public string Username { get; set; } = string.Empty;
    [Required] public string Password { get; set; } = string.Empty;
}

public class LoginResponseDto
{
    public string Token { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? TenantCode { get; set; }
}

public class AccountDto
{
    public int AppUserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? TenantCode { get; set; }
    public bool IsActive { get; set; }
}

public class AccountCreateRequest
{
    [Required, MaxLength(100)] public string Username { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string FullName { get; set; } = string.Empty;
    [Required, MinLength(6)] public string Password { get; set; } = string.Empty;
    [Required] public string Role { get; set; } = string.Empty;
    public string? TenantCode { get; set; }
}

public class AccountUpdateRequest
{
    [Required, MaxLength(150)] public string FullName { get; set; } = string.Empty;
    [Required] public string Role { get; set; } = string.Empty;
    public string? TenantCode { get; set; }
    public string? NewPassword { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ResetPasswordRequest
{
    [Required, MinLength(6)] public string NewPassword { get; set; } = string.Empty;
}