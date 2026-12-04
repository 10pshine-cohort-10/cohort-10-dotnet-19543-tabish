using System.ComponentModel.DataAnnotations;

namespace TaskManagement.Api.Models;

public sealed class LoginRequest
{
    [Required, StringLength(256)]
    public string UserName { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string Password { get; init; } = string.Empty;
}
