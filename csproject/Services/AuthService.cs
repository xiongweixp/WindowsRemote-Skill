using System.Security.Cryptography;
using System.Text;
using Win11RemoteControl.Models;

namespace Win11RemoteControl.Services;

public class AuthService
{
    private readonly ConfigService _config;

    public AuthService(ConfigService config)
    {
        _config = config;
        // Generate a token on first launch
        if (string.IsNullOrEmpty(_config.Current.AuthToken))
        {
            GenerateNewToken();
        }
    }

    public string GenerateNewToken()
    {
        var token = Guid.NewGuid().ToString("N")[..16].ToUpperInvariant();
        _config.Current.AuthToken = token;
        _config.Current.AuthTokenHash = HashToken(token);
        _config.Save();
        return token;
    }

    public bool Verify(string? token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        if (string.IsNullOrEmpty(_config.Current.AuthTokenHash)) return false;
        return HashToken(token) == _config.Current.AuthTokenHash;
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes("Win11RC_Salt:" + token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
