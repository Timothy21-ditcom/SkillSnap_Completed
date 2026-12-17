using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.JSInterop;
using SkillSnap.Client.Models;

namespace SkillSnap.Client.Services;

public class AuthService
{
    private readonly HttpClient _httpClient;
    private readonly IJSRuntime _jsRuntime;
    private readonly UserSessionService _userSession;

    private const string TokenKey = "skillsnap_auth_token";

    public AuthService(
        HttpClient httpClient,
        IJSRuntime jsRuntime,
        UserSessionService userSession)
    {
        _httpClient = httpClient;
        _jsRuntime = jsRuntime;
        _userSession = userSession;
    }

    public async Task InitializeAsync()
    {
        var token = await _jsRuntime.InvokeAsync<string?>(
            "localStorage.getItem", TokenKey);

        if (!string.IsNullOrWhiteSpace(token))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);

            _userSession.SetSession(token);
        }
    }

    public async Task<string> RegisterAsync(RegisterRequest request)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/auth/register", request);

        var content = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                content,
                null,
                response.StatusCode);
        }

        return content;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/auth/login", request);

        var content = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                content,
                null,
                response.StatusCode);
        }

        var authResponse =
            System.Text.Json.JsonSerializer.Deserialize<AuthResponse>(
                content,
                new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

        if (authResponse == null ||
            string.IsNullOrWhiteSpace(authResponse.Token))
        {
            throw new InvalidOperationException(
                "The API returned an invalid authentication response.");
        }

        await _jsRuntime.InvokeVoidAsync(
            "localStorage.setItem",
            TokenKey,
            authResponse.Token);

        _userSession.SetSession(authResponse.Token);

        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                authResponse.Token);

        return authResponse;
    }

    public async Task LogoutAsync()
    {
        await _jsRuntime.InvokeVoidAsync(
            "localStorage.removeItem", TokenKey);

        _httpClient.DefaultRequestHeaders.Authorization = null;

        _userSession.ClearSession();
    }
}
