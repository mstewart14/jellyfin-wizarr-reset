using Jellyfin.Plugin.WizarrReset.Configuration;

namespace Jellyfin.Plugin.WizarrReset.Tests;

public class ConfigurationValidatorTests
{
    [Fact]
    public void A_complete_configuration_has_no_problems()
    {
        Assert.Empty(ConfigurationValidator.AllProblems(TestConfig.Valid()));
    }

    [Fact]
    public void A_fresh_configuration_is_not_usable()
    {
        Assert.NotEmpty(ConfigurationValidator.WizarrProblems(new PluginConfiguration()));
        Assert.NotEmpty(ConfigurationValidator.EmailProblems(new PluginConfiguration()));
    }

    [Theory]
    [InlineData("wizarr:5690")]
    [InlineData("ftp://wizarr")]
    [InlineData("http://wizarr:5690/?next=evil")]
    [InlineData("http://user:pw@wizarr:5690")]
    public void Wizarr_url_must_be_a_plain_http_address(string url)
    {
        var config = TestConfig.Valid();
        config.WizarrUrl = url;
        Assert.NotEmpty(ConfigurationValidator.WizarrProblems(config));
    }

    [Fact]
    public void Credentials_are_never_sent_without_tls()
    {
        var config = TestConfig.Valid();
        config.SmtpStartTls = false;
        Assert.NotEmpty(ConfigurationValidator.EmailProblems(config));

        config.SmtpUsername = string.Empty;
        Assert.Empty(ConfigurationValidator.EmailProblems(config));
    }

    [Fact]
    public void Implicit_tls_port_is_refused()
    {
        var config = TestConfig.Valid();
        config.SmtpPort = 465;
        Assert.NotEmpty(ConfigurationValidator.EmailProblems(config));
    }

    [Fact]
    public void The_email_must_carry_the_link()
    {
        var config = TestConfig.Valid();
        config.EmailBody = "Hello {username}";
        Assert.NotEmpty(ConfigurationValidator.EmailProblems(config));
    }

    [Fact]
    public void Links_use_the_public_url_when_set()
    {
        var config = TestConfig.Valid();
        Assert.Equal("https://wizarr.example.com/", ConfigurationValidator.PublicBaseUrl(config).AbsoluteUri);
        config.WizarrPublicUrl = string.Empty;
        Assert.Equal("http://wizarr:5690/", ConfigurationValidator.PublicBaseUrl(config).AbsoluteUri);
    }

    [Fact]
    public void A_sub_path_survives()
    {
        var config = TestConfig.Valid();
        config.WizarrPublicUrl = "https://example.com/wizarr";
        Assert.Equal("https://example.com/wizarr/reset/X", new Uri(ConfigurationValidator.PublicBaseUrl(config), "reset/X").AbsoluteUri);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("media.EXAMPLE", null)]
    [InlineData(" Media.example ", null)]
    [InlineData("My Jellyfin", "no Jellyfin server named \"My Jellyfin\". Its Jellyfin servers: \"Media.example\"")]
    public void The_server_name_must_be_wizarrs_name_for_the_server(string configured, string? problem)
    {
        var result = ConfigurationValidator.ServerNameProblem(configured, ["Media.example"]);

        if (problem is null)
        {
            Assert.Null(result);
        }
        else
        {
            Assert.Contains(problem, result, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Two_jellyfin_servers_need_a_name_and_none_is_a_problem()
    {
        Assert.Contains("more than one", ConfigurationValidator.ServerNameProblem("", ["Home", "Cabin"]), StringComparison.Ordinal);
        Assert.Null(ConfigurationValidator.ServerNameProblem("cabin", ["Home", "Cabin"]));
        Assert.Contains("no Jellyfin server", ConfigurationValidator.ServerNameProblem("", []), StringComparison.Ordinal);
    }
}
