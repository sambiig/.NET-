using System.Security.Claims;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using MisterTicket1.Dtos;

namespace MisterTicket1.Services;

public class CustomAuthStateProvider : AuthenticationStateProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ProtectedSessionStorage _sessionStorage;
    private readonly TokenStore _tokenStore;

    private const string TokenKey = "authToken";
    private const string UserKey = "authUser";

    public CustomAuthStateProvider(
        IHttpClientFactory httpClientFactory,
        ProtectedSessionStorage sessionStorage,
        TokenStore tokenStore)
    {
        _httpClientFactory = httpClientFactory;
        _sessionStorage = sessionStorage;
        _tokenStore = tokenStore;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            var tokenResult = await _sessionStorage.GetAsync<string>(TokenKey);
            var userResult = await _sessionStorage.GetAsync<UserInfo>(UserKey);

            if (!tokenResult.Success || string.IsNullOrEmpty(tokenResult.Value) ||
                !userResult.Success || userResult.Value == null)
            {
                return new AuthenticationState(
                    new ClaimsPrincipal(new ClaimsIdentity()));
            }

            var token = tokenResult.Value;
            var user = userResult.Value;

            // ✅ remettre le token dans le TokenStore (important après F5)
            _tokenStore.Set(token);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Role, user.Role)
            };

            var identity = new ClaimsIdentity(claims, "jwt");
            var principal = new ClaimsPrincipal(identity);

            return new AuthenticationState(principal);
        }
        catch
        {
            return new AuthenticationState(
                new ClaimsPrincipal(new ClaimsIdentity()));
        }
    }

    public async Task MarkUserAsAuthenticated(string token, UserInfo user)
    {
        await _sessionStorage.SetAsync(TokenKey, token);
        await _sessionStorage.SetAsync(UserKey, user);

        // ✅ pour HttpClient
        _tokenStore.Set(token);

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var identity = new ClaimsIdentity(claims, "jwt");
        var principal = new ClaimsPrincipal(identity);

        NotifyAuthenticationStateChanged(
            Task.FromResult(new AuthenticationState(principal)));
    }

    public async Task MarkUserAsLoggedOut()
    {
        await _sessionStorage.DeleteAsync(TokenKey);
        await _sessionStorage.DeleteAsync(UserKey);

        _tokenStore.Clear();

        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        NotifyAuthenticationStateChanged(
            Task.FromResult(new AuthenticationState(anonymous)));
    }
}
