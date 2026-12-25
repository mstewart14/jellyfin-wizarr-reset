using System.Net;
using System.Text;
using Jellyfin.Plugin.WizarrReset.Configuration;

namespace Jellyfin.Plugin.WizarrReset.Tests;

internal sealed class FixedSettings(PluginConfiguration config) : IPluginSettings
{
    public PluginConfiguration Current { get; } = config;
}

/// <summary>Answers HTTP requests from a function and records what was asked.</summary>
internal sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(respond(request));
    }
}

internal static class TestConfig
{
    public static PluginConfiguration Valid() => new()
    {
        WizarrUrl = "http://wizarr:5690",
        WizarrApiKey = "secret-key",
        WizarrPublicUrl = "https://wizarr.example.com",
        SmtpHost = "mail.example.com",
        SmtpPort = 587,
        SmtpStartTls = true,
        SmtpUsername = "jellyfin",
        SmtpPassword = "pw",
        FromAddress = "jellyfin@example.com",
    };
}
