using System.Net;
using Jellyfin.Plugin.WizarrReset.Wizarr;

namespace Jellyfin.Plugin.WizarrReset.Tests;

public class WizarrClientTests
{
    private const string Users = """
        {"users":[
          {"id":1,"username":"bob","email":"bob@example.com","server":"Music","server_type":"navidrome"},
          {"id":2,"username":"bob","email":"bob.jf@example.com","server":"Home","server_type":"jellyfin"}
        ],"count":2}
        """;

    private static (WizarrClient Client, StubHandler Handler) Make(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        return (new WizarrClient(new HttpClient(handler)), handler);
    }

    [Fact]
    public async Task Finds_only_the_jellyfin_account_of_that_name()
    {
        var (client, handler) = Make(_ => StubHandler.Json(Users));

        var lookup = await client.FindAccountAsync(TestConfig.Valid(), "bob", CancellationToken.None);

        Assert.Equal(LookupStatus.Found, lookup.Status);
        Assert.Equal(2, lookup.Account!.Id);
        Assert.Equal("bob.jf@example.com", lookup.Account.Email.Address);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("http://wizarr:5690/api/users?username=bob", request.RequestUri!.AbsoluteUri);
        Assert.Equal("secret-key", Assert.Single(request.Headers.GetValues("X-API-Key")));
    }

    [Fact]
    public async Task The_username_is_escaped_in_the_query()
    {
        var (client, handler) = Make(_ => StubHandler.Json("""{"users":[],"count":0}"""));

        await client.FindAccountAsync(TestConfig.Valid(), "a&b=c d", CancellationToken.None);

        Assert.Equal("?username=a%26b%3Dc%20d", handler.Requests[0].RequestUri!.Query);
    }

    [Fact]
    public async Task Two_jellyfin_servers_with_the_same_name_is_ambiguous_until_one_is_chosen()
    {
        const string json = """
            {"users":[
              {"id":2,"username":"bob","email":"a@example.com","server":"Home","server_type":"jellyfin"},
              {"id":3,"username":"bob","email":"b@example.com","server":"Cabin","server_type":"jellyfin"}
            ],"count":2}
            """;
        var (client, _) = Make(_ => StubHandler.Json(json));
        var config = TestConfig.Valid();

        Assert.Equal(LookupStatus.Ambiguous, (await client.FindAccountAsync(config, "bob", CancellationToken.None)).Status);

        config.WizarrServerName = "cabin";
        var lookup = await client.FindAccountAsync(config, "bob", CancellationToken.None);
        Assert.Equal(3, lookup.Account!.Id);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"empty\"")]
    [InlineData("\"not-an-address\"")]
    public async Task An_account_without_a_real_address_gets_nothing(string email)
    {
        var json = $$"""{"users":[{"id":2,"username":"bob","email":{{email}},"server":"Home","server_type":"jellyfin"}],"count":1}""";
        var (client, _) = Make(_ => StubHandler.Json(json));

        Assert.Equal(LookupStatus.NoEmail, (await client.FindAccountAsync(TestConfig.Valid(), "bob", CancellationToken.None)).Status);
    }

    [Fact]
    public async Task A_different_case_is_not_the_same_user()
    {
        var (client, _) = Make(_ => StubHandler.Json(Users));

        Assert.Equal(LookupStatus.NotFound, (await client.FindAccountAsync(TestConfig.Valid(), "Bob", CancellationToken.None)).Status);
    }

    [Fact]
    public async Task A_user_on_another_server_than_the_one_set_is_reported_as_such()
    {
        var (client, _) = Make(_ => StubHandler.Json(Users));
        var config = TestConfig.Valid();
        config.WizarrServerName = "My Jellyfin";

        Assert.Equal(LookupStatus.OtherServer, (await client.FindAccountAsync(config, "bob", CancellationToken.None)).Status);
        Assert.Equal(LookupStatus.NotFound, (await client.FindAccountAsync(config, "alice", CancellationToken.None)).Status);
    }

    [Fact]
    public async Task Lists_only_jellyfin_server_names()
    {
        var (client, handler) = Make(_ => StubHandler.Json("""
            {"servers":[
              {"id":1,"name":"Media.example","server_type":"jellyfin"},
              {"id":2,"name":"Music","server_type":"navidrome"},
              {"id":3,"name":"","server_type":"jellyfin"},
              null
            ],"count":4}
            """));

        var names = await client.JellyfinServerNamesAsync(TestConfig.Valid(), CancellationToken.None);

        Assert.Equal(["Media.example"], names);
        Assert.Equal("http://wizarr:5690/api/servers", handler.Requests[0].RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Creates_a_token_and_reads_its_expiry()
    {
        var (client, handler) = Make(_ => StubHandler.Json(
            """{"message":"ok","code":"ABC123XYZ0","url":"/reset/ABC123XYZ0","expires_at":"2026-12-25T18:30:00+00:00"}"""));

        var token = await client.CreateResetTokenAsync(TestConfig.Valid(), 2, CancellationToken.None);

        Assert.Equal("ABC123XYZ0", token.Code);
        Assert.Equal(new DateTimeOffset(2026, 12, 25, 18, 30, 0, TimeSpan.Zero), token.ExpiresAt);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
        Assert.Equal("http://wizarr:5690/api/users/2/reset-password", handler.Requests[0].RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("""{"code":null}""")]
    [InlineData("""{"code":"../../evil"}""")]
    [InlineData("""{"code":"https://evil.example.com/x"}""")]
    public async Task A_strange_code_is_refused(string json)
    {
        var (client, _) = Make(_ => StubHandler.Json(json));

        await Assert.ThrowsAsync<WizarrException>(() => client.CreateResetTokenAsync(TestConfig.Valid(), 2, CancellationToken.None));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Error_answers_become_wizarr_exceptions(HttpStatusCode status)
    {
        var (client, _) = Make(_ => new HttpResponseMessage(status));

        await Assert.ThrowsAsync<WizarrException>(() => client.FindAccountAsync(TestConfig.Valid(), "bob", CancellationToken.None));
    }

    [Fact]
    public async Task A_login_page_instead_of_json_is_refused()
    {
        var (client, _) = Make(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>login</html>", System.Text.Encoding.UTF8, "text/html"),
        });

        var ex = await Assert.ThrowsAsync<WizarrException>(() => client.JellyfinServerNamesAsync(TestConfig.Valid(), CancellationToken.None));
        Assert.Contains("JSON", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unreachable_wizarr_says_so()
    {
        var (client, _) = Make(_ => throw new HttpRequestException("refused"));

        var ex = await Assert.ThrowsAsync<WizarrException>(() => client.JellyfinServerNamesAsync(TestConfig.Valid(), CancellationToken.None));
        Assert.Contains("reached", ex.Message, StringComparison.Ordinal);
    }
}
