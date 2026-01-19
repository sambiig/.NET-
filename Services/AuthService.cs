using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using MisterTicket1.Dtos;


namespace MisterTicket1.Services;

public class AuthService
{
    private readonly HttpClient _http;
    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly TokenStore _tokenStore;

    public AuthService(HttpClient http, AuthenticationStateProvider authStateProvider, TokenStore tokenStore)
    {
        _http = http;
        _authStateProvider = authStateProvider;
        _tokenStore = tokenStore;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("/api/Auth/register", request);
            var result = await response.Content.ReadFromJsonAsync<AuthResponse>();

            if (result?.Success == true && !string.IsNullOrEmpty(result.Token) && result.User != null)
            {
                // ✅ stock token côté serveur pour le handler
                _tokenStore.Set(result.Token);

                await SetAuthenticationAsync(result.Token, result.User);
            }

            return result ?? new AuthResponse { Success = false, Message = "Erreur inconnue" };
        }
        catch (Exception ex)
        {
            return new AuthResponse { Success = false, Message = $"Erreur: {ex.Message}" };
        }
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        try
        {
            var response = await _http.PostAsJsonAsync("/api/Auth/login", request);
            var result = await response.Content.ReadFromJsonAsync<AuthResponse>();

            if (result?.Success == true && !string.IsNullOrEmpty(result.Token) && result.User != null)
            {
                // ✅ stock token côté serveur pour le handler
                _tokenStore.Set(result.Token);

                await SetAuthenticationAsync(result.Token, result.User);
            }

            return result ?? new AuthResponse { Success = false, Message = "Erreur inconnue" };
        }
        catch (Exception ex)
        {
            return new AuthResponse { Success = false, Message = $"Erreur: {ex.Message}" };
        }
    }

    public async Task LogoutAsync()
    {
        // ✅ clear token côté serveur
        _tokenStore.Clear();

        await ((CustomAuthStateProvider)_authStateProvider).MarkUserAsLoggedOut();
    }

    private async Task SetAuthenticationAsync(string token, UserInfo user)
    {
        await ((CustomAuthStateProvider)_authStateProvider).MarkUserAsAuthenticated(token, user);
    }

    public async Task<UserInfo?> GetCurrentUserAsync()
    {
        var authState = await _authStateProvider.GetAuthenticationStateAsync();
        var user = authState.User;

        if (user.Identity?.IsAuthenticated != true)
            return null;

        var idClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(idClaim) || !Guid.TryParse(idClaim, out var userId))
            return null;

        return new UserInfo
        {
            Id = userId,
            Email = user.FindFirst(ClaimTypes.Email)?.Value ?? "",
            FullName = user.FindFirst(ClaimTypes.Name)?.Value ?? "",
            Role = user.FindFirst(ClaimTypes.Role)?.Value ?? ""
        };
    }
}
