using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using SquadFirstApp.Models;

namespace SquadFirstApp.Services;

public class GitHubCopilotService : IGitHubCopilotService, IDisposable
{
    private const string CopilotTokenUrl = "https://api.github.com/copilot_internal/v2/token";
    private const string ChatCompletionsUrl = "https://api.githubcopilot.com/chat/completions";
    private const string SystemPrompt = "Tu es un assistant serviable. Réponds en français.";
    private const string ModelId = "claude-sonnet-4-6";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<GitHubCopilotService> _logger;

    private string? _sessionToken;
    private DateTime _sessionTokenExpiry = DateTime.MinValue;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public GitHubCopilotService(IHttpClientFactory httpClientFactory, ILogger<GitHubCopilotService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<string> SendMessageAsync(IList<ChatMessage> history, CancellationToken cancellationToken = default)
    {
        var sessionToken = await GetSessionTokenAsync(cancellationToken);

        var messages = new List<ApiMessage>
        {
            new() { Role = "system", Content = SystemPrompt }
        };

        foreach (var msg in history)
        {
            messages.Add(new ApiMessage
            {
                Role = msg.Role switch
                {
                    MessageRole.User => "user",
                    MessageRole.Assistant => "assistant",
                    MessageRole.System => "system",
                    _ => "user"
                },
                Content = msg.Content
            });
        }

        var requestBody = new ChatRequest
        {
            Model = ModelId,
            Messages = messages,
            Stream = false
        };

        var httpClient = _httpClientFactory.CreateClient();
        httpClient.DefaultRequestHeaders.Clear();
        httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {sessionToken}");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "SquadFirstApp");
        httpClient.DefaultRequestHeaders.Add("Editor-Version", "SquadFirstApp/1.0");

        var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        _logger.LogDebug("Sending chat completion request with {MessageCount} messages", messages.Count);

        var response = await httpClient.PostAsync(ChatCompletionsUrl, content, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Chat completions API error {StatusCode}: {Body}", response.StatusCode, errorBody);
            throw new HttpRequestException(
                $"GitHub Copilot API error: {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
        }

        var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
        var chatResponse = JsonSerializer.Deserialize<ChatResponse>(responseJson, _jsonOptions);

        var reply = chatResponse?.Choices?[0]?.Message?.Content
            ?? throw new InvalidOperationException("Réponse vide reçue de l'API GitHub Copilot.");

        _logger.LogDebug("Received reply of {Length} characters", reply.Length);
        return reply;
    }

    private async Task<string> GetSessionTokenAsync(CancellationToken cancellationToken)
    {
        // Fast path — token still valid
        if (_sessionToken is not null && DateTime.UtcNow < _sessionTokenExpiry - TimeSpan.FromMinutes(5))
            return _sessionToken;

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            // Double-check after acquiring lock
            if (_sessionToken is not null && DateTime.UtcNow < _sessionTokenExpiry - TimeSpan.FromMinutes(5))
                return _sessionToken;

            _logger.LogInformation("Refreshing GitHub Copilot session token");

            var oauthToken = ReadOAuthToken();
            (_sessionToken, _sessionTokenExpiry) = await ExchangeForSessionTokenAsync(oauthToken, cancellationToken);

            return _sessionToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static string ReadOAuthToken()
    {
        // Priorité 1 : compte gh CLI (GitHub Copilot CLI)
        var token = ReadTokenFromGhCli();
        if (!string.IsNullOrWhiteSpace(token))
            return token;

        // Priorité 2 : extension VS Code / Copilot (hosts.json)
        return ReadTokenFromHostsJson();
    }

    private static string ReadTokenFromGhCli()
    {
        try
        {
            using var process = new System.Diagnostics.Process();
            process.StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "gh",
                Arguments = "auth token",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            process.Start();
            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit(5000);
            return process.ExitCode == 0 ? output : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string ReadTokenFromHostsJson()
    {
        var hostsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "github-copilot",
            "hosts.json");

        if (!File.Exists(hostsPath))
            throw new InvalidOperationException("GitHub Copilot n'est pas configuré sur cet appareil. Connectez-vous via 'gh auth login'.");

        var json = File.ReadAllText(hostsPath);
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("github.com", out var githubEntry) ||
            !githubEntry.TryGetProperty("oauth_token", out var tokenElement))
            throw new InvalidOperationException("GitHub Copilot n'est pas configuré sur cet appareil. Connectez-vous via 'gh auth login'.");

        var token = tokenElement.GetString();
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("GitHub Copilot n'est pas configuré sur cet appareil. Connectez-vous via 'gh auth login'.");

        return token;
    }

    private async Task<(string Token, DateTime Expiry)> ExchangeForSessionTokenAsync(
        string oauthToken, CancellationToken cancellationToken)
    {
        var httpClient = _httpClientFactory.CreateClient();
        httpClient.DefaultRequestHeaders.Clear();
        httpClient.DefaultRequestHeaders.Add("Authorization", $"token {oauthToken}");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "SquadFirstApp");

        var response = await httpClient.PostAsync(CopilotTokenUrl, null, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Token exchange error {StatusCode}: {Body}", response.StatusCode, errorBody);
            throw new HttpRequestException(
                $"Impossible d'obtenir un token GitHub Copilot: {(int)response.StatusCode} {response.ReasonPhrase}",
                null, response.StatusCode);
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(json);

        var token = doc.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("Token manquant dans la réponse GitHub Copilot.");

        DateTime expiry;
        if (doc.RootElement.TryGetProperty("expires_at", out var expiresAtEl))
        {
            expiry = expiresAtEl.TryGetDateTimeOffset(out var dto)
                ? dto.UtcDateTime
                : DateTime.UtcNow.AddMinutes(30);
        }
        else
        {
            expiry = DateTime.UtcNow.AddMinutes(30);
        }

        _logger.LogInformation("Session token acquired, expires at {Expiry:u}", expiry);
        return (token, expiry);
    }

    public void Dispose()
    {
        _tokenLock.Dispose();
    }

    // ── API DTOs ────────────────────────────────────────────────────────────

    private sealed class ChatRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public List<ApiMessage> Messages { get; set; } = [];

        [JsonPropertyName("stream")]
        public bool Stream { get; set; }
    }

    private sealed class ApiMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    private sealed class ChatResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice>? Choices { get; set; }
    }

    private sealed class Choice
    {
        [JsonPropertyName("message")]
        public ApiMessage? Message { get; set; }
    }
}
