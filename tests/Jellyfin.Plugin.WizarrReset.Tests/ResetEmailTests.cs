using Jellyfin.Plugin.WizarrReset.Email;

namespace Jellyfin.Plugin.WizarrReset.Tests;

public class ResetEmailTests
{
    private static readonly Uri Link = new("https://wizarr.example.com/reset/ABC123XYZ0");
    private static readonly DateTimeOffset Expires = new(2026, 12, 25, 18, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Fills_every_placeholder_in_both_bodies()
    {
        var mail = ResetEmail.Compose("Reset for {server}", "Hi {username}\n\n{link}\n\nUntil {expires}", "bob", "Home", Link, Expires);

        Assert.Equal("Reset for Home", mail.Subject);
        Assert.Equal("Hi bob\n\nhttps://wizarr.example.com/reset/ABC123XYZ0\n\nUntil 2026-12-25 18:30 UTC", mail.Text);
        Assert.Contains("<a href=\"https://wizarr.example.com/reset/ABC123XYZ0\">", mail.Html, StringComparison.Ordinal);
        Assert.Contains("<p>Hi bob</p>", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void A_username_cannot_inject_markup_into_the_html()
    {
        var mail = ResetEmail.Compose("s", "Hi {username} {link}", "<img src=x onerror=alert(1)>", "Home", Link, Expires);

        Assert.DoesNotContain("<img", mail.Html, StringComparison.Ordinal);
        Assert.Contains("&lt;img", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void Template_markup_is_encoded_too()
    {
        var mail = ResetEmail.Compose("s", "<b>{link}</b>", "bob", "Home", Link, Expires);

        Assert.Contains("&lt;b&gt;", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void Subject_stays_on_one_line()
    {
        var mail = ResetEmail.Compose("Reset {username}", "{link}", "bob\r\nBcc: victim@example.com", "Home", Link, Expires);

        Assert.DoesNotContain('\n', mail.Subject);
        Assert.DoesNotContain('\r', mail.Subject);
    }

    [Fact]
    public void Missing_server_name_falls_back_to_Jellyfin()
    {
        Assert.Equal("Reset for Jellyfin", ResetEmail.Compose("Reset for {server}", "{link}", "bob", " ", Link, Expires).Subject);
    }
}
