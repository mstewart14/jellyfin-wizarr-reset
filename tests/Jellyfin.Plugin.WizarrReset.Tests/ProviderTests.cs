using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.WizarrReset.Configuration;
using Jellyfin.Plugin.WizarrReset.Reset;
using MediaBrowser.Model.Users;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.WizarrReset.Tests;

public class ProviderTests
{
    private readonly ResetQueue _queue = new();
    private readonly PluginConfiguration _config = TestConfig.Valid();

    private WizarrPasswordResetProvider Provider() =>
        new(_queue, new FixedSettings(_config), NullLogger<WizarrPasswordResetProvider>.Instance);

    private static User MakeUser(string name, bool admin = false)
    {
        var user = new User(name, "auth", WizarrPasswordResetProvider.ProviderId);
        user.AddDefaultPermissions();
        user.SetPermission(PermissionKind.IsAdministrator, admin);
        return user;
    }

    private async Task<List<ResetRequest>> Queued()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var items = new List<ResetRequest>();
        try
        {
            await foreach (var r in _queue.ReadAllAsync(cts.Token))
            {
                items.Add(r);
            }
        }
        catch (OperationCanceledException)
        {
        }

        return items;
    }

    [Fact]
    public async Task Queues_the_user_and_answers_with_the_configured_text()
    {
        var bob = MakeUser("bob");

        var result = await Provider().StartForgotPasswordProcess(bob, "bob", isInNetwork: false);

        Assert.Equal(ForgotPasswordAction.PinCode, result.Action);
        Assert.Equal(PluginConfiguration.DefaultConfirmationMessage, result.PinFile);
        var queued = Assert.Single(await Queued());
        Assert.Equal(bob.Id, queued.UserId);
        Assert.Equal("bob", queued.Username);
    }

    [Fact]
    public async Task Every_outcome_gives_the_same_answer()
    {
        _config.AllowOutsideNetwork = false;
        var provider = Provider();

        var answers = new[]
        {
            await provider.StartForgotPasswordProcess(MakeUser("bob"), "bob", isInNetwork: true),
            await provider.StartForgotPasswordProcess(MakeUser("bob"), "bob", isInNetwork: false),
            await provider.StartForgotPasswordProcess(MakeUser("root", admin: true), "root", isInNetwork: true),
            await provider.StartForgotPasswordProcess(null, "nobody", isInNetwork: true),
        };

        Assert.All(answers, a => Assert.Equal(answers[0].PinFile, a.PinFile));
        Assert.All(answers, a => Assert.Equal(answers[0].Action, a.Action));
    }

    [Fact]
    public async Task Administrators_and_outside_requests_are_not_queued_when_excluded()
    {
        _config.AllowOutsideNetwork = false;
        var provider = Provider();

        await provider.StartForgotPasswordProcess(MakeUser("root", admin: true), "root", isInNetwork: true);
        await provider.StartForgotPasswordProcess(MakeUser("bob"), "bob", isInNetwork: false);

        Assert.Empty(await Queued());
    }

    [Fact]
    public async Task A_full_queue_still_answers()
    {
        var provider = Provider();
        for (var i = 0; i < ResetQueue.Capacity + 5; i++)
        {
            var result = await provider.StartForgotPasswordProcess(MakeUser("u" + i), "u" + i, isInNetwork: true);
            Assert.Equal(ForgotPasswordAction.PinCode, result.Action);
        }

        Assert.Equal(ResetQueue.Capacity, (await Queued()).Count);
    }

    [Fact]
    public void The_message_cannot_carry_markup()
    {
        Assert.Equal("Check scriptalert(1)/script mail", WizarrPasswordResetProvider.ConfirmationText("Check <script>alert(1)</script> mail"));
        Assert.Equal(PluginConfiguration.DefaultConfirmationMessage, WizarrPasswordResetProvider.ConfirmationText("  "));
    }

    [Fact]
    public async Task No_pin_is_ever_accepted()
    {
        Assert.False((await Provider().RedeemPasswordResetPin("1234")).Success);
    }
}
