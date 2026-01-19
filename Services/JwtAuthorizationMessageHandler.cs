using System.Net.Http.Headers;

namespace MisterTicket1.Services;

public sealed class JwtAuthorizationMessageHandler : DelegatingHandler
{
    private readonly TokenStore _tokenStore;

    public JwtAuthorizationMessageHandler(TokenStore tokenStore)
    {
        _tokenStore = tokenStore;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = _tokenStore.Token;

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            Console.WriteLine($"✅ Bearer ajouté ({token.Length} chars) -> {request.Method} {request.RequestUri}");
        }
        else
        {
            Console.WriteLine($"❌ TokenStore vide -> {request.Method} {request.RequestUri}");
        }

        return base.SendAsync(request, cancellationToken);
    }
}
