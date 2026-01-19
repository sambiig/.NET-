using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MisterTicket1.Data;
using MisterTicket1.Dtos;
using MisterTicket1.Models;
using MisterTicket1.Services;

namespace MisterTicket1.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IJwtService _jwtService;

    public AuthController(AppDbContext db, IJwtService jwtService)
    {
        _db = db;
        _jwtService = jwtService;
    }

    // POST /api/Auth/register
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
    {
        Console.WriteLine($"=== REGISTER: {request.Email} ===");

        // Validation du modèle
        if (!ModelState.IsValid)
        {
            var errors = string.Join(", ", ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage));
            return BadRequest(new AuthResponse
            {
                Success = false,
                Message = $"Validation échouée: {errors}"
            });
        }

        // Vérifier si l'email existe déjà
        var existingUser = await _db.Users.FirstOrDefaultAsync(u => u.Email == request.Email);
        if (existingUser != null)
        {
            return BadRequest(new AuthResponse
            {
                Success = false,
                Message = "Cet email est déjà utilisé"
            });
        }

        // Déterminer le rôle (par défaut Client)
        var role = UserRoles.Client;
        if (!string.IsNullOrWhiteSpace(request.Role) && UserRoles.IsValid(request.Role))
        {
            // Seul un admin peut créer des utilisateurs avec un rôle spécifique
            var currentUserRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (currentUserRole == UserRoles.Admin)
            {
                role = request.Role;
            }
        }

        // Hasher le mot de passe (en production, utiliser BCrypt ou Argon2)
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        // Créer l'utilisateur
        var user = new AppUser
        {
            Email = request.Email,
            FullName = request.FullName,
            PasswordHash = passwordHash,
            Role = role
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        Console.WriteLine($"✅ Utilisateur créé: {user.Email} ({user.Role})");

        // Générer le token JWT
        var token = _jwtService.GenerateToken(user);

        return Ok(new AuthResponse
        {
            Success = true,
            Token = token,
            Message = "Inscription réussie",
            User = new UserInfo
            {
                Id = user.Id,
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role
            }
        });
    }

    // POST /api/Auth/login
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        Console.WriteLine($"=== LOGIN: {request.Email} ===");

        // Validation du modèle
        if (!ModelState.IsValid)
        {
            return BadRequest(new AuthResponse
            {
                Success = false,
                Message = "Email et mot de passe requis"
            });
        }

        // Trouver l'utilisateur
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == request.Email);
        if (user == null)
        {
            return Unauthorized(new AuthResponse
            {
                Success = false,
                Message = "Email ou mot de passe incorrect"
            });
        }

        // Vérifier le mot de passe
        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return Unauthorized(new AuthResponse
            {
                Success = false,
                Message = "Email ou mot de passe incorrect"
            });
        }

        // Vérifier si l'utilisateur est actif
        if (!user.IsActive)
        {
            return Unauthorized(new AuthResponse
            {
                Success = false,
                Message = "Votre compte a été désactivé"
            });
        }

        // Mettre à jour la date de dernière connexion
        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        Console.WriteLine($"✅ Login réussi: {user.Email} ({user.Role})");

        // Générer le token JWT
        var token = _jwtService.GenerateToken(user);

        return Ok(new AuthResponse
        {
            Success = true,
            Token = token,
            Message = "Connexion réussie",
            User = new UserInfo
            {
                Id = user.Id,
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role
            }
        });
    }

    // GET /api/Auth/me (utilisateur connecté)
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserInfo>> GetCurrentUser()
    {
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (userIdClaim == null || !Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        var user = await _db.Users.FindAsync(userId);
        if (user == null)
        {
            return NotFound();
        }

        return Ok(new UserInfo
        {
            Id = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            Role = user.Role
        });
    }
}
