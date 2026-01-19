using System.ComponentModel.DataAnnotations;

namespace MisterTicket1.Models;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(100)]
    public string Email { get; set; } = "";

    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = "";

    [Required]
    public string PasswordHash { get; set; } = "";

    [Required]
    [MaxLength(50)]
    public string Role { get; set; } = UserRoles.Client; // Par défaut Client

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastLoginAt { get; set; }

    public bool IsActive { get; set; } = true;
}

// Classe statique pour les rôles
public static class UserRoles
{
    public const string Admin = "Admin";
    public const string Organisateur = "Organisateur";
    public const string Client = "Client";

    public static readonly string[] All = { Admin, Organisateur, Client };

    public static bool IsValid(string role)
    {
        return All.Contains(role);
    }
}
