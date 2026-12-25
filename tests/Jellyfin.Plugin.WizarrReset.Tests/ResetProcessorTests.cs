using System.Net.Mail;
using Jellyfin.Plugin.WizarrReset.Configuration;
using Jellyfin.Plugin.WizarrReset.Email;
using Jellyfin.Plugin.WizarrReset.Reset;
using Jellyfin.Plugin.WizarrReset.Wizarr;
using MediaBrowser.Controller;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Jellyfin.Plugin.WizarrReset.Tests;

public class ResetProcessorTests
{
    private readonly PluginConfiguration _config = TestConfig.Valid();
    private readonly IWizarrClient _wizarr = Substitute.For<IWizarrClient>();
    private readonly IMailSender _mail = Substitute.For<IMailSender>();
    private readonly ResetRequest _bob = new(Guid.NewGuid(), "bob");

    public ResetProcessorTests()
    {
        _wizarr.FindAccountAsync(default!, default!, default).ReturnsForAnyArgs(
            new WizarrLookup(LookupStatus.Found, new WizarrAccount(2, "bob", new MailAddress("bob@example.com"))));
        _wizarr.CreateResetTokenAsync(default!, default, default).ReturnsForAnyArgs(
            new ResetToken("ABC123XYZ0", DateTimeOffset.UtcNow.AddHours(24)));
    }

    private ResetProcessor Processor()
    {
        var server = Substitute.For<IServerApplicationHost>();
        server.FriendlyName.Returns("Home");
        return new ResetProcessor(
            new FixedSettings(_config), _wizarr, _mail, new ResetThrottle(new FakeTimeProvider()), server,
            NullLogger<ResetProcessor>.Instance);
    }

    [Fact]
    public async Task Sends_the_public_link_to_the_wizarr_address()
    {
        await Processor().ProcessAsync(_bob, CancellationToken.None);

        await _mail.Received(1).SendAsync(
            _config,
            Arg.Is<MailAddress>(a => a.Address == "bob@example.com"),
            Arg.Is<EmailContent>(c => c.Text.Contains("https://wizarr.example.com/reset/ABC123XYZ0", StringComparison.Ordinal)
                && c.Subject == "Reset your password for Home"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_repeat_within_the_cooldown_touches_neither_wizarr_nor_smtp()
    {
        var processor = Processor();
        await processor.ProcessAsync(_bob, CancellationToken.None);
        await processor.ProcessAsync(_bob, CancellationToken.None);

        await _wizarr.Received(1).FindAccountAsync(Arg.Any<PluginConfiguration>(), "bob", Arg.Any<CancellationToken>());
        await _mail.ReceivedWithAnyArgs(1).SendAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Nothing_happens_without_a_configuration()
    {
        _config.WizarrApiKey = string.Empty;

        await Processor().ProcessAsync(_bob, CancellationToken.None);

        await _wizarr.DidNotReceiveWithAnyArgs().FindAccountAsync(default!, default!, default);
    }

    [Fact]
    public async Task No_token_is_made_for_an_account_without_email()
    {
        _wizarr.FindAccountAsync(default!, default!, default).ReturnsForAnyArgs(new WizarrLookup(LookupStatus.NoEmail));

        await Processor().ProcessAsync(_bob, CancellationToken.None);

        await _wizarr.DidNotReceiveWithAnyArgs().CreateResetTokenAsync(default!, default, default);
        await _mail.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, default!, default);
    }
}
