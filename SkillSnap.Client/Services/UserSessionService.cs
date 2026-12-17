
using System.Text;
using System.Text.Json;

namespace SkillSnap.Client.Services;

public class UserSessionService
{
    public string? UserId { get; private set; }
    public string? Email { get; private set; }
    public string? Role { get; private set; }
    public int? PortfolioUserId { get; private set; }

    public bool IsLoggedIn => !string.IsNullOrWhiteSpace(UserId);

    public int? CurrentProjectId { get; private set; }

    public event Action? OnChange;

    public void SetSession(string token)
    {
        ClearSession();

        var parts = token.Split('.');

        if (parts.Length != 3)
            return;

        var payload = parts[1]
            .Replace('-', '+')
            .Replace('_', '/');

        payload += (payload.Length % 4) switch
        {
            2 => "==",
            3 => "=",
            _ => ""
        };

        var json = Encoding.UTF8.GetString(
            Convert.FromBase64String(payload));

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        UserId = ReadClaim(root,
            "sub",
            "nameid",
            "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier");

        Email = ReadClaim(root,
            "email",
            "emailaddress",
            "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");

        Role = ReadClaim(root,
            "role",
            "roles",
            "http://schemas.microsoft.com/ws/2008/06/identity/claims/role");

        var portfolioId = ReadClaim(root, "portfolioUserId");

        if (int.TryParse(portfolioId, out var parsedPortfolioId))
        {
            PortfolioUserId = parsedPortfolioId;
        }

        OnChange?.Invoke();
    }

    public void SetCurrentProject(int? projectId)
    {
        CurrentProjectId = projectId;
        OnChange?.Invoke();
    }

    public void ClearSession()
    {
        UserId = null;
        Email = null;
        Role = null;
        PortfolioUserId = null;
        CurrentProjectId = null;

        OnChange?.Invoke();
    }

    private static string? ReadClaim(
        JsonElement root,
        params string[] claimNames)
    {
        foreach (var claimName in claimNames)
        {
            if (!root.TryGetProperty(claimName, out var value))
                continue;

            if (value.ValueKind == JsonValueKind.String)
                return value.GetString();

            if (value.ValueKind == JsonValueKind.Array &&
                value.GetArrayLength() > 0)
            {
                return value[0].GetString();
            }
        }

        return null;
    }
}
