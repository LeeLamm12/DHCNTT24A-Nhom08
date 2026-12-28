using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LabDesk.Tests.Support;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly object _loginGate = new();
    private Task<string>? _loginTask;

    static ApiFactory()
    {
        Environment.SetEnvironmentVariable(
            "JwtSettings__Secret", "test-only-jwt-secret-with-at-least-thirty-two-bytes");
    }

    public ApiFactory()
    {
        Clock = new ManualClock(new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero));
    }

    public ManualClock Clock { get; }

    /// <summary>Allows future tests to replace infrastructure services, such as a DbContext with SQLite.</summary>
    public Action<IServiceCollection>? ConfigureTestServices { get; set; }

    /// <summary>
    /// Logs in once per factory instance and applies the cached bearer token to each provided client.
    /// TODO: align the response property with the AuthController contract when L-08 is merged.
    /// </summary>
    public async Task AuthenticateOnceAsync(
        HttpClient client,
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        Task<string> loginTask;
        lock (_loginGate)
        {
            _loginTask ??= LoginAsync(email, password, cancellationToken);
            loginTask = _loginTask;
        }

        var accessToken = await loginTask.ConfigureAwait(false);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        TestHostLogging.DisableProviders(builder);

        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["JwtSettings:Secret"] = "test-only-jwt-secret-with-at-least-thirty-two-bytes",
                ["QrSettings:Secret"] = "test-only-qr-secret-with-at-least-thirty-two-bytes"
            }));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            ConfigureTestServices?.Invoke(services);
        });
    }

    private async Task<string> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        using var client = CreateClient();
        using var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { Email = email, Password = password },
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (TryGetAccessToken(document.RootElement, out var accessToken))
        {
            return accessToken;
        }

        throw new InvalidOperationException("Phản hồi đăng nhập không có accessToken.");
    }

    private static bool TryGetAccessToken(JsonElement root, out string accessToken)
    {
        foreach (var propertyName in new[] { "accessToken", "AccessToken" })
        {
            if (root.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String)
            {
                accessToken = property.GetString()!;
                return true;
            }
        }

        accessToken = string.Empty;
        return false;
    }
}
