using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Jellyfin.Plugin.WizarrReset.Configuration;

namespace Jellyfin.Plugin.WizarrReset.Wizarr;

/// <summary>The outcome of looking a Jellyfin user up in Wizarr.</summary>
public enum LookupStatus
{
    Found,
    NotFound,
    Ambiguous,
    NoEmail,

    /// <summary>Wizarr has this Jellyfin user, but not on the server named in the settings.</summary>
    OtherServer,
}

/// <summary>A Wizarr account of the Jellyfin server, with a usable e-mail address.</summary>
public sealed record WizarrAccount(int Id, string Username, MailAddress Email);

public sealed record WizarrLookup(LookupStatus Status, WizarrAccount? Account = null);

/// <summary>A one-time reset code and when it stops working.</summary>
public sealed record ResetToken(string Code, DateTimeOffset ExpiresAt);

/// <summary>Wizarr answered, but not with what we asked for. The message is safe to show an admin.</summary>
public sealed class WizarrException(string message, Exception? inner = null) : Exception(message, inner);

public interface IWizarrClient
{
    Task<WizarrLookup> FindAccountAsync(PluginConfiguration config, string username, CancellationToken ct);

    Task<ResetToken> CreateResetTokenAsync(PluginConfiguration config, int accountId, CancellationToken ct);

    /// <summary>The names of the Jellyfin servers Wizarr manages, as Wizarr shows them.</summary>
    Task<IReadOnlyList<string>> JellyfinServerNamesAsync(PluginConfiguration config, CancellationToken ct);
}

/// <summary>
/// Talks to the two Wizarr API endpoints this plugin needs. The API key travels only to the configured
/// host: the HTTP handler does not follow redirects (see <see cref="PluginServiceRegistrator"/>).
/// </summary>
internal sealed partial class WizarrClient(HttpClient http) : IWizarrClient
{
    public const string HttpClientName = "WizarrReset.Wizarr";

    private const string JellyfinServerType = "jellyfin";

    // Wizarr's own reset links use 10 upper-case letters and digits; accept a little more, nothing else.
    [GeneratedRegex("^[A-Za-z0-9_-]{6,128}$")]
    private static partial Regex SafeCode();

    public async Task<WizarrLookup> FindAccountAsync(PluginConfiguration config, string username, CancellationToken ct)
    {
        var path = "api/users?username=" + Uri.EscapeDataString(username);
        var list = await SendAsync<UserList>(config, HttpMethod.Get, path, ct).ConfigureAwait(false);

        var jellyfinAccounts = (list.Users ?? [])
            .OfType<UserEntry>()
            .Where(u => string.Equals(u.ServerType, JellyfinServerType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(u.Username, username, StringComparison.Ordinal))
            .ToList();
        var matches = jellyfinAccounts
            .Where(u => string.IsNullOrWhiteSpace(config.WizarrServerName)
                || string.Equals(u.Server, config.WizarrServerName.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();

        return matches.Count switch
        {
            0 when jellyfinAccounts.Count > 0 => new WizarrLookup(LookupStatus.OtherServer),
            0 => new WizarrLookup(LookupStatus.NotFound),
            > 1 => new WizarrLookup(LookupStatus.Ambiguous),
            _ => MailAddress.TryCreate(matches[0].Email, out var email)
                ? new WizarrLookup(LookupStatus.Found, new WizarrAccount(matches[0].Id, username, email))
                : new WizarrLookup(LookupStatus.NoEmail),
        };
    }

    public async Task<ResetToken> CreateResetTokenAsync(PluginConfiguration config, int accountId, CancellationToken ct)
    {
        var path = "api/users/" + accountId.ToString(CultureInfo.InvariantCulture) + "/reset-password";
        var reply = await SendAsync<ResetReply>(config, HttpMethod.Post, path, ct).ConfigureAwait(false);

        if (reply.Code is null || !SafeCode().IsMatch(reply.Code))
        {
            throw new WizarrException("Wizarr's reply had no usable reset code.");
        }

        var expires = DateTimeOffset.TryParse(
            reply.ExpiresAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : DateTimeOffset.UtcNow.AddHours(24);
        return new ResetToken(reply.Code, expires);
    }

    public async Task<IReadOnlyList<string>> JellyfinServerNamesAsync(PluginConfiguration config, CancellationToken ct)
    {
        var list = await SendAsync<ServerList>(config, HttpMethod.Get, "api/servers", ct).ConfigureAwait(false);
        return (list.Servers ?? [])
            .OfType<ServerEntry>()
            .Where(s => string.Equals(s.ServerType, JellyfinServerType, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(s.Name))
            .Select(s => s.Name!)
            .ToList();
    }

    private async Task<T> SendAsync<T>(PluginConfiguration config, HttpMethod method, string path, CancellationToken ct)
        where T : class
    {
        var baseUrl = new Uri(config.WizarrUrl.TrimEnd('/') + "/");
        using var request = new HttpRequestMessage(method, new Uri(baseUrl, path));
        request.Headers.Add("X-API-Key", config.WizarrApiKey);
        request.Headers.Accept.ParseAdd("application/json");
        if (method == HttpMethod.Post)
        {
            request.Content = JsonContent.Create(new { });
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new WizarrException("Wizarr could not be reached. Check the Wizarr URL.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new WizarrException("Wizarr did not answer in time.", ex);
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new WizarrException("Wizarr refused the API key.");
            }

            if ((int)response.StatusCode is >= 300 and < 400)
            {
                throw new WizarrException("Wizarr answered with a redirect. Use the final address as the Wizarr URL.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new WizarrException(string.Create(
                    CultureInfo.InvariantCulture, $"Wizarr answered {(int)response.StatusCode} {response.ReasonPhrase}."));
            }

            if (response.Content.Headers.ContentType?.MediaType != "application/json")
            {
                throw new WizarrException("Wizarr did not answer with JSON. Is the Wizarr URL the API, not a login page?");
            }

            try
            {
                return await response.Content.ReadFromJsonAsync<T>(ct).ConfigureAwait(false)
                    ?? throw new WizarrException("Wizarr sent an empty reply.");
            }
            catch (System.Text.Json.JsonException ex)
            {
                throw new WizarrException("Wizarr sent JSON this plugin does not understand.", ex);
            }
        }
    }

    private sealed class UserList
    {
        [JsonPropertyName("users")]
        public List<UserEntry?>? Users { get; set; }

        [JsonPropertyName("count")]
        public int Count { get; set; }
    }

    private sealed class UserEntry
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("username")]
        public string? Username { get; set; }

        [JsonPropertyName("email")]
        public string? Email { get; set; }

        [JsonPropertyName("server")]
        public string? Server { get; set; }

        [JsonPropertyName("server_type")]
        public string? ServerType { get; set; }
    }

    private sealed class ServerList
    {
        [JsonPropertyName("servers")]
        public List<ServerEntry?>? Servers { get; set; }
    }

    private sealed class ServerEntry
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("server_type")]
        public string? ServerType { get; set; }
    }

    private sealed class ResetReply
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("expires_at")]
        public string? ExpiresAt { get; set; }
    }
}
