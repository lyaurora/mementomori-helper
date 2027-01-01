using System.Security.Cryptography;
using System.IO.Compression;
using System.Net.Sockets;
using System.Text;
using MementoMori.Ortega.Share.Master;
using System.Net;
using MementoMori.Exceptions;
using MementoMori.Ortega.Share;
using MementoMori.Ortega.Share.Data.ApiInterface;
using MementoMori.Ortega.Share.Data;
using MementoMori.Ortega.Share.Data.ApiInterface.Guild;
using MementoMori.Ortega.Share.Data.ApiInterface.GuildNote;
using MementoMori.Ortega.Share.Data.ApiInterface.UnionMission;
using MementoMori.Ortega.Share.Data.ApiInterface.Auth;
using MementoMori.Ortega.Share.Data.ApiInterface.EventPortal;
using MementoMori.Ortega.Share.Data.ApiInterface.LoginBonus;
using MementoMori.Ortega.Share.Data.ApiInterface.Mission;
using MementoMori.Ortega.Share.Data.ApiInterface.TradeShop;
using MementoMori.Ortega.Share.Data.ApiInterface.WeeklyTopics;
using MementoMori.Ortega.Share.Data.ApiInterface.GuildTower;
using MementoMori.Ortega.Share.Data.ApiInterface.DungeonBattle;
using MementoMori.Ortega.Share.Data.ApiInterface.Battle;
using MementoMori.Ortega.Share.Data.ApiInterface.BookSort;
using MementoMori.Ortega.Share.Data.ApiInterface.EquipmentSynchro;
using MementoMori.Ortega.Share.Data.ApiInterface.Friend;
using MementoMori.Ortega.Share.Data.ApiInterface.LocalRaid;
using MementoMori.Ortega.Share.Data.ApiInterface.TowerBattle;
using MementoMori.Ortega.Share.Data.ApiInterface.User;
using MementoMori.Ortega.Share.Data.Battle;
using MementoMori.Ortega.Share.Data.Battle.Result;
using MementoMori.Ortega.Share.Data.Chat;
using MementoMori.Ortega.Share.Data.Character;
using MementoMori.Ortega.Share.Data.DtoInfo;
using MementoMori.Ortega.Share.Data.DungeonBattle;
using MementoMori.Ortega.Share.Data.EmberCollection;
using MementoMori.Ortega.Share.Data.EventPortal;
using MementoMori.Ortega.Share.Data.Gacha;
using MementoMori.Ortega.Share.Data.Item;
using MementoMori.Ortega.Share.Data.LocalRaid;
using MementoMori.Ortega.Share.Data.MyPage;
using MementoMori.Ortega.Share.Data.PopularityVote;
using MementoMori.Ortega.Share.Data.Present;
using MementoMori.Ortega.Share.Data.Shop;
using MementoMori.Ortega.Share.Data.TradeShop;
using CharacterApi = MementoMori.Ortega.Share.Data.ApiInterface.Character;
using EmberCollectionApi = MementoMori.Ortega.Share.Data.ApiInterface.EmberCollection;
using EquipmentApi = MementoMori.Ortega.Share.Data.ApiInterface.Equipment;
using GachaApi = MementoMori.Ortega.Share.Data.ApiInterface.Gacha;
using PopularityVoteApi = MementoMori.Ortega.Share.Data.ApiInterface.PopularityVote;
using MementoMori.WebUI.Services;
using System.Globalization;
using System.Text.Json;
using MementoMori.Ortega.Share.Enums;
using MementoMori.Ortega.Share.Enums.Battle.Skill;
using MementoMori.Ortega.Share.Master.Data;
using MementoMori.Ortega.Share.Master.Table;
using MementoMori.Ortega.Custom;
using MementoMori.Ortega.Common.Utils;
using MementoMori.Ortega.Share.Extensions;
using MessagePack;
using System.Collections.Concurrent;
using System.Reflection;
using MementoMori;
using MementoMori.Chat;
using Grpc.Net.Client;
using MementoMori.Ortega.Network.MagicOnion.Client;
using MementoMori.Ortega.Network.MagicOnion.Interface;
using MementoMori.Ortega.Share.Data.ApiInterface.Chat;
using BountyQuest = MementoMori.Ortega.Share.Data.ApiInterface.BountyQuest;
using ItemApi = MementoMori.Ortega.Share.Data.ApiInterface.Item;
using PresentApi = MementoMori.Ortega.Share.Data.ApiInterface.Present;
using MementoMori.MagicOnion;
using MementoMori.Ortega.Share.MagicOnionShare.Interfaces.Receiver;
using MementoMori.Ortega.Share.MagicOnionShare.Interfaces.Sender;
using MementoMori.Ortega.Share.MagicOnionShare.Request;
using MementoMori.Ortega.Share.MagicOnionShare.Response;
using MementoMori.BlazorShared.Models;
using MementoMori.BlazorShared.UI;
using MementoMori.Funcs;
using MementoMori.Jobs;
using MementoMori.Option;
using MementoMori.Ortega.Share.Data.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using ReactiveUI;
using MudBlazor.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Newtonsoft.Json.Linq;
using Quartz;
using Quartz.Impl;
using System.Diagnostics;

if (args is ["--benchmark-master", var masterDirectory])
{
    BenchmarkMaster(new EquipmentTable(), masterDirectory);
    BenchmarkMaster(new ItemTable(), masterDirectory);
    BenchmarkMaster(new CharacterTable(), masterDirectory);
    return;
}

if (args is ["--verify-master", var verifyMasterDir])
{
    VerifyLiveMasterDirectory(verifyMasterDir);
    return;
}

var checks = new (string Name, Func<Task> Run)[]
{
    ("account switching during initialization", CheckAccountSwitch),
    ("UI recovers from item errors, missing logs, free shop items and failed draw details", CheckUiRecovery),
    ("logout invalidates queued jobs and waits for active work", CheckLogout),
    ("configuration permissions and contents", CheckPermissions),
    ("login preferences, retry backoff and deletion", CheckAccountLifecycle),
    ("device id is stored per account and survives restarts", CheckDeviceId),
    ("HTTP cancellation and bounded version negotiation", CheckTransport),
    ("account HTTP transport preserves gzip, token isolation and cancellation", CheckAccountHttpHandler),
    ("asset catalog prefers the fixed URL and falls back for absent or blank formats", CheckAssetCatalogFallback),
    ("manual quick-action batch stops after cancellation", CheckBatchCancellation),
    ("fountain reward fallback, fresh refresh data and cancellation", CheckBountyQuest),
    ("presents make room for waiting tickets and name what stays stuck", CheckPresents),
    ("temple matching times out without treating attempts as exhausted", CheckLocalRaidTimeout),
    ("temple retries stop after connection cancellation or joining a room", CheckLocalRaidRetries),
    ("temple scoring uses open quests and unclaimed first-clear rewards", CheckLocalRaidRewardWeights),
    ("chat routing, history, reactions, delivery confirmation and cancellation", CheckChat),
    ("4.22/5.0 wire data, incremental sync and master rollback", CheckProtocol),
    ("master ID index preserves order and survives reload failure", CheckMasterIndex),
    ("master download publishes valid files, skips corrupt ones, and rejects unusable data", CheckMasterDownload),
    ("5.2.0 protocol, EventPortal login bonuses/missions, game-day reset and ranking formatting", Check520ProtocolAndEventPortal),
    ("multi-account AppVersion propagation, handler safety and single-pass AutoLogin", CheckMultiAccountVersionAndAutoLogin),
    ("shop multi-rule matching, free claims with empty rules and dialog rule dedup", CheckShopRulesAndDedup),
    ("guild tower breaks unwinnable loop and refreshes reinforcement level requirements", CheckGuildTowerSafety),
    ("dungeon error propagation, path choice, read-only grids and incomplete-state guards", CheckDungeonBattleFixes),
    ("local raid immutability/0-count guard and bounty 2x LimitedEvent/solo remake check", CheckLocalRaidAndBounty2x),
    ("growth history snapshot retention, post-merge snapshots, cache and AssetCache error safety", CheckGrowthHistoryAndAssetCache),
    ("core sync merges, DisableAll deregistration, BattleLog/Bounty formatting, language persistence and stuck-present dedup", CheckCoreAndUiFixes),
    ("upstream ports: tower remaining sweeps, optional WeeklyTopics, text fallback, freebies/toggles, LocalRaid options and BattleLog summary", CheckUpstreamPortedFixes),
    ("guild overview, player profile/friend/block APIs, BookSort automation, PathBase and platform theme sync", CheckGuildProfileBookSortAndPathBase),
    ("5.3.0 web-store dialog protocol", Check530Protocol),
    ("5.4.1 Star element, EmberCollection, GachaRecycle, ShardReversion and FunctionTicket protocol", Check541Protocol),
    ("5.5.0 character profiles, protocol values and missing equipment/sphere masters", Check550ProtocolAndEquipment),
    ("rank-up protects boss and idle teams alongside locked and level-linked characters", CheckRankUpTeams),
    ("execution log clear action", CheckExecutionLogClear),
    ("home stale refresh, single-flight dedup and logout timestamp reset", CheckHomeStaleRefresh),
    ("zero-account AccountManagement empty state, PlatformThemeSync UI ready and startup localization", CheckStartupAndAccountEmptyState),
    ("battle power includes exact link sublevels, rank bonuses, ember rewards and equipment", CheckBattleParameters),
    ("deck power respects deck numbers, unique slots, element bonuses and locked equipment", CheckDeckPower),
    ("arena filters use each offensive team and its locked equipment, and dungeon formation fills unique live slots", CheckCombatTeams),
    ("character and equipment views format percentages and tolerate incomplete masters", CheckBattleViews)
};
var runDir = Directory.CreateTempSubdirectory("mementomori-checks-");
var originalCwd = Directory.GetCurrentDirectory();
Directory.SetCurrentDirectory(runDir.FullName);
try
{
    foreach (var (name, run) in checks)
    {
        try
        {
            await run().WaitAsync(TimeSpan.FromSeconds(10));
            Console.WriteLine($"PASS: {name}");
        }
        catch (Exception e)
        {
            Environment.ExitCode = 1;
            Console.Error.WriteLine($"FAIL: {name}: {e}");
        }
    }
}
finally
{
    Directory.SetCurrentDirectory(originalCwd);
    try { runDir.Delete(true); } catch { }
}

static async Task CheckUiRecovery()
{
    // Exercise the item-action boundary without a renderer; direct parameter setup is intentional.
#pragma warning disable BL0005
    var dialog = new MementoMori.BlazorShared.Components.UseItemDialog { Count = 2 };
    var use = dialog.GetType().GetMethod("UseItem", BindingFlags.Instance | BindingFlags.NonPublic)!;
    dialog.UseItemFunc = _ => throw new InvalidOperationException("offline rejection");
    await (Task)use.Invoke(dialog, null)!;
    Require(!(bool)Field(dialog, "_processing").GetValue(dialog)!, "Failed item action stays busy");
    Require(!(bool)Field(dialog, "_buyed").GetValue(dialog)!, "Failed item action is marked successful");
    Require((string)Field(dialog, "message").GetValue(dialog)! == "offline rejection", "Item error is not shown");
    var calls = 0;
    dialog.UseItemFunc = _ => { calls++; return Task.FromResult<IList<MementoMori.Ortega.Share.Data.Item.IUserItem>>([]); };
#pragma warning restore BL0005
    foreach (var invalidCount in new long[] { 0, 3 })
    {
        Field(dialog, "_useCount").SetValue(dialog, invalidCount);
        await (Task)use.Invoke(dialog, null)!;
        Require(calls == 0, "An out-of-range item count reached the game action");
    }
    Field(dialog, "_useCount").SetValue(dialog, 1L);
    await (Task)use.Invoke(dialog, null)!;
    await (Task)use.Invoke(dialog, null)!;
    Require(calls == 1 && (bool)Field(dialog, "_buyed").GetValue(dialog)!, "Item retry or duplicate-submit guard failed");

    var logs = new MementoMori.BlazorShared.Pages.BattleLog();
    var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    logs.GetType().GetProperty("GameConfig", flags)!.SetValue(logs,
        new Writable<GameConfig>(new() { BattleLogDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")) }));
    logs.GetType().GetProperty("selectedBattleLogType", flags)!.SetValue(logs,
        MementoMori.BlazorShared.Pages.BattleLog.BattleLogType.TowerInfinite);
    Require(logs.GetType().GetProperty("SelectedBattleResult", flags)!.GetValue(logs) == null, "Missing log directory retains a selected log");
    var parseLog = logs.GetType().GetMethod("GetLogDetails", flags)!;
    var suffix = Guid.NewGuid().ToString("N");
    var label = ((string Name, string Result, DateTimeOffset Time))parseLog.Invoke(logs, [$"tower-Infinite-enemy-with-hyphens-win-1700000000000-{suffix}.json"])!;
    Require(label.Name == "enemy-with-hyphens" && label.Result == "win" && label.Time.ToUnixTimeMilliseconds() == 1700000000000, "Battle-log label loses the enemy name or timestamp");
    Require(parseLog.Invoke(logs, [$"tower-Infinite-name-lose-0-{suffix}.JSON"]) != null, "Battle-log extension matching is case sensitive");
    foreach (var name in new[] { "tower-Infinite-short.json", $"tower-Infinite-name-draw-0-{suffix}.json", $"tower-Infinite-name-win-invalid-{suffix}.json", $"tower-Infinite-name-win-253402300800000-{suffix}.json", "tower-Infinite-name-win-0-invalid.json", $"main-name-win-0-{suffix}.json" })
        Require(parseLog.Invoke(logs, [name]) == null, "Unfamiliar battle-log names do not fall back to the filename");

    using var shop = new MementoMori.BlazorShared.Pages.Shop();
    var tab = Newtonsoft.Json.JsonConvert.DeserializeObject<TradeShopTabMB>("{}")!;
    var item = new MementoMori.Ortega.Share.Data.TradeShop.TradeShopItem
        { GiveItem = new() { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 1 } };
    shop.GetType().GetMethod("ShowAutoBuyDialog", flags)!.Invoke(shop, [tab, item]);
    Require(Field(shop, "_selectedConsumeItem").GetValue(shop) == null
        && (long)Field(shop, "_selectedConsumeCount").GetValue(shop)! == 0,
        "Free shop item creates a paid consumption rule");
    Require(ReferenceEquals(Field(shop, "_selectedAutoBuyItem").GetValue(shop), item.GiveItem), "Free shop item selection was lost");
    var maxBuy = shop.GetType().GetMethod("GetBuyMaxCount", flags)!;
    item.LimitTradeCount = 5;
    item.TradeCount = 2;
    Require((long)maxBuy.Invoke(shop, [item])! == 3, "Free shop item has no purchasable quantity");
    item.LimitTradeCount = 0;
    Require((long)maxBuy.Invoke(shop, [item])! == int.MaxValue, "Unlimited free shop item is disabled");
    item.LimitTradeCount = 1;
    Require((long)maxBuy.Invoke(shop, [item])! == 0, "Sold-out shop item has a negative quantity");

    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "5.0.0" });
    var config = new Writable<GameConfig>(new());
    var accountManager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    using var accountSettings = new MementoMori.BlazorShared.Components.Settings.AccountManagement { AccountManager = accountManager };
    accountSettings.GetType().GetProperty("authOption", flags)!.SetValue(accountSettings, auth);
    var showAccountSetting = accountSettings.GetType().GetMethod("ShowAccountSetting", flags)!;
    var staleAccount = new AccountInfo { UserId = 42 };
    auth.Value.Accounts.Add(staleAccount);
    Field(accountSettings, "_accounts").SetValue(accountSettings, auth.Value.Accounts.ToList());
    auth.Value.Accounts.Clear(); // The account was deleted after its settings button was rendered.
    showAccountSetting.Invoke(accountSettings, [staleAccount.UserId]);
    Require(((List<AccountInfo>)Field(accountSettings, "_accounts").GetValue(accountSettings)!).Count == 0
        && !(bool)Field(accountSettings, "_settingAccountDialog").GetValue(accountSettings)!,
        "Editing a deleted account did not refresh the stale list or opened an invalid dialog");
    auth.Value.Accounts.Add(staleAccount);
    showAccountSetting.Invoke(accountSettings, [staleAccount.UserId]);
    Require((bool)Field(accountSettings, "_settingAccountDialog").GetValue(accountSettings)!
        && (string)Field(accountSettings, "_settingAccountName").GetValue(accountSettings)! == string.Empty
        && (string)Field(accountSettings, "_settingAccountClientKey").GetValue(accountSettings)! == string.Empty,
        "Missing optional account fields did not open as empty settings values");
    auth.Value.Accounts.Clear();

    using var network = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    Field(network, "_apiHost").SetValue(network, new Uri("https://offline.invalid/api/"));
    using var funcs = Construct<MementoMoriFuncs>(auth, config, NullLogger<MementoMoriFuncs>.Instance);
    funcs.NetworkManager = network;
    using var gacha = new MementoMori.BlazorShared.Pages.Gacha();
    Field(gacha, "Funcs").SetValue(gacha, funcs);
    var show = gacha.GetType().GetMethod("ShowDetail", flags)!;
    var gachaCase = new MementoMori.Ortega.Share.Data.Gacha.GachaCaseInfo
        { GachaButtonInfoList = [new() { GachaButtonId = 1 }] };
    ReplaceClient(network, "_httpClient", new HttpClient(new Handler((_, _) => throw new InvalidOperationException("offline details failure"))));
    await (Task)show.Invoke(gacha, [gachaCase])!;
    Require((string)Field(gacha, "alertMessage").GetValue(gacha)! == "offline details failure", "Failed draw details do not report a recoverable error");
    Field(gacha, "alertMessage").SetValue(gacha, string.Empty);
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var cancelled = false;
    ReplaceClient(network, "_httpClient", new HttpClient(new Handler(async (_, token) =>
    {
        started.TrySetResult();
        try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
        finally { cancelled = token.IsCancellationRequested; }
        return new HttpResponseMessage(HttpStatusCode.OK);
    })));
    var pending = (Task)show.Invoke(gacha, [gachaCase])!;
    await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
    gacha.Dispose();
    await pending.WaitAsync(TimeSpan.FromSeconds(2));
    Require(cancelled && (string)Field(gacha, "alertMessage").GetValue(gacha)! == string.Empty, "Leaving draw details retains a request or a stale error");
}

static async Task CheckAccountSwitch()
{
    var auth = new Writable<AuthOption>(new() { Accounts = [new AccountInfo { UserId = 1 }, new AccountInfo { UserId = 2 }] });
    var manager = Construct<AccountManager>(auth, new Writable<GameConfig>(new()), NullLogger<AccountManager>.Instance);
    using var selection = new AccountSelection(manager);
    using var otherSelection = new AccountSelection(manager);
    selection.CurrentUserId = 2;
    Require(otherSelection.CurrentUserId == 1, "Account selection leaks across browser sessions");
    selection.ChatChannels[1] = ChatType.Guild;
    selection.ChatAppearance = (17, 53);
    Require(otherSelection.ChatChannels.Count == 0 && otherSelection.ChatAppearance == null, "Chat preferences leak across browser sessions");
    var accounts = (ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!;
    accounts[1] = new Account {AccountInfo = new AccountInfo {UserId = 1}};
    accounts[2] = new Account {AccountInfo = new AccountInfo {UserId = 2}};
    using var services = new ServiceCollection().BuildServiceProvider();
    using var renderer = new CheckRenderer(services);

    foreach (var switchDuringLoad in new[] {true, false})
    {
        selection.CurrentUserId = 1;
        using var component = new AccountProbe {AccountManager = manager, AccountSelection = selection, Logger = NullLogger<AccountComponent>.Instance};
        await renderer.Dispatcher.InvokeAsync(() => renderer.Attach(component));
        var initializing = renderer.Dispatcher.InvokeAsync(component.Initialize);
        await component.Started.Task;
        var readToken = component.NewReadToken();
        if (switchDuringLoad) selection.CurrentUserId = 2;
        component.Release.SetResult();
        await initializing;
        if (switchDuringLoad) await component.Switched.Task.WaitAsync(TimeSpan.FromSeconds(2));
        else await Task.Delay(250);
        Require(component.BoundUserId == selection.CurrentUserId, "Component is bound to the previous account");
        Require(component.Changes == (switchDuringLoad ? 2 : 1), "Initialization repeats an unchanged account");
        Require(readToken.IsCancellationRequested == switchDuringLoad, "Account switch did not cancel its previous reads");
        component.Dispose();
        Require(readToken.IsCancellationRequested && component.NewReadToken().IsCancellationRequested, "Disposed page permits pending or new reads");
        var changes = component.Changes;
        selection.CurrentUserId = switchDuringLoad ? 1 : 2;
        await Task.Delay(250);
        Require(component.Changes == changes, "Disposed component still receives account changes");
    }

    selection.CurrentUserId = 1;
    using var disposed = new AccountProbe {AccountManager = manager, AccountSelection = selection, Logger = NullLogger<AccountComponent>.Instance};
    await renderer.Dispatcher.InvokeAsync(() => renderer.Attach(disposed));
    var pending = renderer.Dispatcher.InvokeAsync(disposed.Initialize);
    await disposed.Started.Task;
    disposed.Dispose();
    selection.CurrentUserId = 2;
    disposed.Release.SetResult();
    await pending;
    await Task.Delay(250);
    Require(disposed.Changes == 1, "Initialization subscribed after disposal");
}

static async Task CheckLogout()
{
    var auth = new Writable<AuthOption>(new());
    var config = new Writable<GameConfig>(new());
    var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    var factory = new StdSchedulerFactory();
    var scheduler = await factory.GetScheduler();
    var register = Construct<TimeZoneAwareJobRegister>(manager, config, factory, NullLogger<TimeZoneAwareJobRegister>.Instance);
    using var funcs = Construct<MementoMoriFuncs>(manager, auth, config, register, NullLogger<MementoMoriFuncs>.Instance);
    funcs.UserId = 1;
    funcs.LoginOk = true;
    Field(funcs, "_lastPlayerDataInfo").SetValue(funcs, new PlayerDataInfo {WorldId = 1001});
    var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var activeToken = CancellationToken.None;
    var job = JobBuilder.Create<DailyJob>().WithIdentity($"1-{typeof(DailyJob).FullName}").StoreDurably().Build();
    try
    {
        var active = funcs.ExecuteQuickAction(async (_, token) =>
        {
            activeToken = token;
            await release.Task;
            // Simulate a login already registering jobs when logout is requested.
            funcs.LoginOk = true;
            await scheduler.AddJob(job, true);
        });
        var ran = false;
        var queued = funcs.ExecuteScheduledJob(() => { ran = true; return Task.CompletedTask; }, CancellationToken.None);
        Require(!queued.IsCompleted, "Scheduled job did not wait for the active action");
        var logout = funcs.Logout();
        var cancelled = activeToken.IsCancellationRequested;
        var waited = !logout.IsCompleted;
        release.TrySetResult();
        await Task.WhenAll(active, queued, logout);
        Require(auth.Updates == 0 && !ran, "A queued job attempted login after logout");
        Require(cancelled && waited, "Logout did not cancel and wait for the active action");
        Require(!funcs.LoginOk && !await scheduler.CheckExists(job.Key), "Active login revived the logged-out account");
        await funcs.ExecuteScheduledJob(() => Task.CompletedTask, CancellationToken.None);
        Require(auth.Updates == 0, "A new job attempted login while logged out");

        // Fail before any network access; an explicit login must still be allowed.
        auth.RejectUpdates = true;
        await funcs.Login(new PlayerDataInfo {WorldId = 1001}, true);
        Require(auth.Updates == 1, "Explicit login was blocked after logout");

        using var retry = Construct<MementoMoriFuncs>(manager, auth, config, register, NullLogger<MementoMoriFuncs>.Instance);
        Field(retry, "_lastPlayerDataInfo").SetValue(retry, new PlayerDataInfo {WorldId = 1001});
        await retry.ExecuteScheduledJob(() => Task.CompletedTask, CancellationToken.None);
        await retry.ExecuteScheduledJob(() => Task.CompletedTask, CancellationToken.None);
        Require(retry.MesssageList.Count == 2 && auth.Updates == 1, "Scheduled retries stopped or rewrote login preferences");

        var nestedRan = false;
        await retry.ExecuteQuickAction(async (_, _) =>
        {
            retry.CancelQuickAction();
            try
            {
                await retry.ExecuteQuickAction((_, _) => { nestedRan = true; return Task.CompletedTask; });
            }
            catch (OperationCanceledException) { }
        });
        Require(!nestedRan, "A cancelled operation started another nested action");
    }
    finally
    {
        release.TrySetResult();
        await scheduler.Shutdown();
    }
}

static Task CheckPermissions()
{
    var directory = Directory.CreateTempSubdirectory("mementomori-regression-");
    try
    {
        using var provider = new PhysicalFileProvider(directory.FullName);
        using var configuration = new ConfigurationRoot([]);
        var path = Path.Combine(directory.FullName, "settings.json");
        var options = new WritableOptions<AuthOption>(provider, new Monitor<AuthOption>(new()), configuration, "AuthOption", "settings.json");
        foreach (var mode in new[] {0x180, 0x1A0, 0x1B0}) // 0600, 0640, 0660
        {
            File.WriteAllText(path, """{"AuthOption":{"AppVersion":"old"},"Other":{"keep":true}}""");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, (UnixFileMode)mode);
            options.Update(value => value.AppVersion = "updated");
            if (!OperatingSystem.IsWindows()) Require(File.GetUnixFileMode(path) == (UnixFileMode)mode, "Saving changed the file permissions");
            var json = JObject.Parse(File.ReadAllText(path));
            Require((string?)json["AuthOption"]?["AppVersion"] == "updated" && (bool?)json["Other"]?["keep"] == true,
                "Saving lost configuration data");
        }
        File.Delete(path);
        options.Update(value => value.AppVersion = "new");
        if (!OperatingSystem.IsWindows())
            Require(File.GetUnixFileMode(path) == (UnixFileMode.UserRead | UnixFileMode.UserWrite), "New configuration is not private");
        Require(!Directory.EnumerateFiles(directory.FullName, "*.tmp").Any(), "Temporary configuration files were left behind");
    }
    finally
    {
        directory.Delete(true);
    }
    return Task.CompletedTask;
}

static async Task CheckAccountLifecycle()
{
    var auth = new Writable<AuthOption>(new() { Accounts = [new AccountInfo { UserId = 1, AutoLogin = true, AutoLoginWorldId = 1001 }] });
    var config = new Writable<GameConfig>(new());
    var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    var factory = new StdSchedulerFactory();
    var scheduler = await factory.GetScheduler();
    var register = Construct<TimeZoneAwareJobRegister>(manager, config, factory, NullLogger<TimeZoneAwareJobRegister>.Instance);
    using var funcs = Construct<MementoMoriFuncs>(manager, auth, config, register, NullLogger<MementoMoriFuncs>.Instance);
    funcs.UserId = 1;
    Field(funcs, "_lastPlayerDataInfo").SetValue(funcs, new PlayerDataInfo { WorldId = 1001 });
    var accounts = (ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!;
    accounts[1] = new Account { AccountInfo = auth.Value.Accounts[0], Funcs = funcs };
    var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    try
    {
        // No network manager is supplied: login fails before any request leaves the process.
        await funcs.ExecuteScheduledJob(() => throw new Exception("Must not run after failed login"), default, jobName: "daily");
        Require(auth.Updates == 0 && auth.Value.Accounts[0].AutoLoginWorldId == 1001, "A scheduled login changed the selected world");
        Require(funcs.JobRuns["daily"] is { Error: not null, FinishedAt: not null }, "Failed login was reported as a successful job");
        await funcs.AutoLogin();
        var messages = funcs.MesssageList.Count;
        Require(funcs.NextAutoLoginAttempt > DateTimeOffset.UtcNow && funcs.LastLoginError != null, "Failed startup login has no retry state");
        await funcs.AutoLogin();
        Require(funcs.MesssageList.Count == messages, "Automatic login ignores backoff");
        await funcs.AutoLogin(true);
        Require(funcs.MesssageList.Count > messages, "Manual login is blocked by automatic retry backoff");
        await funcs.Login(new PlayerDataInfo { WorldId = 1001 }, false);
        Require(auth.Value.Accounts[0].AutoLoginWorldId == 0, "An explicit preference change was ignored");

        var activeToken = CancellationToken.None;
        var active = funcs.ExecuteQuickAction(async (_, token) => { activeToken = token; await release.Task; });
        var deleting = manager.RemoveAccount(1);
        Require(activeToken.IsCancellationRequested && !deleting.IsCompleted, "Deleting an account did not cancel and wait for its work");
        release.TrySetResult();
        await Task.WhenAll(active, deleting);
        Require(!manager.Contains(1) && auth.Value.Accounts.Count == 0, "Deleted account remains registered");
        var ran = false;
        await funcs.ExecuteScheduledJob(() => { ran = true; return Task.CompletedTask; }, default);
        Require(!ran, "A deleted account ran another scheduled action");
    }
    finally { release.TrySetResult(); await scheduler.Shutdown(); }
}

static Task CheckDeviceId()
{
    var auth = new Writable<AuthOption>(new() { Accounts = [new AccountInfo { UserId = 1 }, new AccountInfo { UserId = 2 }] });
    var config = new Writable<GameConfig>(new());
    AccountManager manager = null!;
    // the container disposes the transient managers it creates
    using var services = new ServiceCollection().AddLogging()
        .AddSingleton<IWritableOptions<AuthOption>>(auth).AddSingleton<IWritableOptions<GameConfig>>(config)
        .AddTransient<MementoNetworkManager>()
        .AddTransient(_ => Construct<MementoMoriFuncs>(manager, auth, config, NullLogger<MementoMoriFuncs>.Instance))
        .BuildServiceProvider();
    string Uuid(long userId) => manager.Get(userId).NetworkManager.MoriHttpClientHandler.OrtegaUuid;
    manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance, services);
    var first = Uuid(1);
    Require(!string.IsNullOrEmpty(first) && first != Uuid(2), "Accounts share one device id");
    Require(auth.Value.Accounts.All(a => a.OrtegaUuid == Uuid(a.UserId)) && auth.Updates == 2, "Device ids are not saved once per account");
    manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance, services);
    Require(Uuid(1) == first, "Device id changes after a restart");
    manager.UpdateAccountInfo(1);
    Require(auth.Updates == 2, "A saved device id is written again");
    // the add-account dialog fetches the client key before the account is saved
    var signedIn = Uuid(3);
    manager.AddAccountInfo(3, "key", "added", false);
    Require(manager.GetAccountInfo(3) is { } addedAccount && addedAccount.OrtegaUuid == signedIn, "An added account loses the device id it signed in with");
    auth.Value.Accounts.Add(new AccountInfo { UserId = 4 });
    auth.RejectUpdates = true;
    Require(!string.IsNullOrEmpty(Uuid(4)), "An unwritable config blocks the account");
    return Task.CompletedTask;
}

static async Task CheckTransport()
{
    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "4.19.2" });
    var config = new Writable<GameConfig>(new());
    using var network = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    using var funcs = Construct<MementoMoriFuncs>(auth, config, NullLogger<MementoMoriFuncs>.Instance);
    funcs.NetworkManager = network;
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var calls = 0;
    var cancelled = false;
    ReplaceClient(network, "_httpClient", new HttpClient(new Handler(async (_, token) =>
    {
        calls++;
        started.TrySetResult();
        try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
        finally { cancelled = token.IsCancellationRequested; }
        return new HttpResponseMessage(HttpStatusCode.OK);
    })));
    var active = funcs.ExecuteQuickAction(async (_, _) => await funcs.GetResponse<GetDataUriRequest, GetDataUriResponse>(new()));
    try
    {
        await started.Task;
        using var waitingCancellation = new CancellationTokenSource();
        var waiting = network.GetResponse<GetDataUriRequest, GetDataUriResponse>(new(), cancellationToken: waitingCancellation.Token);
        waitingCancellation.Cancel();
        await Throws<OperationCanceledException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(1)));
        Require(calls == 1, "Cancelled queued HTTP request reached the server");
        funcs.CancelQuickAction();
        await active.WaitAsync(TimeSpan.FromSeconds(1));
        Require(cancelled, "The stop action did not cancel the active HTTP request");
    }
    finally { funcs.CancelQuickAction(); await active; }

    calls = 0;
    var versionRequests = 0;
    ReplaceClient(network, "_httpClient", new HttpClient(new Handler((_, _) =>
    {
        calls++;
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(MessagePackSerializer.Serialize(new ApiErrorResponse { ErrorCode = ErrorCode.CommonRequireClientUpdate }))
        };
        response.Headers.Add("ortegastatuscode", "1");
        return Task.FromResult(response);
    })));
    ReplaceClient(network, "_unityHttpClient", new HttpClient(new Handler((_, _) =>
    {
        versionRequests++;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("var downloadApk = '/apps/mementomori_4.22.0.apk';") });
    })));
    await Throws<ApiErrorException>(() => network.GetResponse<GetDataUriRequest, GetDataUriResponse>(new()).WaitAsync(TimeSpan.FromSeconds(2)));
    Require(calls == 2 && versionRequests == 1 && auth.Value.AppVersion == "4.22.0", "Version negotiation retries indefinitely or fails to update the version");

    ReplaceClient(network, "_httpClient", new HttpClient(new Handler((_, _) =>
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(MessagePackSerializer.Serialize(new ApiErrorResponse { ErrorCode = ErrorCode.FriendAlreadyMaxReceived }))
        };
        response.Headers.Add("ortegastatuscode", "1");
        return Task.FromResult(response);
    })));
    funcs.MesssageList.Clear();
    await funcs.ExecuteQuickAction(async (_, _) => await funcs.GetResponse<GetDataUriRequest, GetDataUriResponse>(new()));
    Require(funcs.MesssageList is [{ IsError: true } entry] && entry.Message.StartsWith("/api/auth/getDataUri: "),
        "An unhandled API error is not logged exactly once as an error with its path");
}

static async Task CheckAccountHttpHandler()
{
    using var first = new MeMoriHttpClientHandler { AppVersion = "5.5.0", OrtegaUuid = "account-one" };
    using var second = new MeMoriHttpClientHandler { AppVersion = "5.5.0", OrtegaUuid = "account-two" };
    Require(first.InnerHandler is SocketsHttpHandler { SslOptions.AllowTlsResume: false }
        && second.InnerHandler is SocketsHttpHandler { SslOptions.AllowTlsResume: false }
        && !ReferenceEquals(first.InnerHandler, second.InnerHandler),
        "Account transports allow TLS session resumption or share a handler");
    ((SocketsHttpHandler)first.InnerHandler!).UseProxy = false;
    ((SocketsHttpHandler)second.InnerHandler!).UseProxy = false;
    using var firstClient = new HttpClient(first) { Timeout = TimeSpan.FromSeconds(3) };
    using var secondClient = new HttpClient(second) { Timeout = TimeSpan.FromSeconds(3) };
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var uri = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/");
    using var serverCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    var requests = new List<Dictionary<string, string>>();
    using var compressed = new MemoryStream();
    using (var gzip = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        gzip.Write(Encoding.UTF8.GetBytes("decoded game response"));
    var payload = compressed.ToArray();
    var server = Serve();
    try
    {
        foreach (var client in new[] { firstClient, secondClient, firstClient })
            Require(await client.GetStringAsync(uri) == "decoded game response", "Game HTTP transport stopped decompressing gzip");
        await server;
        Require(requests.Select(r => r["ortegauuid"]).SequenceEqual(["account-one", "account-two", "account-one"])
            && requests.All(r => r["ortegaappversion"] == "5.5.0" && r["ortegadevicetype"] == "2"
                && r["accept-encoding"].Split(",", StringSplitOptions.TrimEntries).Count(v => v == "gzip") == 1),
            "Transport changed per-account identity or duplicated gzip headers");
        Require(string.IsNullOrEmpty(requests[0].GetValueOrDefault("ortegaaccesstoken"))
            && string.IsNullOrEmpty(requests[1].GetValueOrDefault("ortegaaccesstoken"))
            && requests[2]["ortegaaccesstoken"] == "token-0"
            && first.OrtegaAccessToken == "token-2" && second.OrtegaAccessToken == "token-1"
            && first.OrtegaMasterVersion == "master-550" && first.OrtegaAssetVersion == "assets-550",
            "Rotating response tokens or version headers were lost or crossed accounts");
    }
    finally
    {
        serverCancellation.Cancel();
        listener.Stop();
        try { await server; }
        catch (OperationCanceledException) when (serverCancellation.IsCancellationRequested) { }
    }

    using var waitingHandler = new MeMoriHttpClientHandler();
    var sockets = (SocketsHttpHandler)waitingHandler.InnerHandler!;
    sockets.UseProxy = false;
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var connections = 0;
    sockets.ConnectCallback = async (_, token) =>
    {
        if (Interlocked.Increment(ref connections) > 1)
            throw new IOException("Expected offline follow-up connection");
        started.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
        throw new InvalidOperationException("Cancelled connection resumed");
    };
    using var waitingClient = new HttpClient(waitingHandler);
    using var activeCancellation = new CancellationTokenSource();
    using var queuedCancellation = new CancellationTokenSource();
    var active = waitingClient.GetAsync("http://offline.invalid/", activeCancellation.Token);
    try
    {
        await started.Task.WaitAsync(TimeSpan.FromSeconds(1));
        var queued = waitingClient.GetAsync("http://offline.invalid/", queuedCancellation.Token);
        queuedCancellation.Cancel();
        await Throws<OperationCanceledException>(() => queued.WaitAsync(TimeSpan.FromSeconds(1)));
        Require(connections == 1, "A cancelled queued request opened another connection");
        activeCancellation.Cancel();
        await Throws<OperationCanceledException>(() => active.WaitAsync(TimeSpan.FromSeconds(1)));
        // Sockets may retain the first pending connect for another waiter on that host.
        // A separate destination checks that our account request gate was released.
        await Throws<HttpRequestException>(() => waitingClient.GetAsync("http://followup.invalid/").WaitAsync(TimeSpan.FromSeconds(1)));
        Require(connections > 1, "A cancelled request kept the handler locked against later requests");
    }
    finally
    {
        activeCancellation.Cancel();
        try { using var ignored = await active; }
        catch (OperationCanceledException) { }
    }

    async Task Serve()
    {
        var token = serverCancellation.Token;
        for (var i = 0; i < 3; i++)
        {
            using var connection = await listener.AcceptTcpClientAsync(token);
            await using var stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            Require(await reader.ReadLineAsync(token) == "GET / HTTP/1.1", "Unexpected loopback request");
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (await reader.ReadLineAsync(token) is { Length: > 0 } line)
            {
                var separator = line.IndexOf(':');
                headers.Add(line[..separator], line[(separator + 1)..].Trim());
            }
            requests.Add(headers);
            var response = $"HTTP/1.1 200 OK\r\nContent-Length: {payload.Length}\r\nContent-Encoding: gzip\r\nConnection: close\r\norteganextaccesstoken: token-{i}\r\nortegamasterversion: master-550\r\nortegaassetversion: assets-550\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), token);
            await stream.WriteAsync(payload, token);
        }
    }
}

static async Task CheckAssetCatalogFallback()
{
    // Empty addressables catalog. Each encoded table starts with a zero entry count.
    const string emptyCatalog = """
        {"m_InstanceProviderData":{"m_ObjectType":{}},"m_SceneProviderData":{"m_ObjectType":{}},
         "m_ResourceProviderData":[],"m_ProviderIds":[],"m_InternalIds":[],"m_resourceTypes":[],"m_InternalIdPrefixes":[],
         "m_BucketDataString":"AAAAAA==","m_KeyDataString":"AAAAAA==","m_EntryDataString":"AAAAAA==","m_ExtraDataString":""}
        """;
    var (network, funcs) = CreateOfflineAccount();
    using var networkLifetime = network;
    using var funcsLifetime = funcs;
    using var originalTransport = network.MoriHttpClientHandler.InnerHandler;
    var urls = new GetDataUriResponse { AssetCatalogUriFormat = "https://legacy.invalid/{0}" };
    network.MoriHttpClientHandler.InnerHandler = new Handler((req, _) =>
    {
        Require(req.Version == HttpVersion.Version20 && req.VersionPolicy == HttpVersionPolicy.RequestVersionOrLower,
            "Game REST requests must prefer HTTP/2 and allow HTTP/1.1 fallback");
        var response = MsgPackReply(urls);
        response.Headers.Add("ortegaassetversion", "550");
        return Task.FromResult(response);
    });
    var catalogs = new List<Uri>();
    ReplaceClient(network, "_unityHttpClient", new HttpClient(new Handler((req, _) =>
    {
        catalogs.Add(req.RequestUri!);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(emptyCatalog) });
    })));
    foreach (var fixedFormat in new[] { "https://fixed.invalid/{0}", null, "", "  " })
    {
        urls.AssetCatalogFixedUriFormat = fixedFormat;
        await network.Initialize();
        await network.DownloadAssets("Android", "assets", "assets-tmp", CancellationToken.None);
    }
    urls.AssetCatalogUriFormat = "";
    await network.Initialize();
    await Throws<InvalidOperationException>(() => network.DownloadAssets("Android", "assets", "assets-tmp", CancellationToken.None));
    Require(catalogs.Select(uri => uri.Host).SequenceEqual(["fixed.invalid", "legacy.invalid", "legacy.invalid", "legacy.invalid"])
            && catalogs.All(uri => uri.AbsolutePath == "/Android/550.json"), "Asset catalog selection or version formatting changed");
}

static async Task CheckBatchCancellation()
{
    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "4.22.0" });
    var config = new Writable<GameConfig>(new());
    using var network = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    Field(network, "_apiHost").SetValue(network, new Uri("https://offline.invalid/api/"));
    using var funcs = Construct<MementoMoriFuncs>(auth, config, NullLogger<MementoMoriFuncs>.Instance);
    funcs.NetworkManager = network;
    var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var requests = 0;
    ReplaceClient(network, "_httpClient", new HttpClient(new Handler(async (_, token) =>
    {
        if (++requests == 1)
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }
        return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
    })));
    var batch = funcs.ExecuteAllQuickAction();
    try
    {
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Require(funcs.IsQuickActionExecuting, "The manual batch is not marked busy");
        funcs.CancelQuickAction();
        await batch.WaitAsync(TimeSpan.FromSeconds(2));
        Require(requests == 1 && !funcs.IsQuickActionExecuting, "Cancelling one step allowed later batch operations to run");
    }
    finally { funcs.CancelQuickAction(); }
}

static async Task CheckBountyQuest()
{
    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/" });
    var config = new Writable<GameConfig>(new() { AutoRequestDelay = 0 });
    using var network = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    network.TimeManager.SetTimeServerMb(MessagePackSerializer.Deserialize<TimeServerMB>(
        MessagePackSerializer.ConvertFromJson("""{"DifferenceDateTimeFromUtc":"00:00:00"}""")));
    Field(network, "_apiHost").SetValue(network, new Uri("https://offline.invalid/api/"));
    using var funcs = Construct<MementoMoriFuncs>(auth, config, NullLogger<MementoMoriFuncs>.Instance);
    funcs.NetworkManager = network;
    funcs.UserSyncData.UserBattleBossDtoInfo = new() { BossClearMaxQuestId = 1 };
    Masters.OpenContentTable.Load(MessagePackSerializer.ConvertFromJson(
        $"[{{\"OpenCommandType\":{(int)OpenCommandType.BountyQuest},\"OpenContentValue\":1}}]"));
    var paths = new List<string>();
    var claims = new List<List<long>>();
    var completed = false;
    var error = ErrorCode.BountyQuestUnavailableRewardsBountyQuest;
    var cancelSingleClaim = false;
    ReplaceClient(network, "_httpClient", new HttpClient(new Handler(async (request, token) =>
    {
        var path = request.RequestUri!.AbsolutePath;
        paths.Add(path);
        if (path.EndsWith("/getList")) return Reply(new BountyQuest.GetListResponse
        {
            UserBountyQuestDtoInfos = [
                new() { BountyQuestId = 1, BountyQuestEndTime = completed ? 1 : 0 },
                new() { BountyQuestId = 2, BountyQuestEndTime = completed ? 1 : 0 }]
        });
        if (path.EndsWith("/remake")) return Reply(new BountyQuest.RemakeResponse());
        Require(path.EndsWith("/reward"), "Unexpected fountain request");
        var reward = MessagePackSerializer.Deserialize<BountyQuest.RewardRequest>(await request.Content!.ReadAsByteArrayAsync(token));
        Require(reward.ConsumeCurrency == 0 && !reward.IsQuick, "Reward collection spends diamonds");
        claims.Add(reward.BountyQuestIds);
        if (reward.BountyQuestIds.Count > 1)
        {
            var response = Reply(new ApiErrorResponse { ErrorCode = error });
            response.Headers.Add("ortegastatuscode", "1");
            return response;
        }
        if (cancelSingleClaim) funcs.CancelQuickAction();
        return Reply(new BountyQuest.RewardResponse { RewardItems = [], UserSyncData = new() });
    })));

    Require(funcs.BountyQuestResponseInfo == null, "Refresh check did not start without cached data");
    await funcs.RemakeBountyRequest();
    Require(paths.SequenceEqual(["/api/bountyQuest/getList", "/api/bountyQuest/remake", "/api/bountyQuest/getList"]),
        "Fountain refresh does not fetch current tasks before refreshing");
    completed = true;
    paths.Clear();
    await funcs.RemakeBountyRequest();
    Require(paths.SequenceEqual(["/api/bountyQuest/getList"]), "Refresh used a stale list of undispatched tasks");

    await funcs.BountyQuestRewardAuto();
    Require(claims.Count == 3 && claims[0].SequenceEqual([1L, 2L]) && claims[1].SequenceEqual([1L]) && claims[2].SequenceEqual([2L]),
        "Rank-locked bulk rewards do not fall back to individual claims");
    claims.Clear();
    error = ErrorCode.CommonNoSession;
    await funcs.BountyQuestRewardAuto();
    Require(claims.Count == 1, "An unrelated API error replayed reward claims");
    claims.Clear();
    error = ErrorCode.BountyQuestUnavailableRewardsBountyQuest;
    cancelSingleClaim = true;
    await funcs.BountyQuestRewardAuto();
    Require(claims.Count == 2 && claims[1].SequenceEqual([1L]) && !funcs.IsQuickActionExecuting,
        "Cancellation allowed later individual claims or left the action busy");
    funcs.UserSyncData.UserBattleBossDtoInfo.BossClearMaxQuestId = 0;
    paths.Clear();
    await funcs.RemakeBountyRequest();
    Require(paths.Count == 0, "A locked fountain sent a refresh request");

    static HttpResponseMessage Reply<T>(T response) => new(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(MessagePackSerializer.Serialize(response))
    };
}

static async Task CheckPresents()
{
    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/" });
    var config = new Writable<GameConfig>(new() { AutoRequestDelay = 0 });
    using var network = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    Field(network, "_apiHost").SetValue(network, new Uri("https://offline.invalid/api/"));
    using var funcs = Construct<MementoMoriFuncs>(auth, config, NullLogger<MementoMoriFuncs>.Instance);
    funcs.NetworkManager = network;
    Masters.ItemTable.Load(MessagePackSerializer.ConvertFromJson(
        $"[{{\"ItemType\":{(int)ItemType.QuestQuickTicket},\"ItemId\":1,\"MaxItemCount\":299,\"NameKey\":\"ticket\"}},{{\"ItemType\":{(int)ItemType.ExchangePlaceItem},\"ItemId\":1,\"MaxItemCount\":500000,\"NameKey\":\"coin\"}}]"));
    funcs.UserSyncData.UserItemDtoInfo = [new() { ItemType = ItemType.QuestQuickTicket, ItemId = 1, ItemCount = 290 }, new() { ItemType = ItemType.ExchangePlaceItem, ItemId = 1, ItemCount = 500000 }];
    static MementoMori.Ortega.Share.Data.DtoInfo.UserPresentDtoInfo Gift(string guid, bool received, long tickets, long coins = 0)
    {
        var gift = new MementoMori.Ortega.Share.Data.DtoInfo.UserPresentDtoInfo
        {
            Guid = guid, Title = $"gift {guid}", IsReceived = received,
            ItemList = [new() { Item = new() { ItemType = ItemType.QuestQuickTicket, ItemId = 1, ItemCount = tickets } }]
        };
        if (coins > 0) gift.ItemList.Add(new() { Item = new() { ItemType = ItemType.ExchangePlaceItem, ItemId = 1, ItemCount = coins } });
        return gift;
    }
    var used = new List<int>();
    var received = new List<string?>();
    ReplaceClient(network, "_httpClient", new HttpClient(new Handler(async (request, token) =>
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/present/getList"))
            return Reply(new PresentApi.GetListResponse { userPresentDtoInfos = [Gift("old", true, 100), Gift("stuck", false, 120), Gift("small", false, 1), Gift("coins", false, 300, 10)] });
        if (path.EndsWith("/item/useAutoBattleRewardItem"))
        {
            used.Add(MessagePackSerializer.Deserialize<ItemApi.UseAutoBattleRewardItemRequest>(await request.Content!.ReadAsByteArrayAsync(token)).UseCount);
            return Reply(new ItemApi.UseAutoBattleRewardItemResponse { RewardItemList = [] });
        }
        Require(path.EndsWith("/present/receiveItem"), "Unexpected present request");
        var guid = MessagePackSerializer.Deserialize<PresentApi.ReceiveItemRequest>(await request.Content!.ReadAsByteArrayAsync(token)).PresentGuid;
        received.Add(guid);
        if (guid is null or "stuck" or "coins")
        {
            var response = Reply(new ApiErrorResponse { ErrorCode = ErrorCode.PresentReceiveOverLimitCountPresent });
            response.Headers.Add("ortegastatuscode", "1");
            return response;
        }
        return Reply(new PresentApi.ReceiveItemResponse { ResultItems = [] });
    })));

    await funcs.PresentReceiveItem();
    // 290 held + 121 waiting > 299: use the 112 over the cap (more than the usual 30%), counting neither
    // the 100 already received nor the 300 in a present that full coins hold back (using tickets cannot free it)
    Require(used.SequenceEqual([112]), "Presents below the cap are not made room for, or received or otherwise blocked presents are counted");
    Require(received.SequenceEqual([null, "stuck", "small", "coins"]), "Blocked presents are not retried one by one");
    Require(funcs.MesssageList.Any(m => m.Message.Contains("gift stuck")) && funcs.MesssageList.Any(m => m.Message.Contains("gift coins")), "A present that stays stuck is not named");

    static HttpResponseMessage Reply<T>(T response) => new(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(MessagePackSerializer.Serialize(response))
    };
}

static Task CheckLocalRaidTimeout()
{
    var receiver = new LocalRaidJoinRoomReceiver(null!, _ => { }, default);
    var clock = (Stopwatch)Field(receiver, "_startSw").GetValue(receiver)!;
    clock.Stop();
    // Advance the receiver's timer without waiting two minutes.
    Field(clock, "_elapsed").SetValue(clock, Stopwatch.Frequency * 121);
    clock.Start();
    receiver.OnError(ErrorCode.MagicOnionLocalRaidJoinRandomRoomNotExistRoom);
    Require(receiver.IsMaxTimeExceeded && !receiver.IsNoRemainingChallenges,
        "Two minutes without rooms did not end matching or incorrectly exhausted attempts");
    receiver.QuestId = 2;
    Require(clock.IsRunning && clock.Elapsed < TimeSpan.FromSeconds(1) && !receiver.IsMaxTimeExceeded,
        "A new matching round inherited the previous round's timeout");
    var exhausted = new LocalRaidJoinRoomReceiver(null!, _ => { }, default);
    exhausted.OnError(ErrorCode.MagicOnionLocalRaidJoinRandomRoomNoRemainingChallenges);
    Require(exhausted.IsNoRemainingChallenges && !exhausted.IsMaxTimeExceeded,
        "Exhausted attempts were treated as a matching timeout");
    return Task.CompletedTask;
}

static async Task CheckLocalRaidRetries()
{
    using var channel = GrpcChannel.ForAddress("http://offline.invalid");
    var client = new OrtegaMagicOnionClient(channel, 1, "offline", null!);
    var sender = DispatchProxy.Create<IOrtegaSender, ChatHubProxy>();
    var calls = 0;
    ((ChatHubProxy)(object)sender).JoinRandomRoom = () => { Interlocked.Increment(ref calls); return Task.CompletedTask; };
    Field(client, "_sender").SetValue(client, sender);
    Field(client, "_state").SetValue(client, MementoMori.Ortega.Common.Enums.HubClientState.Ready);
    using var connection = new CancellationTokenSource();
    try
    {
        var receiver = new LocalRaidJoinRoomReceiver(client, _ => { }, connection.Token) { QuestId = 1 };
        receiver.OnError(ErrorCode.MagicOnionLocalRaidJoinRandomRoomNotExistRoom);
        receiver.OnDisbandRoom();
        receiver.OnLeaveRoom();
        receiver.OnRefuse();
        connection.Cancel();
        await Task.Delay(3200);
        Require(calls == 0, "A closed temple connection sent delayed join requests");
        var joined = new LocalRaidJoinRoomReceiver(client, _ => { }, default) { QuestId = 1 };
        joined.OnError(ErrorCode.MagicOnionLocalRaidJoinRandomRoomNotExistRoom);
        joined.OnJoinRoom(new());
        var joinedClock = (Stopwatch)Field(joined, "_startSw").GetValue(joined)!;
        Field(joinedClock, "_elapsed").SetValue(joinedClock, Stopwatch.Frequency * 121);
        joined.OnError(ErrorCode.MagicOnionLocalRaidJoinRandomRoomNotExistRoom);
        Require(!joined.IsMaxTimeExceeded, "A late no-room notification timed out an already joined room");
        await Task.Delay(3200);
        Require(calls == 0, "A pending retry sent another join after finding a room");
    }
    finally { connection.Cancel(); await client.DisposeAsync(); }
}

static Task CheckLocalRaidRewardWeights()
{
    static UserItem Tickets(long count) => new() { ItemType = ItemType.ExchangePlaceItem, ItemId = 4, ItemCount = count };
    static UserItem Orbs(long count) => new() { ItemType = ItemType.CharacterTrainingMaterial, ItemId = 2, ItemCount = count };
    GameConfig.WeightedItem[] weights = [new(ItemType.ExchangePlaceItem, 4, 4), new(ItemType.CharacterTrainingMaterial, 2, 3)];
    var fixedQuest = new LocalRaidQuestInfo { Id = 1, Level = 100, FixedBattleRewards = [Tickets(10)] };
    var small = new LocalRaidQuestInfo { Id = 2, Level = 110, FirstBattleRewards = [Orbs(1)] };
    var large = new LocalRaidQuestInfo { Id = 3, Level = 120, FirstBattleRewards = [Orbs(10)] };
    var closed = new LocalRaidQuestInfo { Id = 4, Level = 500, FixedBattleRewards = [Tickets(1000)] };
    var response = new GetLocalRaidInfoResponse { OpenLocalRaidQuestIds = [1, 2, 3], LocalRaidQuestInfos = [fixedQuest, small, large] };
    long Pick() => MementoMoriFuncs.SelectLocalRaidQuestId(response, weights, 0, 0);

    Require(Pick() == 1, "First-clear maximum was taken from the first quest instead of the largest reward");
    response.LocalRaidQuestInfos.Reverse();
    Require(Pick() == 1, "Reordering quests changed the winning reward");
    response.LocalRaidQuestInfos.Add(closed);
    Require(Pick() == 1, "A closed quest skewed the maximum fixed reward");
    response.OpenEventLocalRaidQuestIds = [1, 2, 3];
    response.OpenLocalRaidQuestIds = [4];
    Require(Pick() == 1, "Non-event rewards influenced event selection");

    response.ClearCountDict = new() { [3] = 1, [2] = 0 };
    weights[1].Weight = 5;
    Require(Pick() == 2, "An already claimed reward set the denominator or a zero-clear entry lost its first reward");
    small.FirstBattleRewards = [Tickets(20)];
    large.FixedBattleRewards = [Orbs(1)];
    Require(Pick() == 2, "The fixed reward maximum should take precedence over the first-clear amount");
    response.OpenEventLocalRaidQuestIds = [99];
    Require(Pick() == 0, "A missing event quest caused a closed quest to be selected");
    response.OpenEventLocalRaidQuestIds = [];
    response.OpenLocalRaidQuestIds = [];
    Require(Pick() == 0, "An explicitly empty list of open quests should stop the raid");
    response.OpenLocalRaidQuestIds = null;
    Require(Pick() != 0, "Legacy quest data without an open-quest list lost its fallback");

    response.LocalRaidQuestInfos =
    [
        new() { Id = 40, Level = 200 }, new() { Id = 30, Level = 150 },
        new() { Id = 20, Level = 150 }, new() { Id = 10, Level = 100 }
    ];
    for (var order = 0; order < 2; order++)
    {
        Require(MementoMoriFuncs.SelectLocalRaidQuestId(response, [], 150, 0) == 20
            && MementoMoriFuncs.SelectLocalRaidQuestId(response, [], 0, 1) == 20
            && MementoMoriFuncs.SelectLocalRaidQuestId(response, [], 0, 2) == 10
            && !MementoMoriFuncs.HasLowerLocalRaidQuest(response, [], 0, 2),
            "Same-level raid quests must share one step and select a stable ID");
        response.LocalRaidQuestInfos.Reverse();
    }
    return Task.CompletedTask;
}

static Task CheckProtocol()
{
    // Fixed 4.22.0/5.0.0 wire payloads, independent of the serializer's output.
    var chat = MessagePackSerializer.Deserialize<ChatInfo>(MessagePackSerializer.ConvertFromJson(
        """[0,0,"message",1,"player","",0,0,0,0,[],"guild",0,null,null,0,[2,"recruit guild",3,4,0,0,"join us"]]"""));
    Require(chat.ChatRecruitGuildMemberInfo.GuildId == 2 && chat.ChatRecruitGuildMemberInfo.RecruitMessage == "join us"
        && chat.ChatGuildNoteInfo == null, "4.22 chat recruitment key 16 or absent 5.0 attachment is not decoded");
    var noteChat = MessagePackSerializer.Deserialize<ChatInfo>(MessagePackSerializer.ConvertFromJson(
        """[0,2,"",101,"player","",0,456,0,0,[],"guild",0,null,null,0,null,{"GuildNoteId":42,"Title":"raid plan","Content":"first\nsecond #1013#"}]"""));
    Require(noteChat.ChatGuildNoteInfo is { GuildNoteId: 42, Title: "raid plan", Content: "first\nsecond #1013#" }
        && noteChat.ChatRecruitGuildMemberInfo == null && noteChat.PlayerId == 101, "5.0 chat key 17 loses note content or shifts existing numeric keys");
    var sync = MessagePackSerializer.Deserialize<UserSyncData>(MessagePackSerializer.Serialize(
        new Dictionary<string, Dictionary<long, long>> { ["GuildNoteShareLocalTimestampMap"] = new() { [42] = 100, [43] = 200 } }));
    sync.UserItemEditorMergeUserSyncData(MessagePackSerializer.Deserialize<UserSyncData>(MessagePackSerializer.Serialize(
        new Dictionary<string, Dictionary<long, long>> { ["GuildNoteShareLocalTimestampMap"] = new() { [42] = 300, [44] = 400 } })));
    sync.UserItemEditorMergeUserSyncData(new());
    sync.UserItemEditorMergeUserSyncData(new() { GuildNoteShareLocalTimestampMap = new() });
    Require(sync.GuildNoteShareLocalTimestampMap.Count == 3 && sync.GuildNoteShareLocalTimestampMap[42] == 300
        && sync.GuildNoteShareLocalTimestampMap[43] == 200 && sync.GuildNoteShareLocalTimestampMap[44] == 400,
        "Sparse guild-note sync erases other notes, misses updates or ignores new keys");
    var firstSync = new UserSyncData();
    firstSync.UserItemEditorMergeUserSyncData(sync);
    Require(firstSync.GuildNoteShareLocalTimestampMap[43] == 200, "First guild-note sync requires an existing map");
    var guildBase = MessagePackSerializer.Deserialize<GetGuildBaseInfoResponse>(MessagePackSerializer.ConvertFromJson(
        """{"ClassType":2,"IsAlreadyEntryUnionMission":true,"IsUnionMissionMatchingWorld":true}"""));
    Require(guildBase.ClassType == UnionMissionClassType.Silver && guildBase.IsAlreadyEntryUnionMission && guildBase.IsUnionMissionMatchingWorld,
        "Guild base response loses UnionMission eligibility");
    foreach (var (requestType, uri) in new (Type, string)[]
    {
        (typeof(CreateGuildNoteRequest), "guildNote/createGuildNote"), (typeof(GetGuildNoteListRequest), "guildNote/getGuildNoteList"),
        (typeof(GetReactionDetailInfoRequest), "guildNote/getReactionDetailInfo"), (typeof(ReactGuildNoteRequest), "guildNote/reactGuildNote"),
        (typeof(ShareGuildNoteRequest), "guildNote/shareGuildNote"), (typeof(UpdateGuildNoteRequest), "guildNote/updateGuildNote"),
        (typeof(UpdateGuildNoteListRequest), "guildNote/updateGuildNoteList"), (typeof(EntryUnionMissionRequest), "unionMission/entryUnionMission"),
        // 5.1.1
        (typeof(UnionMissionGetInfoRequest), "unionMission/getInfo"), (typeof(UnionMissionGetRankingRequest), "unionMission/getRanking"),
        (typeof(UnionMissionAcceptMissionRequest), "unionMission/acceptMission"), (typeof(UnionMissionBuyAcceptCountRequest), "unionMission/buyAcceptCount"),
        (typeof(UnionMissionReceiveIndividualTotalPointRewardRequest), "unionMission/receiveIndividualTotalPointReward"),
        (typeof(UnionMissionReceiveMissionRewardRequest), "unionMission/receiveMissionReward"),
        (typeof(UnionMissionReceiveTotalPointRewardRequest), "unionMission/receiveTotalPointReward"),
        (typeof(UnionMissionRefreshPersonalMissionRequest), "unionMission/refreshPersonalMission"),
        (typeof(UnionMissionRefreshSharedMissionRequest), "unionMission/refreshSharedMission"),
        (typeof(UnionMissionResetCoolTimeMissionRequest), "unionMission/resetCoolTimeMission"),
        (typeof(UnionMissionRetireMissionRequest), "unionMission/retireMission"), (typeof(UnionMissionSelectMissionRequest), "unionMission/selectMission")
    })
    {
        var api = requestType.GetCustomAttribute<OrtegaApiAttribute>();
        Require(api is { IsRequiredLogin: true, IsIgnoreMaintenance: false } && api.Uri == uri, "5.0 API route or authentication metadata drifted: " + requestType.Name);
    }
    Require(new CreateGuildNoteResponse() is IUserSyncApiResponse && new GetGuildNoteListResponse() is IUserSyncApiResponse
        && new ShareGuildNoteResponse() is IUserSyncApiResponse && new UpdateGuildNoteListResponse() is IUserSyncApiResponse
        && new EntryUnionMissionResponse() is IGuildSyncApiResponse, "5.0 API responses bypass automatic user/guild state updates");
    var unionInfo = MessagePackSerializer.Deserialize<UnionMissionGetInfoResponse>(MessagePackSerializer.ConvertFromJson(
        """{"ClassType":1,"IsOpen":true,"ExistReceivableTotalPointReward":true,"PersonalMissionPanelList":[{"MissionPanelId":7,"MissionId":3,"MissionType":1,"Status":2,"ProgressCount":5,"AcceptedPlayerId":101}],"UserSyncData":{}}"""));
    var unionReward = MessagePackSerializer.Deserialize<UnionMissionReceiveMissionRewardResponse>(MessagePackSerializer.ConvertFromJson(
        """{"GainedPoint":30,"PersonalPoint":90,"SharedMissionPanelList":[{"MissionPanelId":8,"MissionType":2,"Status":4}]}"""));
    Require(unionInfo is { ClassType: UnionMissionClassType.Bronze, IsOpen: true, ExistReceivableTotalPointReward: true, UserSyncData: not null }
        && unionInfo.PersonalMissionPanelList.Single() is { MissionPanelId: 7, MissionId: 3, MissionType: UnionMissionType.Personal, Status: UnionMissionPanelStatus.Accepted, ProgressCount: 5, AcceptedPlayerId: 101 }
        && unionReward is { GainedPoint: 30, PersonalPoint: 90 } && unionReward.SharedMissionPanelList.Single().Status == UnionMissionPanelStatus.Completed
        && new UnionMissionReceiveMissionRewardResponse() is IUserSyncApiResponse && new UnionMissionGetInfoResponse() is IUserSyncApiResponse
        && (int)ItemType.UnionMissionTicket == 57 && (int)ErrorCode.UnionMissionNotFoundBlockGuildData == 581027 && (int)PresentType.UnionMissionGuildRankingReward == 27,
        "5.1.1 UnionMission named keys, inherited panel lists, sync interfaces or enum values drifted");
    var notes = MessagePackSerializer.Deserialize<GetGuildNoteListResponse>(MessagePackSerializer.ConvertFromJson(
        """{"GuildNoteInfoList":[{"GuildNoteId":42,"Title":"raid plan","Content":"first\nsecond","GuildNoteCategoryType":2,"IconId":109,"IconEffectId":7,"LegendLeagueClass":1,"PlayerId":101,"PlayerName":"author","IsDeletedPlayer":false,"MyChatReactionType":3,"ChatReactionCountMap":{},"UpdateLocalTimeStamp":456,"Order":1}],"UserSyncData":{}}"""));
    var noteReactions = MessagePackSerializer.Deserialize<MementoMori.Ortega.Share.Data.GuildNote.GuildNoteInfo>(MessagePackSerializer.Serialize(
        new Dictionary<string, Dictionary<int, int>> { ["ChatReactionCountMap"] = new() { [3] = 2 } }));
    Require(notes.GuildNoteInfoList.Single() is { GuildNoteId: 42, GuildNoteCategoryType: GuildNoteCategoryType.Priority, IconId: 109, IconEffectId: 7,
            PlayerId: 101, PlayerName: "author", MyChatReactionType: ChatReactionType.Heart, UpdateLocalTimeStamp: 456, Order: 1 } note
        && note.ChatReactionCountMap.Count == 0 && noteReactions.ChatReactionCountMap[ChatReactionType.Heart] == 2 && notes.UserSyncData != null,
        "Guild-note list named keys lose author, order, reactions or sync data");
    Require(Enum.GetValues<UnionMissionClassType>().Select(value => (int)value).SequenceEqual([0, 1, 2, 3])
        && (int)UnionMissionClassType.Bronze == 1 && (int)UnionMissionClassType.Gold == 3
        && (int)GuildNoteCategoryType.None == 0 && (int)GuildNoteCategoryType.Normal == 1 && (int)GuildNoteCategoryType.Priority == 2,
        "5.0 class/category enum values drifted");
    Require(new[] { (int)GuildOperationType.DeleteNotOwnGuildNote, (int)GuildOperationType.ManagementGuildNote,
            (int)GuildOperationType.SortGuildNote, (int)GuildOperationType.EntryUnionMission, (int)LimitedEventType.DisableAgeAssurance,
            (int)MaintenanceFunctionType.UnionMission, (int)NotificationType.EntryUnionMissionAvailable, (int)OpenCommandType.UnionMission }
        .SequenceEqual([21, 22, 23, 24, 7, 50, 30, 650]), "5.0 operation and availability enum values drifted");
    Require(new[] { ErrorCode.GuildNoteNotFoundGuildNoteDto, ErrorCode.GuildNoteOverMaxCount, ErrorCode.GuildNoteEmptyTitle,
            ErrorCode.GuildNoteOverMaxLengthTitle, ErrorCode.GuildNoteEmptyContent, ErrorCode.GuildNoteOverMaxLengthContent,
            ErrorCode.GuildNoteNotBelongToGuild, ErrorCode.GuildNoteHasNoPermission, ErrorCode.GuildNoteInvalidGuildNoteCategoryType,
            ErrorCode.GuildNoteInvalidGuildNoteList, ErrorCode.GuildNoteNeedRefresh, ErrorCode.GuildNoteOperationInProgress,
            ErrorCode.GuildRaidTrialNotAvailable, ErrorCode.UnionMissionEntryNotEnoughGuildFame, ErrorCode.UnionMissionDuplicateEntry,
            ErrorCode.UnionMissionNotInEntryPeriod, ErrorCode.UnionMissionNotBelongToGuild, ErrorCode.UnionMissionNotInMatchingWorld }
        .Select(value => (int)value).SequenceEqual([570000, 571000, 571001, 571002, 571003, 571004, 571005, 571006, 571007,
            571008, 571009, 571010, 192018, 581000, 581001, 581002, 581003, 581028]), "5.0 API error codes drifted");
    var privatePlayer = MessagePackSerializer.Deserialize<PrivateChatLogPlayerInfo>(MessagePackSerializer.ConvertFromJson(
        """[true,{"PlayerId":123,"PlayerName":"private player"},456]"""));
    Require(privatePlayer.ExistUnread && privatePlayer.PlayerInfo.PlayerId == 123 && privatePlayer.LocalTimestamp == 456, "Private chat numeric keys drifted");
    var privatePush = MessagePackSerializer.Deserialize<OnReceiveMessageResponse>(MessagePackSerializer.ConvertFromJson(
        """[[0,3,"private",101,"me","",0,456,0,0,[],"",0,null,null,0,null],202]"""));
    Require(privatePush.OtherPlayerId == 202 && privatePush.ChatInfo.PlayerId == 101, "Private push peer key 1 is missing");
    var guildChat = MessagePackSerializer.Deserialize<OnReceiveGuildChatLogResponse>(MessagePackSerializer.ConvertFromJson(
        """[null,[[[0,2,"guild",123,"player","",0,456,0,0,[],"guild",0,null,null,0,null],0,{},true,true]],789]"""));
    Require(guildChat.GuildChatInfoList[0].CanReact && guildChat.GuildChatInfoList[0].IsAnnounced && guildChat.AnnounceChatEndIntervalTimestamp == 789, "Modern guild chat keys drifted");
    var settings = new ChatSettingData { FontSize = 25, BalloonItemId = 7, BackgroundTypeDictionary = new() { [ChatType.Guild] = ChatBackgroundType.Default } };
    var copy = settings.DeepCopy();
    copy.BackgroundTypeDictionary.Clear();
    Require(settings.BackgroundTypeDictionary.Count == 1 && copy.FontSize == 25 && copy.BalloonItemId == 7, "Chat settings copy loses data or aliases mutable settings");
    var effect = MessagePackSerializer.Deserialize<Effect>(MessagePackSerializer.ConvertFromJson("""{"EffectType":6005,"EffectValue":20,"EffectSubValue":123}"""));
    Require(effect.EffectType == EffectType.Imprison && effect.DeepCopy().EffectSubValue == 123, "New battle effect data is lost");
    var boss = MessagePackSerializer.Deserialize<GuildRaidBossMB>(MessagePackSerializer.ConvertFromJson("""{"Id":1,"EventTutorialId":42}"""));
    var media = MessagePackSerializer.Deserialize<MediaMB>(MessagePackSerializer.ConvertFromJson("""{"Id":3,"MediaType":2,"DisplayLanguageTypeList":[1,2]}"""));
    Require(boss.EventTutorialId == 42 && media.Id == 3 && media.DisplayLanguageTypeList.Count == 2, "Master constructor does not preserve new fields");
    var profile = MessagePackSerializer.Deserialize<CharacterProfileMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":5,"Birthday":1201,"SearchKeywordsJP":["フローレンス","ふろーれんす"]}"""));
    var music = MessagePackSerializer.Deserialize<MusicMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":6,"NameKey":"lament","SearchKeywordsJP":["ラメント","らめんと"]}"""));
    Require(profile.Id == 5 && profile.Birthday == 1201 && profile.SearchKeywordsJP.SequenceEqual(["フローレンス", "ふろーれんす"])
        && music.Id == 6 && music.NameKey == "lament" && music.SearchKeywordsJP.SequenceEqual(["ラメント", "らめんと"]),
        "Search keywords are dropped by master constructors");
    Require(MessagePackSerializer.Deserialize<CharacterProfileMB>(MessagePackSerializer.ConvertFromJson("""{"Id":5}""")).SearchKeywordsJP == null
        && MessagePackSerializer.Deserialize<MusicMB>(MessagePackSerializer.ConvertFromJson("""{"Id":6}""")).SearchKeywordsJP == null,
        "Historical master rows require 5.0 search keywords");
    var unionClasses = new UnionMissionClassTable();
    var unionEvents = new UnionMissionEventTable();
    Require(unionClasses.GetById(1) == null && unionEvents.GetById(1) == null, "Unpublished UnionMission tables return rows");
    unionClasses.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"ClassType":3,"ClassNameKey":"gold","GuildCountPerBlock":4,"NpcCountPerBlock":2,"PromotionRank":1,"RelegationRank":6}]"""));
    unionEvents.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":2,"MissionLotteryIdList":[11,12],"ReadyStartTime":"2026-10-27","StartTime":"2026-10-29","EndTime":"2026-11-01","DisplayBannerEndTime":"2026-11-02"}]"""));
    Require(unionClasses.GetById(1) is { ClassType: UnionMissionClassType.Gold, GuildCountPerBlock: 4, NpcCountPerBlock: 2, PromotionRank: 1, RelegationRank: 6 }
        && unionEvents.GetById(2).MissionLotteryIdList.SequenceEqual([11L, 12L]) && unionEvents.GetById(2).DisplayBannerEndTime == "2026-11-02",
        "UnionMission master constructors lose class or schedule data");
    var table = new TextResourceTable();
    table.SetLanguageType(LanguageType.zhTW);
    table.Load(MessagePackSerializer.ConvertFromJson("""[{"StringKey":"known","Text":"before"}]"""));
    try { table.Load([0xc1]); throw new Exception("Invalid master data was accepted"); }
    catch (MessagePackSerializationException) { }
    Require(table.Get("known") == "before", "Failed text update erased the working cache");
    return Task.CompletedTask;
}

static Task CheckMasterIndex()
{
    var table = new EquipmentTable();
    Require(table.GetById(1) == null, "An unloaded master table returned an item");
    Require(table.Count() == 0 && table.GetArray().Length == 0, "A missing master table is not empty");
    Require(new BountyQuestEventTable().GetByInTime(_ => true) == null, "A removed fountain event table does not mean no event");
    table.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":2,"Memo":"first"},{"Id":1,"Memo":"other"},{"Id":2,"Memo":"duplicate"}]"""));
    Require(table.GetById(2).Memo == "first" && table.GetById(99) == null, "ID index changed lookup semantics");
    Require(table.GetArray().Select(row => row.Id).SequenceEqual([2L, 1L, 2L]), "ID indexing reordered master data");
    var previous = table.GetArray();
    try { table.Load([0xc1]); throw new Exception("Invalid master data was accepted"); }
    catch (MessagePackSerializationException) { }
    Require(ReferenceEquals(previous, table.GetArray()) && table.GetById(2).Memo == "first", "Failed reload replaced the working master index");
    table.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":3,"Memo":"replacement"}]"""));
    Require(table.GetById(1) == null && table.GetById(3).Memo == "replacement", "Reload retained stale IDs");

    var directory = Directory.CreateTempSubdirectory("mementomori-index-check-");
    var original = Directory.GetCurrentDirectory();
    try
    {
        Directory.SetCurrentDirectory(directory.FullName);
        Directory.CreateDirectory("Master");
        File.WriteAllBytes("Master/EquipmentMB", MessagePackSerializer.ConvertFromJson("""[{"Id":4,"Memo":"file"}]"""));
        table.Load();
        Require(table.GetById(3) == null && table.GetById(4).Memo == "file", "File loading did not update the ID index");
    }
    finally { Directory.SetCurrentDirectory(original); directory.Delete(true); }
    return Task.CompletedTask;
}

static void BenchmarkMaster<T>(TableBase<T> table, string directory) where T : MasterBookBase
{
    table.Load(File.ReadAllBytes(Path.Combine(directory, table.GetMasterBookName())));
    var rows = table.GetArray();
    var ids = Enumerable.Range(0, 5000).Select(i => rows[(int)(i * 7919L % rows.Length)].Id).ToArray();
    foreach (var id in ids.Take(100)) Require(ReferenceEquals(table.GetById(id), rows.First(row => row.Id == id)), "Indexed lookup differs from linear search");
    foreach (var (name, lookup) in new (string, Func<long, T>)[] { ("linear", id => rows.FirstOrDefault(row => row.Id == id)!), ("indexed", table.GetById) })
    {
        foreach (var id in ids.Take(100)) _ = lookup(id);
        var samples = new List<double>();
        long allocation = 0, checksum = 0;
        for (var round = 0; round < 3; round++)
        {
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            foreach (var id in ids) checksum ^= lookup(id).Id;
            watch.Stop();
            allocation += GC.GetAllocatedBytesForCurrentThread() - allocated;
            samples.Add(watch.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { table = table.GetMasterBookName(), rows = rows.Length, strategy = name, lookups = ids.Length, medianMs = samples.Order().ElementAt(1), allocatedBytes = allocation / 3, checksum }));
    }
}

static async Task CheckChat()
{
    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "4.22.0" });
    var config = new Writable<GameConfig>(new());
    using var network = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    Field(network, "_apiHost").SetValue(network, new Uri("https://offline.invalid/api/"));
    network.PlayerId = 101;
    using var funcs = Construct<MementoMoriFuncs>(auth, config, NullLogger<MementoMoriFuncs>.Instance);
    funcs.NetworkManager = network;
    funcs.LoginOk = true;
    funcs.UserSyncData.BlockPlayerIdList = [999];
    using var lifetime = new CancellationTokenSource();
    using var chat = funcs.Chat;
    using var otherChat = new ChatSession(funcs);
    Field(chat, "_lifetime").SetValue(chat, lifetime);
    Field(chat, "_playerId").SetValue(chat, 101L);
    Field(chat, "_connected").SetValue(chat, true);
    var receiverType = typeof(ChatSession).GetNestedType("Receiver", BindingFlags.NonPublic)!;
    var receiver = (IMagicOnionChatReceiver)Activator.CreateInstance(receiverType,
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [chat, lifetime.Token], null)!;
    using var channel = GrpcChannel.ForAddress("https://offline.invalid");
    var client = new OrtegaMagicOnionClient(channel, 101, "offline", null);
    client.SetupChat(receiver, (IMagicOnionAuthenticateReceiver)receiver, (IMagicOnionErrorReceiver)receiver);
    Field(chat, "_client").SetValue(chat, client);
    var inbound = (IOrtegaReceiver)client;
    inbound.OnAuthenticateSuccess();
    var hub = DispatchProxy.Create<IOrtegaSender, ChatHubProxy>();
    Field(client, "_sender").SetValue(client, hub);
    var proxy = (ChatHubProxy)hub;
    var sentRequests = new List<SendMessageRequest>();
    long echoTimestamp = 10_000;
    proxy.Send = request =>
    {
        sentRequests.Add(request);
        inbound.OnReceiveMessage(new() { ChatInfo = new() { ChatType = request.ChatType, PlayerId = 101, Message = request.Message, LocalTimeStamp = echoTimestamp++ } });
        return Task.CompletedTask;
    };
    try
    {
        ChatInfo Message(long id, long time, string text = "hello", ChatType type = ChatType.World) => new() { PlayerId = id, LocalTimeStamp = time, Message = text, ChatType = type };
        inbound.OnReceiveWorldChatLog(new() { ChatInfoList = [Message(2, 20), Message(2, 10), Message(999, 30)] });
        inbound.OnReceiveWorldChatLog(new() { ChatInfoList = [Message(2, 20)] });
        inbound.OnReceiveBlockChatLog(new() { ChatInfoList = [Message(3, 30, type: ChatType.Block)] });
        inbound.OnReceiveSvSChatLog(new() { ChatInfoList = [Message(4, 40, type: ChatType.SvS)] });
        Require(chat.Read(ChatType.World).Messages.Select(m => m.ChatInfo.LocalTimeStamp).SequenceEqual([10L, 20L]), "History is not deduplicated/sorted or blocked players leak");
        Require(chat.Read(ChatType.Block).Messages.Count == 1 && chat.Read(ChatType.SvS).Messages.Count == 1, "Cross-world channels are dropped");
        Require(otherChat.Read(ChatType.World).Messages.Count == 0, "Chat state leaks across sessions");

        var guildMessage = Message(5, 50, type: ChatType.Guild);
        inbound.OnReceiveGuildChatLog(new() { GuildChatInfoList = [new() { ChatInfo = guildMessage, CanReact = true, ChatReactionCountMap = new() }] });
        var reaction = new ReactChatInfo { ChatIdentityInfo = ChatSession.Identity(guildMessage), ChatReactionType = ChatReactionType.Heart, ReactPlayerId = 101 };
        inbound.OnReactChat(new() { ReactChatInfoList = [reaction, reaction] });
        var guild = chat.Read(ChatType.Guild).Messages.Single();
        Require(guild.MyChatReactionType == ChatReactionType.Heart && guild.ChatReactionCountMap[ChatReactionType.Heart] == 1, "Duplicate reaction increments twice");
        reaction.IsCanceled = true;
        inbound.OnReactChat(new() { ReactChatInfoList = [reaction, reaction] });
        guild = chat.Read(ChatType.Guild).Messages.Single();
        Require(guild.MyChatReactionType == ChatReactionType.None && guild.ChatReactionCountMap[ChatReactionType.Heart] == 0, "Reaction cancellation is ignored or goes negative");
        inbound.OnChangeChatOption(new() { ChangeChatOptionInfoList = [new() { ChatIdentityInfo = ChatSession.Identity(guildMessage), CanReact = false, IsAnnounced = true }] });
        inbound.OnReceiveMessage(new() { ChatInfo = guildMessage });
        guild = chat.Read(ChatType.Guild).Messages.Single();
        Require(!guild.CanReact && guild.IsAnnounced, "Duplicate message resets guild chat options");
        guild.ChatReactionCountMap[ChatReactionType.Heart] = 42;
        Require(chat.Read(ChatType.Guild).Messages.Single().ChatReactionCountMap[ChatReactionType.Heart] == 0, "Snapshot exposes live mutable reaction counts");
        inbound.OnRemovedFromGuild();
        Require(chat.Read(ChatType.Guild).Messages.Count == 0, "Leaving a guild retains its chat");
        inbound.OnReceiveWorldChatLog(new() { ChatInfoList = Enumerable.Range(1, 250).Select(i => Message(2, i)).ToList() });
        Require(chat.Read(ChatType.World).Messages.Count == ChatSession.HistoryLimit && chat.Read(ChatType.World).Messages[0].ChatInfo.LocalTimeStamp == 51, "History grows without a bound");

        await Throws<ArgumentException>(() => chat.SendAsync(ChatType.World, "   "));
        await Throws<ArgumentException>(() => chat.SendAsync(ChatType.World, new string('x', 81)));
        await Throws<ArgumentOutOfRangeException>(() => chat.SendAsync(ChatType.Friend, "hello"));
        await Throws<ArgumentException>(() => chat.SendAsync(ChatType.Private, "hello", 101));
        await Throws<InvalidOperationException>(() => chat.SendAsync(ChatType.World, "#1001#"));
        Require(chat.IsEmoticonUnlocked(1) && !chat.IsEmoticonUnlocked(1001), "Sticker ownership rules differ from the game");
        funcs.UserSyncData.UserItemDtoInfo = [new() { ItemType = ItemType.ChatEmoticon, ItemId = 1001, ItemCount = 1 }];
        Require(chat.IsEmoticonUnlocked(1001), "Owned character sticker remains locked");
        Require(!ChatSession.CanManageGuildChat(PlayerGuildPositionType.Member)
            && ChatSession.CanDeleteGuildPost(PlayerGuildPositionType.Veteran, 101, 101)
            && !ChatSession.CanDeleteGuildPost(PlayerGuildPositionType.Veteran, 202, 101), "Guild management permissions are wrong");
        Require(!ChatSession.CanSortGuildNotes(PlayerGuildPositionType.Member) && !ChatSession.CanSortGuildNotes(PlayerGuildPositionType.Veteran)
            && ChatSession.CanSortGuildNotes(PlayerGuildPositionType.Commander) && ChatSession.CanSortGuildNotes(PlayerGuildPositionType.SubLeader)
            && ChatSession.CanSortGuildNotes(PlayerGuildPositionType.Leader), "Guild-note sorting ignores rank");
        Require(!ChatSession.CanDeleteGuildNote(PlayerGuildPositionType.None, 101, 101)
            && !ChatSession.CanDeleteGuildNote(PlayerGuildPositionType.Member, 101, 101)
            && ChatSession.CanDeleteGuildNote(PlayerGuildPositionType.Veteran, 101, 101)
            && !ChatSession.CanDeleteGuildNote(PlayerGuildPositionType.Veteran, 202, 101)
            && ChatSession.CanDeleteGuildNote(PlayerGuildPositionType.Commander, 202, 101)
            && !ChatSession.CanDeleteGuildNote(PlayerGuildPositionType.Leader, 202, 0), "Guild-note deletion ignores rank, ownership or active player");
        ChatSession.ValidateGuildNote(new string('t', 20), new string('c', 2000), GuildNoteCategoryType.Priority);
        foreach (var (title, content) in new[] { ("", "content"), ("  ", "content"), (new string('t', 21), "content"),
            ("title", ""), ("title", "  \n"), ("title", new string('c', 2001)) })
            await Throws<ArgumentException>(() => { ChatSession.ValidateGuildNote(title, content, GuildNoteCategoryType.Normal); return Task.CompletedTask; });
        foreach (var category in new[] { GuildNoteCategoryType.None, (GuildNoteCategoryType)3 })
            await Throws<ArgumentOutOfRangeException>(() => { ChatSession.ValidateGuildNote("title", "content", category); return Task.CompletedTask; });
        Require(!ChatSession.CanRegisterAnnouncement(PlayerGuildPositionType.Member, Message(101, 1, type: ChatType.Guild), 101)
            && !ChatSession.CanRegisterAnnouncement(PlayerGuildPositionType.Veteran, Message(202, 1, type: ChatType.Guild), 101)
            && ChatSession.CanRegisterAnnouncement(PlayerGuildPositionType.Veteran, Message(101, 1, type: ChatType.Guild), 101), "Announcement registration ignores ownership or rank");
        var noteMessage = Message(101, 9002, "#1#", ChatType.Guild);
        noteMessage.ChatGuildNoteInfo = new() { GuildNoteId = 42, Title = "<img src=x onerror=alert(1)>", Content = "first\nsecond <script>note</script> #1013#" };
        Require(!ChatSession.CanRegisterAnnouncement(PlayerGuildPositionType.Leader, noteMessage, 101), "Guild-note attachments can be registered as ordinary announcements");
        var pageType = typeof(MementoMori.BlazorShared.Pages.Chat);
        Require(!(bool)pageType.GetMethod("IsStickerMessage", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [noteMessage])!,
            "A guild-note attachment with a sticker token is classified as sticker-only");
        var systemNote = new ChatInfo { PlayerId = 0, SystemChatType = SystemChatType.None, ChatGuildNoteInfo = noteMessage.ChatGuildNoteInfo };
        Require(!(bool)pageType.GetMethod("IsSystemMessage", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [systemNote])!,
            "A guild-note attachment with an absent author is classified as a system message");
        Require(sentRequests.Count == 0, "Invalid input reached the hub");
        await chat.SendAsync(ChatType.Block, " hello ");
        Require(sentRequests.Single().ChatType == ChatType.Block && sentRequests[0].Message == "hello", "Send targets the wrong channel or loses text");
        proxy.Send = request => { sentRequests.Add(request); inbound.OnError(ErrorCode.MagicOnionChatLimitOver); return Task.CompletedTask; };
        await Throws<ApiErrorException>(() => chat.SendAsync(ChatType.World, "rejected"));
        Require(sentRequests.Count == 2, "Rejected send was retried");

        inbound.OnReceiveGuildChatLog(new() { GuildChatInfoList = [new() { ChatInfo = guildMessage, CanReact = false, MyChatReactionType = ChatReactionType.Heart, ChatReactionCountMap = new() { [ChatReactionType.Heart] = 1 } }] });
        var reactionRequests = new List<ChatReactionType>();
        var oldAnnouncement = Message(404, 1, "old announcement", ChatType.Guild);
        ReplaceClient(network, "_httpClient", new HttpClient(new Handler(async (request, token) =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/chat/getAnnounceChat")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(MessagePackSerializer.Serialize(new GetAnnounceChatResponse
                {
                    GuildChatInfoList = [new() { RegisterLocalTimestamp = 2, GuildChatInfo = new() { ChatInfo = oldAnnouncement, IsAnnounced = true, MyChatReactionType = ChatReactionType.Heart, ChatReactionCountMap = new() { [ChatReactionType.Heart] = 2 } } }]
                })) };
            Require(request.RequestUri!.AbsolutePath == "/api/chat/reactChat", "Reaction uses the wrong route");
            var requestData = MessagePackSerializer.Deserialize<ReactChatRequest>(await request.Content!.ReadAsByteArrayAsync(token));
            reactionRequests.Add(requestData.ChatReactionType);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(MessagePackSerializer.ConvertFromJson("{}")) };
        })));
        await chat.ReactAsync(guildMessage, ChatReactionType.Heart);
        await chat.ReactAsync(guildMessage, ChatReactionType.Cheers);
        Require(reactionRequests.SequenceEqual([ChatReactionType.None, ChatReactionType.Cheers]), "Cancel must send None; switching must send the newly selected type");
        await chat.RequestAsync<GetAnnounceChatRequest, GetAnnounceChatResponse>(new());
        Require(chat.ReadAnnouncements().Single().GuildChatInfo.ChatReactionCountMap[ChatReactionType.Heart] == 2, "Announcement reactions are missing");
        inbound.OnReactChat(new() { ReactChatInfoList = [new() { ChatIdentityInfo = ChatSession.Identity(oldAnnouncement), ReactPlayerId = 303, ChatReactionType = ChatReactionType.Heart }] });
        Require(chat.ReadAnnouncements().Single().GuildChatInfo.ChatReactionCountMap[ChatReactionType.Heart] == 3, "Live reactions ignore announcements outside recent history");
        await chat.ReactAsync(oldAnnouncement, ChatReactionType.Heart);
        Require(reactionRequests.Last() == ChatReactionType.None, "Old announcements cannot be reacted to or canceled");

        var requests = new List<string>();
        inbound.OnReceiveMessage(new() { ChatInfo = Message(101, 499, "sent on another client", ChatType.Private), OtherPlayerId = 202 });
        Require(chat.Read(ChatType.Private, 202).Messages.Count == 1, "Outgoing private push lacks recipient routing");
        ReplaceClient(network, "_httpClient", new HttpClient(new Handler(async (request, token) =>
        {
            requests.Add(request.RequestUri!.AbsolutePath);
            var body = await request.Content!.ReadAsByteArrayAsync(token);
            byte[] response;
            if (request.RequestUri.AbsolutePath.EndsWith("sendPrivateMessage"))
            {
                var message = MessagePackSerializer.Deserialize<SendPrivateMessageRequest>(body);
                Require(message.TargetPlayerId == 202 && message.Message == "private hello", "Private send lost target or content");
                response = MessagePackSerializer.ConvertFromJson("{}");
            }
            else if (request.RequestUri.AbsolutePath.EndsWith("getPrivateMessage"))
            {
                var history = MessagePackSerializer.Deserialize<GetPrivateMessageRequest>(body);
                Require(history.TargetPlayerId == 202, "Private history uses a different recipient");
                Require(history.LatestTimestamp == 0 && history.OldestTimestamp == 0, "An early private push skips initial history");
                response = MessagePackSerializer.Serialize(new GetPrivateMessageResponse { ChatInfoList = [Message(101, 500, "private hello", ChatType.Private), Message(202, 501, "reply", ChatType.Private)] });
            }
            else if (request.RequestUri.AbsolutePath.EndsWith("getPrivateChatLogPlayer"))
                response = MessagePackSerializer.ConvertFromJson("""{"PrivateChatLogPlayerInfoList":[[false,{"PlayerId":202,"PlayerName":"recipient"},501]]}""");
            else throw new InvalidOperationException("Unexpected chat API " + request.RequestUri.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(response) };
        })));
        await chat.SendAsync(ChatType.Private, "private hello", 202);
        Require(requests.SequenceEqual(["/api/chat/sendPrivateMessage", "/api/chat/getPrivateMessage"]), "Private send must use HTTP and refresh once");
        Require(chat.Read(ChatType.Private, 202).Messages.Count == 3 && chat.Read(ChatType.Private, 203).Messages.Count == 0, "Private conversations are mixed");
        await chat.RefreshContactsAsync();
        inbound.OnNoticePrivateMessage(new() { PlayerId = 202 });
        Require(chat.Read(ChatType.Private, 202).Contacts.Single().ExistUnread, "Private notice is ignored");

        inbound.OnReceiveMessage(new() { ChatInfo = noteMessage });
        inbound.OnReceiveMessage(new() { ChatInfo = Message(8, 9_000, "<script>alert('chat')</script>") });
        Masters.TextResourceTable.Load(MessagePackSerializer.ConvertFromJson("""[{"StringKey":"[ChatTestSystem]","Text":"Castle {0}"},{"StringKey":"[GlobalGvgCastleName21]","Text":"Rula"}]"""));
        var systemMessage = new ChatInfo { PlayerId = 0, ChatType = ChatType.World, LocalTimeStamp = 9001, SystemChatMessageKey = "[ChatTestSystem]", SystemChatMessageArgs = ["[GlobalGvgCastleName21]"] };
        inbound.OnReceiveMessage(new() { ChatInfo = systemMessage });
        auth.Value.Accounts.Add(new AccountInfo { UserId = 1, Name = "offline account" });
        var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
        var accounts = (ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!;
        accounts[1] = new Account { AccountInfo = auth.Value.Accounts[0], Funcs = funcs, NetworkManager = network };
        var services = new ServiceCollection().AddLogging().AddSingleton(manager).AddScoped<AccountSelection>()
            .AddSingleton<IWritableOptions<GameConfig>>(config)
            .AddSingleton(Construct<MementoMori.WebUI.UI.AtlasManager>(config))
            .AddSingleton<IJSRuntime, ChatJsStub>().AddSingleton<NavigationManager, ChatNavigation>()
            .AddSingleton<MementoMori.BlazorShared.IFileSaver, ChatFileSaver>();
        services.AddMudServices();
        Masters.SpecialIconItemTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":2,"CharacterId":109,"IconId":1}]"""));
        var atlas = Construct<MementoMori.WebUI.UI.AtlasManager>(config);
        Require(atlas.GetPlayerIcon(109)!.EndsWith("CHR_000109_00_s.png")
            && atlas.GetPlayerIcon(long.MinValue | 2)!.EndsWith("CHR_000109_00_em_001.png"), "Special player avatar ID is treated as missing or as a character ID");
        await using (var provider = services.BuildServiceProvider())
        await using (var renderer = new HtmlRenderer(provider, NullLoggerFactory.Instance))
        {
            var html = await renderer.Dispatcher.InvokeAsync(async () =>
            {
                var initial = (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Chat>()).ToHtmlString();
                Require(initial.Contains("chat-loading") && !initial.Contains("chat-messages"), "Prerender exposes a channel before browser preferences load");
                var count = requests.Count;
                await renderer.RenderComponentAsync<MudBlazor.MudPopoverProvider>();
                var gacha = (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Gacha>()).ToHtmlString();
                var shop = (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Shop>()).ToHtmlString();
                Require(requests.Count == count && gacha.Contains("mud-progress-linear") && shop.Contains("mud-progress-linear"), "Shop/gacha make game requests during prerender");
                Masters.CharacterTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"JobFlags":1,"NameKey":"offline warrior"}]"""));
                Masters.EquipmentTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"EquipmentLv":180,"NameKey":"offline equipment","BattleParameterChangeInfo":{}}]"""));
                funcs.UserSyncData.UserLevelLinkMemberDtoInfos = [];
                funcs.UserSyncData.UserCharacterDtoInfos = [new() { Guid = "character", CharacterId = 1, Level = 180 }];
                funcs.UserSyncData.UserEquipmentDtoInfos = [new() { Guid = "equipment", CharacterGuid = "character", EquipmentId = 1 }];
                await renderer.RenderComponentAsync<MementoMori.BlazorShared.Components.EquipmentTraining>();
                Require(funcs.TrainingEquipmentGuid == "equipment" && funcs.EquipmentTrainingTargetType == BaseParameterType.Muscle,
                    "Initial training character does not populate equipment and target");
                funcs.UserSyncData.UserCharacterDtoInfos = [];
                funcs.UserSyncData.UserEquipmentDtoInfos = [];
                await renderer.RenderComponentAsync<MementoMori.BlazorShared.Components.EquipmentTraining>();
                Require(string.IsNullOrEmpty(funcs.TrainingEquipmentGuid), "Empty training character retains previous equipment");
                provider.GetRequiredService<AccountSelection>().ChatChannels[1] = ChatType.World;
                return (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Chat>()).ToHtmlString();
            });
            Require(html.Contains("&lt;script&gt;") && !html.Contains("<script>"), "Chat text is interpreted as HTML");
            Require(html.Contains("Castle Rula") && !html.Contains("[GlobalGvgCastleName21]"), "System-message parameters are not localized");
            Require(ChatEmoticons.Ids.Order().SequenceEqual(Enumerable.Range(1, 27).Concat(Enumerable.Range(1001, 14)))
                && ChatEmoticons.TryGetId("#1013#", out var sticker) && sticker == 1013 && ChatEmoticons.TryGetId("#1014#", out _)
                && !ChatEmoticons.TryGetId("#999999#", out _), "5.0 sticker IDs are missing or invalid tokens are accepted");
            Require(ChatEmoticons.Style(1, 100).Contains("emoticons-5.0.0.webp")
                && ChatEmoticons.Style(1, 100).Contains("background-position:-1px -613px")
                && ChatEmoticons.Style(1001, 100).Contains("background-position:-307px -205px")
                && ChatEmoticons.Style(1014, 100).Contains("background-position:-409px -1px"), "5.0 atlas still uses the previous sprite coordinates");
            var guildHtml = await renderer.Dispatcher.InvokeAsync(async () =>
            {
                provider.GetRequiredService<AccountSelection>().ChatChannels[1] = ChatType.Guild;
                return (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Chat>()).ToHtmlString();
            });
            Require(guildHtml.Contains("chat-guild-note"), "Guild-note attachments are hidden");
            Require(WebUtility.HtmlDecode(guildHtml).Contains(noteMessage.ChatGuildNoteInfo.Title)
                && WebUtility.HtmlDecode(guildHtml).Contains(noteMessage.ChatGuildNoteInfo.Content), "Guild-note title/content is missing or parsed as a sticker");
            Require(!guildHtml.Contains("<img src=x") && !guildHtml.Contains("<script>note</script>"), "Guild-note title/content is interpreted as HTML");
            Require((int)Field(chat, "_viewers").GetValue(chat)! == 0, "Prerender opens a live chat connection");
        }

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        proxy.Send = request => { sentRequests.Add(request); started.TrySetResult(); return Task.CompletedTask; };
        var waiting = chat.SendAsync(ChatType.World, "pending");
        await started.Task;
        Require(!waiting.IsCompleted, "Hub return is mistaken for delivery confirmation");
        var queued = chat.SendAsync(ChatType.World, "must not send");
        await chat.ResetAsync();
        await Throws<Exception>(() => waiting);
        await Throws<OperationCanceledException>(() => queued);
        Require(sentRequests.Count == 3, "A queued message was sent after session cancellation");
        inbound.OnReceiveWorldChatLog(new() { ChatInfoList = [Message(8, 88)] });
        Require(chat.Read(ChatType.World).Messages.Count == 0 && chat.Read(ChatType.Private, 202).Contacts.Count == 0, "Late callbacks repopulate a cleared session");
    }
    finally { await client.DisposeAsync(); }
}

static async Task CheckMasterDownload()
{
    var directory = Directory.CreateTempSubdirectory("mementomori-master-check-");
    var previousDirectory = Directory.GetCurrentDirectory();
    try
    {
        Directory.SetCurrentDirectory(directory.FullName);
        Directory.CreateDirectory("Master");
        byte[] old = [0x90];
        await File.WriteAllBytesAsync("Master/TimeServerMB", old);
        var valid = MessagePackSerializer.ConvertFromJson("""[{"Id":1,"DifferenceDateTimeFromUtc":"09:00:00"}]""");
        var catalog = new MasterBookCatalog { MasterBookInfoMap = new()
        {
            ["TimeServerMB"] = new() { Hash = Convert.ToHexString(MD5.HashData(valid)) },
            ["ItemMB"] = new() { Hash = "00000000000000000000000000000000" }
        } };
        var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "4.22.0" });
        using var network = Construct<MementoNetworkManager>(auth, new Writable<GameConfig>(new()), NullLogger<MementoNetworkManager>.Instance);
        ReplaceClient(network, "_httpClient", new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(MessagePackSerializer.Serialize(new GetDataUriResponse { MasterUriFormat = "https://offline.invalid/{0}/{1}" }))
        }))));
        ReplaceClient(network, "_unityHttpClient", new HttpClient(new Handler((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsolutePath.EndsWith("vars.js")
                ? new StringContent("var downloadApk = '/apps/mementomori_4.22.0.apk';")
                : new ByteArrayContent(request.RequestUri.AbsolutePath.EndsWith("master-catalog") ? MessagePackSerializer.Serialize(catalog)
                    : request.RequestUri.AbsolutePath.EndsWith("TimeServerMB") ? valid : [0x90])
        }))));
        var progressEvents = new List<(int Done, int Total, string? Name)>();
        await Throws<InvalidDataException>(() => network.DownloadMasterCatalog(_ => { }, progress: (done, total, name) => progressEvents.Add((done, total, name))));
        Require(progressEvents.Count == 4
            && progressEvents[0] == (0, 2, null)
            && progressEvents[1].Done == 0 && progressEvents[1].Total == 2 && progressEvents[1].Name != null
            && progressEvents[2].Done == 1 && progressEvents[2].Total == 2 && progressEvents[2].Name != null
            && progressEvents[3] == (2, 2, null),
            $"Unexpected master download progress events: {string.Join(", ", progressEvents)}");
        Require(File.ReadAllBytes("Master/TimeServerMB").SequenceEqual(valid), "A valid master file was not published next to a failed one");
        Require(!File.Exists("Master/ItemMB") && !Directory.EnumerateFiles("Master", "*.tmp").Any(), "A rejected download left data or temporary files");
        Require(!MementoNetworkManager.HasUsableMasterData(), "An incomplete master directory was accepted as usable");

        // Up-to-date catalog with unsupported TextResource language: pending.Count == 0 emits (0, 0, null) and downloads nothing.
        var upToDateCatalog = new MasterBookCatalog
        {
            MasterBookInfoMap = new()
            {
                ["TimeServerMB"] = new() { Hash = Convert.ToHexString(MD5.HashData(valid)) },
                ["TextResourceFrFrMB"] = new() { Hash = "11111111111111111111111111111111" }
            }
        };
        var upToDateDownloads = 0;
        ReplaceClient(network, "_unityHttpClient", new HttpClient(new Handler((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("vars.js"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("var downloadApk = '/apps/mementomori_4.22.0.apk';") });
            if (request.RequestUri.AbsolutePath.EndsWith("master-catalog"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(MessagePackSerializer.Serialize(upToDateCatalog)) });
            upToDateDownloads++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(valid) });
        })));
        var zeroEvents = new List<(int Done, int Total, string? Name)>();
        Require(!await network.DownloadMasterCatalog(_ => { }, progress: (d, t, n) => zeroEvents.Add((d, t, n))),
            "Up-to-date catalog reported changes");
        Require(upToDateDownloads == 0 && zeroEvents.Count == 1 && zeroEvents[0] == (0, 0, null),
            $"Expected single (0, 0, null) event with 0 downloads, got downloads={upToDateDownloads} events={string.Join(", ", zeroEvents)}");

        // Pass-1 invalid filename must reject before any download or progress callback fires.
        var badCatalog = new MasterBookCatalog
        {
            MasterBookInfoMap = new()
            {
                ["../EscapeMB"] = new() { Hash = "00000000000000000000000000000000" }
            }
        };
        ReplaceClient(network, "_unityHttpClient", new HttpClient(new Handler((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsolutePath.EndsWith("vars.js")
                ? new StringContent("var downloadApk = '/apps/mementomori_4.22.0.apk';")
                : new ByteArrayContent(MessagePackSerializer.Serialize(badCatalog))
        }))));
        var badEvents = new List<(int Done, int Total, string? Name)>();
        await Throws<InvalidDataException>(() => network.DownloadMasterCatalog(_ => { }, progress: (d, t, n) => badEvents.Add((d, t, n))));
        Require(badEvents.Count == 0, "Invalid filename emitted progress before fast-fail");

        // Mid-download cancellation must clean up temp files and release MasterDownloadLock for subsequent calls.
        using var cancelCts = new CancellationTokenSource();
        var cancelCatalog = new MasterBookCatalog
        {
            MasterBookInfoMap = new()
            {
                ["CharacterMB"] = new() { Hash = Convert.ToHexString(MD5.HashData(valid)) }
            }
        };
        ReplaceClient(network, "_unityHttpClient", new HttpClient(new Handler((request, ct) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("vars.js"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("var downloadApk = '/apps/mementomori_4.22.0.apk';") });
            if (request.RequestUri.AbsolutePath.EndsWith("master-catalog"))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(MessagePackSerializer.Serialize(cancelCatalog)) });
            cancelCts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        })));
        await Throws<OperationCanceledException>(() => network.DownloadMasterCatalog(_ => { }, cancelCts.Token));
        Require(!Directory.EnumerateFiles("Master", "*.tmp").Any(), "Cancelled download left temporary files");
        // Verify lock was released by running an immediate follow-up up-to-date check.
        ReplaceClient(network, "_unityHttpClient", new HttpClient(new Handler((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = request.RequestUri!.AbsolutePath.EndsWith("vars.js")
                ? new StringContent("var downloadApk = '/apps/mementomori_4.22.0.apk';")
                : new ByteArrayContent(MessagePackSerializer.Serialize(upToDateCatalog))
        }))));
        Require(!await network.DownloadMasterCatalog(_ => { }), "MasterDownloadLock remained locked after cancellation");

        // Positive HasUsableMasterData(): once all 8 required master tables exist and parse cleanly, returns true.
        var minimalRow = MessagePackSerializer.ConvertFromJson("""[{"Id":1}]""");
        var minimalText = MessagePackSerializer.ConvertFromJson("""[{"Id":1,"StringKey":"k","Text":"v"}]""");
        foreach (var table in new[] { "CharacterMB", "EquipmentMB", "ItemMB" })
            await File.WriteAllBytesAsync(Path.Combine("Master", table), minimalRow);
        foreach (var table in new[] { "TextResourceJaJpMB", "TextResourceZhTwMB", "TextResourceEnUsMB", "TextResourceKoKrMB" })
            await File.WriteAllBytesAsync(Path.Combine("Master", table), minimalText);
        Require(MementoNetworkManager.HasUsableMasterData(), "Complete valid master directory was rejected by HasUsableMasterData");
    }
    finally { Directory.SetCurrentDirectory(previousDirectory); directory.Delete(true); }
}

static void VerifyLiveMasterDirectory(string masterDir)
{
    var tempDir = Directory.CreateTempSubdirectory("mementomori-verify-master-");
    var prev = Directory.GetCurrentDirectory();
    try
    {
        Directory.CreateSymbolicLink(Path.Combine(tempDir.FullName, "Master"), Path.GetFullPath(masterDir));
        Directory.SetCurrentDirectory(tempDir.FullName);
        Masters.TextResourceTable.SetLanguageType(LanguageType.zhCN);
        var ok = Masters.LoadAllMasters();
        Require(ok, "Masters.LoadAllMasters() returned false on live Master directory");
        Require(Masters.AutoBattleEnemyTable.Count() == 0 && Masters.BossBattleEnemyTable.Count() == 0 && Masters.TowerBattleEnemyTable.Count() == 0,
            "Unused large enemy tables should be skipped during LoadAllMasters");
        Require(Masters.CharacterTable.Count() > 0 && Masters.ItemTable.Count() > 0 && Masters.QuestTable.Count() > 0,
            "Core master tables did not load");
        Require(Masters.LimitedEventTable.Count() > 0 && Masters.LimitedLoginBonusTable.Count() > 0 && Masters.LimitedLoginBonusRewardListTable.Count() > 0,
            "Event/login bonus tables did not load");
        Require(Masters.EmberCollectionTable.Count() > 0 && Masters.FeatureRedirectSettingsTable.Count() > 0,
            "5.4.1 EmberCollectionTable / FeatureRedirectSettingsTable did not load");
        Require(Masters.CharacterTable.GetArray().Any(c => c.ElementType == ElementType.Star),
            "5.4.1 live Master should contain at least one Star-element character");
        var multipleProfiles = Masters.CharacterProfileTable.GetArray().Where(p => p.IsMultipleCharacterDisplay).ToArray();
        Require(multipleProfiles.Any(p => p.Birthdays is { Count: > 1 } && p.SwitchButtonNameKeys is { Count: > 1 }),
            "5.5.0 live Master did not decode multiple-character profile fields");
        var sublevels = Masters.CharacterPotentialTable.GetArray().Where(row => row.CharacterSubLevel > 0).ToArray();
        Require(sublevels.Length > 0, "Character sublevel rows are missing");
        foreach (var row in sublevels)
            Require(Masters.CharacterPotentialTable.GetByLevelAndSubLevel(row.CharacterLevel, row.CharacterSubLevel)?.Id == row.Id,
                $"Character potential lookup missed {row.CharacterLevel}+{row.CharacterSubLevel}");
        Require(Masters.CharacterRankUpMaterialTable.GetArray().Any(m => m.ElementClassification == ElementClassificationType.StarElement && m.MaterialRankItem != null),
            "5.4.1 CharacterRankUpMaterialTable did not decode StarElement MaterialRankItem");
        Require(Masters.TradeShopTabTable.GetArray().Any(t => t.ManualUpdateItem != null),
            "5.4.1 TradeShopTabTable did not decode ManualUpdateItem");
        Require(Masters.TextResourceTable.Get(ElementType.Star) != "[ElementTypeStar]",
            "TextResourceTable did not resolve ElementType.Star");
        Require(Masters.TextResourceTable.Get("[ItemName10]") != "[ItemName10]" && Masters.TextResourceTable.Get("[ItemName6]") != "[ItemName6]",
            "TextResourceZhCnMB did not resolve item names");
        foreach (var itemType in new[] { ItemType.StarMaterial, ItemType.FunctionTicket, ItemType.RecyclePoint })
        {
            var rows = Masters.ItemTable.GetArray().Where(i => i.ItemType == itemType).ToList();
            Require(rows.Count > 0, $"5.4.1 live Master should contain {itemType} rows in ItemTable");
            foreach (var row in rows)
            {
                var name = MementoMori.Ortega.Common.Utils.ItemUtil.GetItemName(row.ItemType, row.ItemId);
                Require(!string.IsNullOrWhiteSpace(name) && name != $"{row.ItemType}:{row.ItemId}" && !name.StartsWith('[')
                        && name != MementoMori.Common.Localization.ResourceStrings.Unknown,
                    $"ItemUtil.GetItemName failed to resolve live {row.ItemType}:{row.ItemId} (got '{name}')");
            }
        }
        Require(Masters.GachaSelectListTable.GetArray().Any(s => s.GachaSelectListType == GachaSelectListType.StarElementTypePickUp && s.CharacterIdList?.Count > 0),
            "5.4.1 live Master should contain GachaSelectListType.StarElementTypePickUp");
        Require(Masters.GachaCaseTable.GetArray().Any(c => c.GachaGroupType == GachaGroupType.Recycle),
            "5.4.1 live Master should contain GachaGroupType.Recycle");
        foreach (var lb in Masters.LimitedLoginBonusTable.GetArray())
            Require(Masters.LimitedLoginBonusRewardListTable.GetById(lb.RewardListId) != null, $"Missing RewardListId {lb.RewardListId} for LimitedLoginBonus {lb.Id}");
        foreach (var ar in Masters.AchieveRankingRewardTable.GetArray())
            Require(!MementoMoriFuncs.FormatAchieveRankingTargetDescription(ar).Contains("{0}"), $"Unformatted placeholder in AchieveRankingReward {ar.Id}");
        Console.WriteLine($"PASS: verified live Master ({Masters.CharacterTable.Count()} characters, {sublevels.Length} character sublevels, {Masters.QuestTable.Count()} quests, {Masters.LimitedEventTable.Count()} limited events, {Masters.EmberCollectionTable.Count()} ember collection tiers, {Masters.FeatureRedirectSettingsTable.Count()} feature redirects, {multipleProfiles.Length} multiple-character profiles; 3 large enemy tables skipped)");
    }
    finally
    {
        Directory.SetCurrentDirectory(prev);
        tempDir.Delete(true);
    }
}

static HttpResponseMessage MsgPackReply<T>(T response, string statusCode = "0")
{
    var msg = new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(MessagePackSerializer.Serialize(response))
    };
    msg.Headers.Add("ortegastatuscode", statusCode);
    return msg;
}

static (MementoNetworkManager Network, MementoMoriFuncs Funcs) CreateOfflineAccount(
    Writable<AuthOption>? auth = null, Writable<GameConfig>? config = null, Writable<PlayersOption>? players = null,
    AccountManager? manager = null, TimeZoneAwareJobRegister? register = null, IServiceProvider? services = null,
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? handler = null)
{
    auth ??= new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "5.2.0" });
    config ??= new Writable<GameConfig>(new() { AutoRequestDelay = 0 });
    players ??= new Writable<PlayersOption>(new());
    manager ??= Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    var network = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    network.TimeManager.SetTimeServerMb(MessagePackSerializer.Deserialize<TimeServerMB>(
        MessagePackSerializer.ConvertFromJson("""{"DifferenceDateTimeFromUtc":"09:00:00"}""")));
    Field(network, "_apiHost").SetValue(network, new Uri("https://offline.invalid/api/"));
    if (handler != null) ReplaceClient(network, "_httpClient", new HttpClient(new Handler(handler)));
    var funcs = Construct<MementoMoriFuncs>(manager!, auth, config, players, register!, services!, NullLogger<MementoMoriFuncs>.Instance);
    funcs.NetworkManager = network;
    return (network, funcs);
}

static async Task Check520ProtocolAndEventPortal()
{
    Require((int)MissionTransitionDestinationType.WebStoreGuidanceGetWebCrystal == 604, "5.2.0 enum WebStoreGuidanceGetWebCrystal value mismatch");

    var portalReq = new GetEventPortalRequest { TransferSpotType = TransferSpotType.EventPortal };
    var portalReqRt = MessagePackSerializer.Deserialize<GetEventPortalRequest>(MessagePackSerializer.Serialize(portalReq));
    Require(portalReqRt.TransferSpotType == TransferSpotType.EventPortal, "GetEventPortalRequest roundtrip failed");

    var portalResp = new GetEventPortalResponse
    {
        EventPortalId = 42,
        InsideEventPortalBannerInfo =
        [
            new EventPortalBannerInfo { IsOpen = true, TransferDetailInfo = new() { TransferSpotType = TransferSpotType.LimitedLoginBonus, NumberInfo1 = 8 } },
            new EventPortalBannerInfo { IsOpen = false, TransferDetailInfo = new() { TransferSpotType = TransferSpotType.LimitedLoginBonus, NumberInfo1 = 99 } }
        ],
        OutsideEventPortalBannerInfo =
        [
            new OutsideEventPortalBannerInfo
            {
                EventGroupId = 1,
                EventPortalBannerInfo = new EventPortalBannerInfo { IsOpen = true, TransferDetailInfo = new() { TransferSpotType = TransferSpotType.EventMission } }
            }
        ],
        EventPortalVideoInfo = new EventPortalVideoInfo { StartTime = "2026-11-20 04:00:00", EndTime = "2026-11-30 03:59:59", TitleTextKey = "[Title]" }
    };
    var portalRespRt = MessagePackSerializer.Deserialize<GetEventPortalResponse>(MessagePackSerializer.Serialize(portalResp));
    Require(portalRespRt.EventPortalId == 42 && portalRespRt.InsideEventPortalBannerInfo.Count == 2 && portalRespRt.OutsideEventPortalBannerInfo.Count == 1,
        "GetEventPortalResponse roundtrip failed");

    // Verify GetLoginBonus discovers EventPortal limited login bonus AND uses RewardListId (7) rather than Id (8).
    Masters.MonthlyLoginBonusTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"RewardListId":10}]"""));
    Masters.MonthlyLoginBonusRewardListTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":10,"DailyRewardList":[],"LoginCountRewardList":[]}]"""));
    Masters.LimitedLoginBonusTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":8,"RewardListId":7,"TitleTextKey":"[LimitedTitle]"}]"""));
    Masters.LimitedLoginBonusRewardListTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":7,"DailyRewardList":[{"Date":1}],"ExistSpecialReward":false}]"""));

    var paths = new List<string>();
    var claimedLimited = new List<(long Id, int Date)>();
    var requestedMissionGroups = new List<MissionGroupType>();
    MementoNetworkManager network = null!;
    MementoMoriFuncs funcs = null!;
    (network, funcs) = CreateOfflineAccount(handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        paths.Add(path);
        if (path.EndsWith("/loginBonus/getMonthlyLoginBonusInfo"))
        {
            var gameDay = (network.TimeManager.ServerNow - TimeSpan.FromHours(4)).Day;
            return MsgPackReply(new GetMonthlyLoginBonusInfoResponse
            {
                MonthlyLoginBonusId = 1,
                ReceivedDailyRewardDayList = [gameDay],
                ReceivedLoginCountRewardDayList = []
            });
        }
        if (path.EndsWith("/eventPortal/getEventPortal")) return MsgPackReply(portalResp);
        if (path.EndsWith("/loginBonus/getLimitedLoginBonusInfo"))
            return MsgPackReply(new GetLimitedLoginBonusInfoResponse { TotalLoginCount = 1, ReceivedDateList = [] });
        if (path.EndsWith("/loginBonus/receiveDailyLimitedLoginBonus"))
        {
            var body = MessagePackSerializer.Deserialize<ReceiveDailyLimitedLoginBonusRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            claimedLimited.Add((body.LimitedLoginBonusId, body.ReceiveDate));
            return MsgPackReply(new ReceiveDailyLimitedLoginBonusResponse { RewardItemList = [] });
        }
        if (path.EndsWith("/guildInfo/getGuildId")) return MsgPackReply(new GetGuildIdResponse { GuildId = 0 });
        if (path.EndsWith("/mission/getMissionInfo"))
        {
            var body = MessagePackSerializer.Deserialize<GetMissionInfoRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            requestedMissionGroups.AddRange(body.TargetMissionGroupList);
            return MsgPackReply(new GetMissionInfoResponse { MissionInfoDict = new() });
        }
        throw new InvalidOperationException($"Unexpected path: {path}");
    });
    using var _n = network;
    using var _f = funcs;
    typeof(MementoMoriFuncs).GetProperty(nameof(MementoMoriFuncs.Mypage))!.SetValue(funcs, new GetMypageResponse
    {
        MypageInfo = new DisplayMypageInfo
        {
            MypageIconInfos = [new MypageIconInfo { TransferDetailInfo = new TransferDetailInfo { TransferSpotType = TransferSpotType.EventPortal } }]
        }
    });

    await funcs.GetLoginBonus();
    Require(claimedLimited.SequenceEqual([(8L, 1)]), "EventPortal limited login bonus was not discovered or failed RewardListId lookup");
    Require(paths.Count(p => p.EndsWith("/loginBonus/getMonthlyLoginBonusInfo")) == 1, "Redundant GetMonthlyLoginBonusInfo calls when nothing was claimed");

    await funcs.GetMissionInfo();
    Require(requestedMissionGroups.Contains(MissionGroupType.Limited), "EventPortal EventMission group was not added to GetMissionInfo");

    // Verify AchieveRankingRewardMB {0} placeholder formatting
    Masters.TextResourceTable.SetLanguageType(LanguageType.enUS);
    Masters.TextResourceTable.Load(MessagePackSerializer.ConvertFromJson("""[{"StringKey":"[RankBP]","Text":"Reach {0} BP"},{"StringKey":"[RankStage]","Text":"Clear {0}"}]"""));
    Masters.QuestTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":100,"Memo":"10-12"}]"""));
    var bpMb = MessagePackSerializer.Deserialize<AchieveRankingRewardMB>(
        MessagePackSerializer.ConvertFromJson("""{"Id":1,"RankingDataType":1,"RequireValue":123456,"AchieveTargetDescriptionKey":"[RankBP]"}"""));
    var stageMb = MessagePackSerializer.Deserialize<AchieveRankingRewardMB>(
        MessagePackSerializer.ConvertFromJson("""{"Id":2,"RankingDataType":3,"RequireValue":100,"AchieveTargetDescriptionKey":"[RankStage]"}"""));
    Require(MementoMoriFuncs.FormatAchieveRankingTargetDescription(bpMb) == "Reach 123,456 BP", "BattlePower AchieveRankingReward formatting failed");
    Require(MementoMoriFuncs.FormatAchieveRankingTargetDescription(stageMb) == "Clear 10-12", "MainQuest AchieveRankingReward formatting failed");
}

static async Task CheckMultiAccountVersionAndAutoLogin()
{
    var sharedVersionField = typeof(MementoNetworkManager).GetField("_sharedAppVersion", BindingFlags.Static | BindingFlags.NonPublic)!;
    var previousSharedVersion = sharedVersionField.GetValue(null);
    try
    {
        sharedVersionField.SetValue(null, null);
        using var handler = new MeMoriHttpClientHandler();
        Require(handler.AppVersion == "", "MeMoriHttpClientHandler.AppVersion did not initialize to empty string");

        var auth = new Writable<AuthOption>(new()
        {
            AuthUrl = "https://offline.invalid/api/",
            AppVersion = "5.1.1",
            Accounts = [new AccountInfo { UserId = 10, ClientKey = "ck", AutoLogin = true, AutoLoginWorldId = 1001 }]
        });
        var config = new Writable<GameConfig>(new() { AutoRequestDelay = 0 });
        using var net1 = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
        using var net2 = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);

        ReplaceClient(net1, "_httpClient", new HttpClient(new Handler((_, _) =>
            Task.FromResult(MsgPackReply(new GetDataUriResponse { AppAssetVersionInfo = new AppAssetVersionInfo { Version = "5.2.0" } })))));
        await net1.Initialize();
        Require(net1.MoriHttpClientHandler.AppVersion == "5.2.0", "Initialize did not update account 1 AppVersion");

        string? seenLoginVersion = null;
        ReplaceClient(net2, "_httpClient", new HttpClient(new Handler(async (req, ct) =>
        {
            var login = MessagePackSerializer.Deserialize<LoginRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            seenLoginVersion = login.AppVersion;
            return MsgPackReply(new LoginResponse { PlayerDataInfoList = [] });
        })));
        await net2.GetPlayerDataInfoList(new LoginRequest { UserId = 20, ClientKey = "ck2", AppVersion = "5.1.1" });
        Require(net2.MoriHttpClientHandler.AppVersion == "5.2.0" && seenLoginVersion == "5.2.0",
            "Shared AppVersion did not propagate to second account");

        // Listing characters must wait for an in-progress login and reuse its result.
        Masters.TimeServerTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"DifferenceDateTimeFromUtc":"09:00:00"}]"""));
        Masters.OpenContentTable.Load(MessagePackSerializer.ConvertFromJson("""[]"""));
        var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
        var factory = new StdSchedulerFactory();
        var scheduler = await factory.GetScheduler();
        try
        {
            var register = Construct<TimeZoneAwareJobRegister>(manager, config, factory, NullLogger<TimeZoneAwareJobRegister>.Instance);
            var authLoginCalls = 0;
            var blockOnAuthCall = 0;
            var authStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseAuth = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var failNextAuth = false;
            var paths = new List<string>();
            var clientKeys = new List<string?>();
            var (net3, funcs) = CreateOfflineAccount(auth, config, manager: manager, register: register, handler: async (req, token) =>
            {
                var p = req.RequestUri!.AbsolutePath;
                paths.Add(p);
                if (p.EndsWith("/auth/login"))
                {
                    authLoginCalls++;
                    var login = MessagePackSerializer.Deserialize<LoginRequest>(await req.Content!.ReadAsByteArrayAsync(token));
                    clientKeys.Add(login.ClientKey);
                    if (authLoginCalls == blockOnAuthCall)
                    {
                        authStarted.TrySetResult();
                        await releaseAuth.Task.WaitAsync(token);
                    }
                    if (failNextAuth)
                    {
                        failNextAuth = false;
                        throw new IOException("Offline character-list failure");
                    }
                    return MsgPackReply(new LoginResponse
                    {
                        PlayerDataInfoList = [new PlayerDataInfo { WorldId = 1001, PlayerId = login.ClientKey == "replacement-key" ? 1000 : 999, Password = "pw", Name = "Hero", PlayerRank = 100 }]
                    });
                }
                if (p.EndsWith("/auth/getServerHost"))
                    return MsgPackReply(new GetServerHostResponse { ApiHost = "https://offline.invalid/api/", MagicOnionHost = "offline.invalid", MagicOnionPort = 443 });
                if (p.EndsWith("/user/loginPlayer"))
                    return MsgPackReply(new LoginPlayerResponse { AuthTokenOfMagicOnion = "tok" });
                if (p.EndsWith("/user/getUserData"))
                    return MsgPackReply(new GetUserDataResponse { UserSyncData = new UserSyncData { UserStatusDtoInfo = new() { PlayerId = 999, Name = "Hero", Rank = 100 } } });
                if (p.EndsWith("/user/getMypage"))
                    return MsgPackReply(new GetMypageResponse { MypageInfo = new() { MypageIconInfos = [] } });
                if (p.EndsWith("/guildInfo/getGuildId"))
                    return MsgPackReply(new GetGuildIdResponse { GuildId = 0 });
                if (p.EndsWith("/mission/getMissionInfo"))
                    return MsgPackReply(new GetMissionInfoResponse { MissionInfoDict = new() });
                throw new InvalidOperationException($"Unexpected AutoLogin path: {p}");
            });
            using var _n3 = net3;
            using var _f3 = funcs;
            funcs.UserId = 10;
            var accounts = (ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!;
            accounts[10] = new Account { AccountInfo = auth.Value.Accounts[0], NetworkManager = net3, Funcs = funcs };
            var timeout = TimeSpan.FromSeconds(3);
            var pending = new List<Task>();
            void BlockNextAuth()
            {
                blockOnAuthCall = authLoginCalls + 1;
                authStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                releaseAuth = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            try
            {
                foreach (var selectWorld in new[] { false, true })
                {
                    paths.Clear();
                    var before = authLoginCalls;
                    BlockNextAuth();
                    var login = selectWorld
                        ? funcs.Login(new PlayerDataInfo { WorldId = 1001, PlayerId = 999, Name = "Hero", PlayerRank = 100 })
                        : funcs.AutoLogin(manual: true);
                    pending.Add(login);
                    await authStarted.Task.WaitAsync(timeout);
                    var listing = funcs.GetPlayerDataInfo();
                    pending.Add(listing);
                    Require(!listing.IsCompleted, "Character listing did not wait for the account login");
                    releaseAuth.TrySetResult();
                    await Task.WhenAll(login, listing).WaitAsync(timeout);
                    Require(funcs.LoginOk && (await listing) is [{ PlayerId: 999 }], "Concurrent character listing broke the account login or returned another player");
                    Require(authLoginCalls == before + 1 && paths.SequenceEqual([
                        "/api/auth/login", "/api/auth/getServerHost", "/api/user/loginPlayer", "/api/user/getUserData",
                        "/api/user/getMypage", "/api/guildInfo/getGuildId", "/api/mission/getMissionInfo"]),
                        $"Character listing inserted another auth/login during {(selectWorld ? "world selection" : "automatic login")}: {string.Join(", ", paths)}");
                }

                // A cache hit should remain immediate even while the account is running another action.
                var chat = funcs.Chat; // Seed the existing chat state without attaching a viewer or opening a connection.
                Field(chat, "_connected").SetValue(chat, true);
                Field(chat, "_playerId").SetValue(chat, 999L);
                var releaseWork = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var work = funcs.ExecuteQuickAction(async (_, token) => await releaseWork.Task.WaitAsync(token));
                pending.Add(work);
                try
                {
                    var before = authLoginCalls;
                    var cached = funcs.GetPlayerDataInfo();
                    pending.Add(cached);
                    Require(funcs.IsQuickActionExecuting && cached.IsCompletedSuccessfully
                        && (await cached) is [{ PlayerId: 999 }] && authLoginCalls == before
                        && funcs.LoginOk && chat.Read(ChatType.World) is { Connected: true, PlayerId: 999 },
                        "Reading cached characters waited for an action, repeated auth/login or changed the live session");
                }
                finally { releaseWork.TrySetResult(); await work.WaitAsync(timeout); }

                // A real auth/login invalidates the world session before its response, even if no world is selected.
                BlockNextAuth();
                var refreshed = funcs.GetPlayerDataInfo(forceRefresh: true);
                pending.Add(refreshed);
                await authStarted.Task.WaitAsync(timeout);
                Require(!funcs.LoginOk && chat.Read(ChatType.World) is { Connected: false, PlayerId: 0 },
                    "Character refresh retained the old world login or chat while authentication was pending");
                releaseAuth.TrySetResult();
                var refreshedPlayers = await refreshed.WaitAsync(timeout);
                Require(refreshedPlayers is [{ PlayerId: 999 }] && !funcs.LoginOk,
                    "Listing characters restored the world login without selecting a world");
                var relogin = funcs.Login(refreshedPlayers.Single());
                pending.Add(relogin);
                await relogin.WaitAsync(timeout);
                Require(funcs.LoginOk, "Selecting a world after character refresh did not restore login");

                failNextAuth = true;
                var failed = funcs.GetPlayerDataInfo(forceRefresh: true);
                pending.Add(failed);
                await Throws<IOException>(() => failed.WaitAsync(timeout));
                Require(!funcs.IsQuickActionExecuting && !funcs.LoginOk,
                    "A failed character-list request kept the account busy or retained the old world session");
                var loginAfterFailure = funcs.Login(refreshedPlayers.Single());
                pending.Add(loginAfterFailure);
                await loginAfterFailure.WaitAsync(timeout);
                Require(funcs.LoginOk, "Login did not recover after a failed character refresh");

                BlockNextAuth();
                var cancelled = funcs.GetPlayerDataInfo(forceRefresh: true);
                pending.Add(cancelled);
                await authStarted.Task.WaitAsync(timeout);
                Require(!funcs.LoginOk, "A pending character refresh retained the old world session before cancellation");
                funcs.CancelQuickAction();
                await Throws<OperationCanceledException>(() => cancelled.WaitAsync(timeout));
                Require(!funcs.IsQuickActionExecuting && !funcs.LoginOk,
                    "A cancelled character-list request kept the account busy or restored the old world session");
                releaseAuth.TrySetResult();
                var recovered = funcs.GetPlayerDataInfo(forceRefresh: true);
                pending.Add(recovered);
                Require((await recovered.WaitAsync(timeout)) is [{ PlayerId: 999 }] && !funcs.LoginOk,
                    "Character listing did not recover after cancellation or restored login without selecting a world");

                // Editing the same AccountInfo during an in-flight request must not relabel its old-key response.
                var beforeKeyChange = authLoginCalls;
                BlockNextAuth();
                var oldKeyResponse = funcs.GetPlayerDataInfo(forceRefresh: true);
                pending.Add(oldKeyResponse);
                await authStarted.Task.WaitAsync(timeout);
                auth.Value.Accounts[0].ClientKey = "replacement-key";
                releaseAuth.TrySetResult();
                Require((await oldKeyResponse.WaitAsync(timeout)) is [{ PlayerId: 999 }] && !funcs.LoginOk,
                    "The pending request did not use its original client key or retained the old world session");
                funcs.LoginOk = true; // Exercise cache validation independently of session status.
                var changedKeyResponse = funcs.GetPlayerDataInfo();
                pending.Add(changedKeyResponse);
                Require((await changedKeyResponse.WaitAsync(timeout)) is [{ PlayerId: 1000 }]
                    && authLoginCalls == beforeKeyChange + 2 && clientKeys.TakeLast(2).SequenceEqual(["ck", "replacement-key"])
                    && !funcs.LoginOk,
                    "An old response was cached with edited credentials, or refreshing with the new key retained the world session");
            }
            finally
            {
                releaseAuth.TrySetResult();
                funcs.CancelQuickAction();
                try { await Task.WhenAll(pending).WaitAsync(timeout); }
                catch (Exception) { /* Observe injected failures and release blocked requests on assertion failures. */ }
            }
        }
        finally { await scheduler.Shutdown(); }
    }
    finally
    {
        sharedVersionField.SetValue(null, previousSharedVersion);
    }
}

static async Task CheckShopRulesAndDedup()
{
    var boughtIds = new List<long>();
    var config = new Writable<GameConfig>(new()
    {
        AutoRequestDelay = 0,
        Shop = new GameConfig.ShopConfig
        {
            AutoBuyItems =
            [
                new GameConfig.ShopAutoBuyItem { ShopTabId = 1, BuyItem = new UserItem { ItemType = ItemType.EquipmentRarityCrystal, ItemId = 1, ItemCount = 5 }, MinDiscountPercent = 20 },
                new GameConfig.ShopAutoBuyItem { ShopTabId = 1, ConsumeItem = new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 0 }, MinDiscountPercent = 0 }
            ]
        }
    });
    var (network, funcs) = CreateOfflineAccount(config: config, handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/tradeShop/getList"))
            return MsgPackReply(new MementoMori.Ortega.Share.Data.ApiInterface.TradeShop.GetListResponse
            {
                TradeShopTabInfoList =
                [
                    new TradeShopTabInfo
                    {
                        TradeShopTabId = 1,
                        TradeShopItems =
                        [
                            // 0% off gold crystal: must NOT be shadowed by 20% crystal rule; should match gold rule!
                            new TradeShopItem
                            {
                                TradeShopItemId = 101, SalePercent = 0, LimitTradeCount = 1,
                                GiveItem = new UserItem { ItemType = ItemType.EquipmentRarityCrystal, ItemId = 1, ItemCount = 5 },
                                ConsumeItem1 = new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 1000 }
                            },
                            // 10% off diamond crystal: neither rule matches (discount < 20 and not gold)
                            new TradeShopItem
                            {
                                TradeShopItemId = 102, SalePercent = 10, LimitTradeCount = 1,
                                GiveItem = new UserItem { ItemType = ItemType.EquipmentRarityCrystal, ItemId = 1, ItemCount = 5 },
                                ConsumeItem1 = new UserItem { ItemType = ItemType.CurrencyFree, ItemId = 1, ItemCount = 100 }
                            },
                            // Free item
                            new TradeShopItem
                            {
                                TradeShopItemId = 103, SalePercent = 0, LimitTradeCount = 1,
                                GiveItem = new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 500 },
                                ConsumeItem1 = null
                            }
                        ]
                    }
                ]
            });
        if (path.EndsWith("/weeklyTopics/getWeeklyTopicsInfo"))
            return MsgPackReply(new GetWeeklyTopicsInfoResponse { ShopData = null });
        if (path.EndsWith("/tradeShop/buyItem"))
        {
            var body = MessagePackSerializer.Deserialize<BuyItemRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            boughtIds.AddRange(body.TradeShopItemInfos.Select(x => x.TradeShopItemId));
            return MsgPackReply(new BuyItemResponse { UserSyncData = new UserSyncData { GivenItemCountInfoList = [] } });
        }
        throw new InvalidOperationException($"Unexpected shop path: {path}");
    });
    using var _n = network;
    using var _f = funcs;
    funcs.UserSyncData.UserItemDtoInfo =
    [
        new UserItemDtoInfo { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 100000 },
        new UserItemDtoInfo { ItemType = ItemType.CurrencyFree, ItemId = 1, ItemCount = 10000 }
    ];

    await funcs.AutoBuyShopItem();
    Require(boughtIds.SequenceEqual([101L, 103L]), $"Shop multi-rule matching failed, bought: [{string.Join(",", boughtIds)}]");

    // Empty rules still claim free items
    boughtIds.Clear();
    config.Value.Shop.AutoBuyItems.Clear();
    await funcs.AutoBuyShopItem();
    Require(boughtIds.SequenceEqual([103L]), "Empty AutoBuyItems skipped free shop item");

    // Verify Shop.MatchesAutoBuyRule dedup handles all 3 rule shapes without cross-clobbering
    var buyOnly = new GameConfig.ShopAutoBuyItem { ShopTabId = 1, BuyItem = new UserItem { ItemType = ItemType.EquipmentRarityCrystal, ItemId = 1, ItemCount = 5 } };
    var bothRule = new GameConfig.ShopAutoBuyItem { ShopTabId = 1, BuyItem = new UserItem { ItemType = ItemType.EquipmentRarityCrystal, ItemId = 1, ItemCount = 5 }, ConsumeItem = new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 100 } };
    var consumeOnly = new GameConfig.ShopAutoBuyItem { ShopTabId = 1, ConsumeItem = new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 0 } };
    Require(!MementoMori.BlazorShared.Pages.Shop.MatchesAutoBuyRule(buyOnly, 1, bothRule.BuyItem, bothRule.ConsumeItem),
        "Buy+Consume rule incorrectly clobbered Buy-only rule");
    Require(MementoMori.BlazorShared.Pages.Shop.MatchesAutoBuyRule(bothRule, 1, bothRule.BuyItem, bothRule.ConsumeItem),
        "Identical Buy+Consume rule failed to deduplicate");
    Require(MementoMori.BlazorShared.Pages.Shop.MatchesAutoBuyRule(consumeOnly, 1, null, new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 0 }),
        "Identical Consume-only rule failed to deduplicate");

    // Shop AutoBuy BuyItem select must distinguish same item type/id with different ItemCount (e.g. guild shop x20 vs x30)
    var countComparer = new MementoMori.BlazorShared.Pages.Shop.UserItemWithCountComparer();
    var rune20 = new UserItem { ItemType = ItemType.ExchangePlaceItem, ItemId = 4, ItemCount = 20 };
    var rune30 = new UserItem { ItemType = ItemType.ExchangePlaceItem, ItemId = 4, ItemCount = 30 };
    var rune30Copy = new UserItem { ItemType = ItemType.ExchangePlaceItem, ItemId = 4, ItemCount = 30 };
    Require(!countComparer.Equals(rune20, rune30), "UserItemWithCountComparer collapsed distinct ItemCount tiers");
    Require(countComparer.Equals(rune30, rune30Copy) && countComparer.GetHashCode(rune30) == countComparer.GetHashCode(rune30Copy),
        "UserItemWithCountComparer failed equal check for identical ItemCount");
}

static async Task CheckGuildTowerSafety()
{
    Masters.GuildTowerEventTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"EventNo":1,"StartTime":"2020-01-01 00:00:00","EndTime":"2099-01-01 00:00:00"}]"""));
    Masters.GuildTowerFloorTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":10,"EventNo":1,"FloorCount":1,"SelectableDifficultyList":[1,2],"FloorRewardList":[]}]"""));
    Masters.GuildTowerReinforcementJobLevelTable.Load(MessagePackSerializer.ConvertFromJson(
        $$"""[{"Id":1,"EventNo":1,"JobFlags":1,"Level":1,"RequiredMaterialList":[{"ItemType":{{(int)ItemType.Gold}},"ItemId":1,"ItemCount":10}]},{"Id":2,"EventNo":1,"JobFlags":1,"Level":2,"RequiredMaterialList":[{"ItemType":{{(int)ItemType.FriendPoint}},"ItemId":1,"ItemCount":5}]}]"""));
    Masters.CharacterTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"JobFlags":1,"RarityFlags":1,"NameKey":"[C1]","InitialBattleParameter":{},"BaseParameterCoefficient":{}}]"""));
    Masters.CharacterPotentialTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"CharacterLevel":100,"CharacterSubLevel":0,"TotalBaseParameter":1000}]"""));
    Masters.CharacterPotentialCoefficientTable.Load(MessagePackSerializer.ConvertFromJson(
        $$"""[{"Id":1,"InitialRarityFlags":{{(int)CharacterRarityFlags.N}},"RarityFlags":{{(int)CharacterRarityFlags.SSR}},"RarityCoefficientInfo":{} }]"""));
    Masters.PlayerRankTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":50,"Rank":50}]"""));

    var players = new Writable<PlayersOption>(new()
    {
        [999] = new PlayerOption
        {
            PlayerId = 999,
            GuildTower = new GuildTowerOption { AutoEntry = false, AutoChallenge = true, AutoChallengeRetryCount = 1, AutoReinforcement = true, AutoReceiveReward = false }
        }
    });
    var battleCalls = 0;
    var reinforcedLevels = new List<(int Level, ItemType ItemType)>();
    var (network, funcs) = CreateOfflineAccount(players: players, handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/guildInfo/getGuildId")) return MsgPackReply(new GetGuildIdResponse { GuildId = 7 });
        if (path.EndsWith("/guildTower/getGuildTowerInfo"))
            return MsgPackReply(new GetGuildTowerInfoResponse
            {
                IsAlreadyEntryToday = true, TodayWinCount = 0, CurrentFloorMBId = 10,
                GuildTowerEntryCharacterList = [new MementoMori.Ortega.Share.Data.GuildTower.GuildTowerEntryCharacter { CharacterGuid = "c1", TodayUseCount = 0 }],
                ReinforcementJobDataList = [new MementoMori.Ortega.Share.Data.GuildTower.GuildTowerReinforcementJobData { JobFlags = JobFlags.Warrior, Level = 1, ConsumedMaterialItemList = [] }]
            });
        if (path.EndsWith("/guildTower/battle"))
        {
            battleCalls++;
            return MsgPackReply(new MementoMori.Ortega.Share.Data.ApiInterface.GuildTower.BattleResponse
            {
                BattleResult = new MementoMori.Ortega.Share.Data.Battle.Result.BattleResult
                {
                    SimulationResult = new MementoMori.Ortega.Share.Data.Battle.Result.BattleSimulationResult
                    {
                        BattleEndInfo = new MementoMori.Ortega.Share.Data.Battle.Result.BattleEndInfo { WinGroupType = BattleFieldCharacterGroupType.Receiver }
                    }
                },
                BattleRewardResult = new MementoMori.Ortega.Share.Data.Battle.Result.BattleRewardResult { DropItemList = [], FixedItemList = [] }
            });
        }
        if (path.EndsWith("/guildTower/getReinforcementJobData"))
            return MsgPackReply(new GetReinforcementJobDataResponse
            {
                ReinforcementJobDataList = [new MementoMori.Ortega.Share.Data.GuildTower.GuildTowerReinforcementJobData { JobFlags = JobFlags.Warrior, Level = 1, ConsumedMaterialItemList = [] }]
            });
        if (path.EndsWith("/guildTower/reinforceJob"))
        {
            var body = MessagePackSerializer.Deserialize<ReinforceJobRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            reinforcedLevels.Add((body.Level, body.MaterialItemList[0].ItemType));
            return MsgPackReply(new ReinforceJobResponse
            {
                ReinforcementJobData = new MementoMori.Ortega.Share.Data.GuildTower.GuildTowerReinforcementJobData { JobFlags = JobFlags.Warrior, Level = body.Level + 1, ConsumedMaterialItemList = [] }
            });
        }
        throw new InvalidOperationException($"Unexpected GuildTower path: {path}");
    });
    using var _n = network;
    using var _f = funcs;
    network.PlayerId = 999;
    funcs.UserId = 10;
    funcs.UserSyncData.UserStatusDtoInfo = new() { PlayerId = 999, Rank = 50 };
    funcs.UserSyncData.UserCharacterDtoInfos = [new() { Guid = "c1", CharacterId = 1, Level = 100, RarityFlags = CharacterRarityFlags.SSR }];
    funcs.UserSyncData.UserCharacterCollectionDtoInfos = [];
    funcs.UserSyncData.UserEquipmentDtoInfos = [];
    funcs.UserSyncData.UserItemDtoInfo =
    [
        new() { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 10 },
        new() { ItemType = ItemType.FriendPoint, ItemId = 1, ItemCount = 5 }
    ];

    // BattlePowerCalculatorUtil uses Services.Get<AccountManager>() when scoring characters
    var auth = new Writable<AuthOption>(new() { Accounts = [new AccountInfo { UserId = 10 }] });
    var cfg = new Writable<GameConfig>(new());
    var am = Construct<AccountManager>(auth, cfg, NullLogger<AccountManager>.Instance);
    ((ConcurrentDictionary<long, Account>)Field(am, "_accounts").GetValue(am)!)[10] = new Account { Funcs = funcs, NetworkManager = network };
    var servicesField = typeof(MementoMori.Common.Services).GetField("_serviceProvider", BindingFlags.Static | BindingFlags.NonPublic)!;
    var prevServices = servicesField.GetValue(null) as IServiceProvider;
    using var sp = new ServiceCollection().AddSingleton(am).BuildServiceProvider();
    MementoMori.Common.Services.Setup(sp);
    try
    {
        await funcs.AutoGuildTower();
        Require(battleCalls == 2, $"Unwinnable GuildTower floor ran {battleCalls} battles instead of breaking after 2 difficulties");
        Require(reinforcedLevels.SequenceEqual([(1, ItemType.Gold), (2, ItemType.FriendPoint)]),
            $"GuildTower reinforcement did not advance across levels: {string.Join(", ", reinforcedLevels)}");
    }
    finally
    {
        servicesField.SetValue(null, prevServices);
    }
}

static async Task CheckDungeonBattleFixes()
{
    // 1. Error inside AutoDungeonBattle propagates to JobRuns.Error (no longer swallowed)
    var (network, funcs) = CreateOfflineAccount(handler: (_, _) =>
    {
        var resp = MsgPackReply(new ApiErrorResponse { ErrorCode = ErrorCode.DungeonBattleNotOpen }, statusCode: "1");
        return Task.FromResult(resp);
    });
    using var _n = network;
    using var _f = funcs;
    funcs.LoginOk = true;
    Field(funcs, "_loginGameDay").SetValue(funcs, (network.TimeManager.ServerNow - TimeSpan.FromHours(4) - TimeSpan.FromMinutes(5)).Date);
    await funcs.ExecuteScheduledJob(funcs.AutoDungeonBattle, CancellationToken.None, jobName: "dungeon");
    Require(funcs.JobRuns["dungeon"] is { Error: not null, FinishedAt: not null }, "Dungeon error was swallowed instead of failing JobRuns");

    // 2. Cleared dungeon does NOT remove equipment even with AutoRemoveEquipment=true + event open,
    //    and non-event battle nodes skip GetBattleGridDataRequest, and PreferTreasureChest toggles path choice.
    Masters.DungeonBattleGridTable.Load(MessagePackSerializer.ConvertFromJson(
        $$"""[{"Id":1,"DungeonGridType":{{(int)DungeonBattleGridType.Start}}},{"Id":2,"DungeonGridType":{{(int)DungeonBattleGridType.TreasureChest}}},{"Id":3,"DungeonGridType":{{(int)DungeonBattleGridType.BattleNormal}}}]"""));

    var removedEquip = false;
    var gridDataCalls = 0;
    var selectedGridGuids = new List<string>();
    var cleared = true;
    var cfg = new Writable<GameConfig>(new()
    {
        AutoRequestDelay = 0,
        DungeonBattle = new GameConfig.DungeonBattleConfig { AutoRemoveEquipment = true, PreferTreasureChest = true }
    });
    MementoNetworkManager network2 = null!;
    MementoMoriFuncs funcs2 = null!;
    (network2, funcs2) = CreateOfflineAccount(config: cfg, handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/badge/getCompetitionInfo"))
            return MsgPackReply(new GetCompetitionInfoResponse { IsDungeonBattleEventOpen = true });
        if (path.EndsWith("/equipment/removeEquipment"))
        {
            removedEquip = true;
            return MsgPackReply(new MementoMori.Ortega.Share.Data.ApiInterface.Equipment.RemoveEquipmentResponse());
        }
        if (path.EndsWith("/dungeonBattle/getBattleGridData"))
        {
            gridDataCalls++;
            return MsgPackReply(new GetBattleGridDataResponse { NormalRewardItemList = [] });
        }
        if (path.EndsWith("/dungeonBattle/selectGrid"))
        {
            var body = MessagePackSerializer.Deserialize<SelectGridRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            selectedGridGuids.Add(body.DungeonGridGuid);
            funcs2.CancelQuickAction(); // stop after verifying first choice
            return MsgPackReply(new SelectGridResponse());
        }
        if (path.EndsWith("/dungeonBattle/getDungeonBattleInfo"))
        {
            // Minimal 11-row map (Y=0..10): Y=0 start, Y=1 has chest (X=0) and normal battle (X=1), Y=2..10 single nodes converging
            var grids = new List<DungeonBattleGrid>
            {
                new() { DungeonGridGuid = "start", DungeonGridId = 1, X = 0, Y = 0 },
                new() { DungeonGridGuid = "chest", DungeonGridId = 2, X = 0, Y = 1 },
                new() { DungeonGridGuid = "battle", DungeonGridId = 3, X = 1, Y = 1 }
            };
            for (var y = 2; y <= 10; y++)
                grids.Add(new() { DungeonGridGuid = $"g{y}", DungeonGridId = 3, X = 0, Y = y });
            return MsgPackReply(new GetDungeonBattleInfoResponse
            {
                CurrentTermId = 1,
                CurrentDungeonBattleLayer = new DungeonBattleLayer { LayerCount = 1, DungeonGrids = grids },
                GridBattlePowerDict = new(),
                UserDungeonBattleCharacterDtoInfos = [],
                UserDungeonDtoInfo = new UserDungeonBattleDtoInfo
                {
                    CurrentGridGuid = "start",
                    CurrentGridState = DungeonBattleGridState.Done,
                    DoneRewardClearLayers = cleared ? [1, 2, 3] : [],
                    RelicIds = []
                }
            });
        }
        throw new InvalidOperationException($"Unexpected dungeon path: {path}");
    });
    using var _n2 = network2;
    using var _f2 = funcs2;
    funcs2.LoginOk = true;
    funcs2.IsNotClearDungeonBattleMap = false;
    funcs2.UserSyncData.UserEquipmentDtoInfos = [new() { Guid = "e1", CharacterGuid = "c1", EquipmentId = 1 }];
    await funcs2.AutoDungeonBattle();
    Require(!removedEquip, "Already-cleared dungeon still stripped character equipment");

    // Now test PreferTreasureChest = true vs false and zero GetBattleGridData calls for normal battles
    cleared = false;
    cfg.Value.DungeonBattle.AutoRemoveEquipment = false;
    cfg.Value.DungeonBattle.PreferTreasureChest = true;
    await funcs2.AutoDungeonBattle();
    Require(selectedGridGuids.LastOrDefault() == "chest", "PreferTreasureChest=true did not pick TreasureChest grid");
    Require(gridDataCalls == 0, $"Non-event battles triggered {gridDataCalls} GetBattleGridData requests");

    cfg.Value.DungeonBattle.PreferTreasureChest = false;
    await funcs2.AutoDungeonBattle();
    Require(selectedGridGuids.LastOrDefault() == "battle", "PreferTreasureChest=false did not pick BattleNormal grid");

    // 3. Incomplete state must stop before an action. Exercise regular and reinforcement rewards separately.
    Masters.DungeonBattleGridTable.Load(MessagePackSerializer.ConvertFromJson($$"""
        [{"Id":3,"DungeonGridType":{{(int)DungeonBattleGridType.BattleNormal}}},
         {"Id":4,"DungeonGridType":{{(int)DungeonBattleGridType.BattleAndRelicReinforce}}}]
        """));
    Masters.DungeonBattleRelicTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":5,"ReinforceFrom":0},{"Id":6,"ReinforceFrom":5},{"Id":8,"ReinforceFrom":7}]
        """));
    var guardConfig = new Writable<GameConfig>(new()
    {
        DungeonBattle = new GameConfig.DungeonBattleConfig { MaxUseRecoveryItem = 1 },
        DungeonBattleRelicSort = [new() { Id = 0 }, new() { Id = 7 }]
    });
    var guardAuth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "5.2.0" });
    var guardManager = Construct<AccountManager>(guardAuth, guardConfig, NullLogger<AccountManager>.Instance);
    var guardAccounts = (ConcurrentDictionary<long, Account>)Field(guardManager, "_accounts").GetValue(guardManager)!;
    var servicesField = typeof(MementoMori.Common.Services).GetField("_serviceProvider", BindingFlags.Static | BindingFlags.NonPublic)!;
    var previousServices = servicesField.GetValue(null);
    using var scoringServices = new ServiceCollection().AddSingleton(guardManager).BuildServiceProvider();
    MementoMori.Common.Services.Setup(scoringServices);
    try
    {
        foreach (var (state, currentHp, offered, held, expected) in new (DungeonBattleGridState, int, List<long>?, List<long>?, long?)[]
        {
            (DungeonBattleGridState.Selected, 1000, null, null, null),
            (DungeonBattleGridState.Selected, 0, null, null, null),
            (DungeonBattleGridState.Reward, 0, null, null, null),
            (DungeonBattleGridState.Reward, 0, [], null, null),
            (DungeonBattleGridState.Reward, 0, [0, -1], null, null),
            (DungeonBattleGridState.Reward, 0, [0, 5, 7], null, 7),
            (DungeonBattleGridState.Reward, 0, [0, 5, 6], null, 5),
            (DungeonBattleGridState.Reward, 0, null, [], null),
            (DungeonBattleGridState.Reward, 0, null, [0], null),
            (DungeonBattleGridState.Reward, 0, null, [0, 5, 6], null),
            (DungeonBattleGridState.Reward, 0, null, [0, 5, 7], 7)
        })
        {
            long? selected = null;
            using var stopAfterReward = new CancellationTokenSource();
            var requestedPaths = new List<string>();
            var incompleteInfo = new GetDungeonBattleInfoResponse
            {
                CurrentTermId = 1,
                CurrentDungeonBattleLayer = new DungeonBattleLayer
                {
                    LayerCount = 1,
                    DungeonGrids = [new() { DungeonGridGuid = "battle", DungeonGridId = held == null ? 3 : 4, X = 0, Y = 0 }]
                },
                GridBattlePowerDict = new(),
                UserDungeonBattleCharacterDtoInfos = [new() { Guid = "c1", CurrentHpPerMill = currentHp }],
                RewardRelicIds = offered,
                UserDungeonDtoInfo = new UserDungeonBattleDtoInfo
                {
                    CurrentGridGuid = "battle", CurrentGridState = state, DoneRewardClearLayers = [], RelicIds = held ?? []
                }
            };
            var (guardNetwork, guardFuncs) = CreateOfflineAccount(guardAuth, guardConfig, manager: guardManager, handler: async (req, token) =>
            {
                var path = req.RequestUri!.AbsolutePath;
                requestedPaths.Add(path);
                if (path.EndsWith("/badge/getCompetitionInfo"))
                    return MsgPackReply(new GetCompetitionInfoResponse());
                if (path.EndsWith("/dungeonBattle/getDungeonBattleInfo"))
                    return MsgPackReply(incompleteInfo);
                if (held == null && path.EndsWith("/dungeonBattle/rewardBattleReceiveRelic"))
                {
                    var body = MessagePackSerializer.Deserialize<RewardBattleReceiveRelicRequest>(await req.Content!.ReadAsByteArrayAsync(token));
                    selected = body.SelectedRelicId;
                    stopAfterReward.Cancel();
                    return MsgPackReply(new RewardBattleReceiveRelicResponse());
                }
                if (held != null && path.EndsWith("/dungeonBattle/rewardBattleReinforceRelic"))
                {
                    var body = MessagePackSerializer.Deserialize<RewardBattleReinforceRelicRequest>(await req.Content!.ReadAsByteArrayAsync(token));
                    selected = body.SelectedRelicId;
                    stopAfterReward.Cancel();
                    return MsgPackReply(new RewardBattleReinforceRelicResponse());
                }
                throw new InvalidDataException($"Incomplete dungeon state reached an unexpected request: {path}");
            });
            using var guardNetworkLifetime = guardNetwork;
            using var guardFuncsLifetime = guardFuncs;
            guardFuncs.LoginOk = true;
            guardFuncs.UserSyncData.UserDeckDtoInfos = [];
            guardFuncs.UserSyncData.UserCharacterDtoInfos = [];
            guardAccounts[guardFuncs.UserId] = new Account { NetworkManager = guardNetwork, Funcs = guardFuncs };
            Exception? failure = null;
            try { await guardFuncs.AutoDungeonBattle(_ => { }, stopAfterReward.Token); }
            catch (Exception e) { failure = e; }
            Require(selected == expected, $"Relic selection for {JsonSerializer.Serialize(new { offered, held })}: expected {expected}, got {selected}");
            if (expected != null)
            {
                Require(failure == null && requestedPaths.Count == 3, $"Failed to claim one valid dungeon reward: {failure}");
                continue;
            }
            Require(state == DungeonBattleGridState.Selected ? failure is InvalidOperationException : failure is InvalidDataException,
                $"Incomplete dungeon state ({state}, HP={currentHp}) did not produce a recoverable data error: {failure}");
            Require(requestedPaths.Count == 2
                && requestedPaths.Count(p => p.EndsWith("/badge/getCompetitionInfo")) == 1
                && requestedPaths.Count(p => p.EndsWith("/dungeonBattle/getDungeonBattleInfo")) == 1,
                $"Incomplete dungeon state ({state}, HP={currentHp}) issued an action or kept retrying: {string.Join(", ", requestedPaths)}");
        }
    }
    finally
    {
        servicesField.SetValue(null, previousServices);
    }
}

static async Task CheckLocalRaidAndBounty2x()
{
    // 1. LocalRaid: default RewardItems does NOT mutate GameConfig, and 0 remaining challenges exits BEFORE MagicOnion
#pragma warning disable CS0618 // Deliberately seed the legacy shared setting to check migration does not mutate it.
    var config = new Writable<GameConfig>(new() { AutoRequestDelay = 0, LocalRaid = new GameConfig.LocalRaidConfig { RewardItems = [] } });
#pragma warning restore CS0618
    var players = new Writable<PlayersOption>(new() { [999] = new PlayerOption { PlayerId = 999 } });
    var raidInfoCalls = 0;
    var (network, funcs) = CreateOfflineAccount(config: config, players: players, handler: (req, _) =>
    {
        if (req.RequestUri!.AbsolutePath.EndsWith("/localRaid/getLocalRaidInfo"))
        {
            raidInfoCalls++;
            return Task.FromResult(MsgPackReply(new GetLocalRaidInfoResponse
            {
                UserSyncData = new UserSyncData { LocalRaidChallengeCount = 0 },
                OpenLocalRaidQuestIds = [], OpenEventLocalRaidQuestIds = [], LocalRaidQuestInfos = []
            }));
        }
        throw new InvalidOperationException($"Unexpected LocalRaid path: {req.RequestUri.AbsolutePath}");
    });
    using var _n = network;
    using var _f = funcs;
    await funcs.AutoLocalRaid();
    Require(raidInfoCalls == 1, $"AutoLocalRaid did not pre-check getLocalRaidInfo before MagicOnion (calls={raidInfoCalls})");
#pragma warning disable CS0618 // Inspect the legacy setting after the per-account fallback has run.
    Require(config.Value.LocalRaid.RewardItems.Count == 0, "AutoLocalRaid mutated shared GameConfig.LocalRaid.RewardItems");
#pragma warning restore CS0618

    // 2. BountyQuest 2x via LimitedEventMB (LimitedEventType.BountyQuestRewardBonus = 5)
    Masters.BountyQuestEventTable.Load(MessagePackSerializer.ConvertFromJson("""[]"""));
    Masters.LimitedEventTable.Load(MessagePackSerializer.ConvertFromJson(
        $$"""[{"Id":103,"LimitedEventType":{{(int)LimitedEventType.BountyQuestRewardBonus}},"StartTime":"2020-01-01 00:00:00","EndTime":"2099-01-01 00:00:00"}]"""));
    var bqList = new BountyQuest.GetListResponse
    {
        UserBoardRank = 8,
        BountyQuestInfos = [new MementoMori.Ortega.Share.Data.BountyQuest.BountyQuestInfo { BountyQuestId = 1, BountyQuestType = BountyQuestType.Solo }],
        UserBountyQuestDtoInfos = [new UserBountyQuestDtoInfo { BountyQuestId = 1, BountyQuestEndTime = 0 }]
    };
    var expected = MementoMoriFuncs.CalcBountyQuestExpectedDiamond(bqList, network.TimeManager);
    Require(Math.Abs(expected - 26.0) < 0.001, $"LimitedEvent BountyQuestRewardBonus 2x expected 26, got {expected}");

    // 3. RemakeBountyRequest ignores undispatched Team quest when all Solo quests are dispatched
    Masters.OpenContentTable.Load(MessagePackSerializer.ConvertFromJson(
        $$"""[{"OpenCommandType":{{(int)OpenCommandType.BountyQuest}},"OpenContentValue":1}]"""));
    var remakeCalled = false;
    var (network2, funcs2) = CreateOfflineAccount(handler: (req, _) =>
    {
        var p = req.RequestUri!.AbsolutePath;
        if (p.EndsWith("/bountyQuest/getList"))
            return Task.FromResult(MsgPackReply(new BountyQuest.GetListResponse
            {
                BountyQuestInfos =
                [
                    new() { BountyQuestId = 1, BountyQuestType = BountyQuestType.Solo },
                    new() { BountyQuestId = 2, BountyQuestType = BountyQuestType.Team }
                ],
                UserBountyQuestDtoInfos =
                [
                    new() { BountyQuestId = 1, BountyQuestEndTime = 9999999999999 },
                    new() { BountyQuestId = 2, BountyQuestEndTime = 0 }
                ]
            }));
        if (p.EndsWith("/bountyQuest/remake")) { remakeCalled = true; return Task.FromResult(MsgPackReply(new BountyQuest.RemakeResponse())); }
        throw new InvalidOperationException($"Unexpected bounty path: {p}");
    });
    using var _n2 = network2;
    using var _f2 = funcs2;
    funcs2.UserSyncData.UserBattleBossDtoInfo = new() { BossClearMaxQuestId = 10 };
    await funcs2.RemakeBountyRequest();
    Require(!remakeCalled, "RemakeBountyRequest spent diamonds when only a Team quest was undispatched");
}

static async Task CheckGrowthHistoryAndAssetCache()
{
    // 1. GrowthHistory.TrimGrowthLines retains ALL Snapshots within 90 days even when details exceed limit
    var now = DateTimeOffset.UtcNow;
    var jsonOpts = new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault };
    var raw = new List<string>
    {
        JsonSerializer.Serialize(new GrowthEvent(now.AddDays(-25), "Snapshot", Values: new() { ["BattlePower"] = 100 }), jsonOpts),
        JsonSerializer.Serialize(new GrowthEvent(now.AddDays(-10), "Snapshot", Values: new() { ["BattlePower"] = 200 }), jsonOpts),
        JsonSerializer.Serialize(new GrowthEvent(now.AddDays(-100), "Snapshot", Values: new() { ["BattlePower"] = 50 }), jsonOpts)
    };
    for (var i = 0; i < 20; i++)
        raw.Add(JsonSerializer.Serialize(new GrowthEvent(now.AddMinutes(-20 + i), "Reward", 1, 1, 0, i + 1), jsonOpts));
    var trimmed = MementoMoriFuncs.TrimGrowthLines(raw, now, maxDetailLines: 5);
    var parsed = trimmed.Select(l => JsonSerializer.Deserialize<GrowthEvent>(l, jsonOpts)!).ToList();
    Require(parsed.Count(e => e.Kind == "Snapshot") == 2, "GrowthHistory trim dropped valid snapshots within 90 days");
    Require(parsed.Count(e => e.Kind == "Reward") == 5, "GrowthHistory trim did not cap detail events");

    // 2. Snapshot is recorded POST-MERGE and cached in memory
    var tempDir = Directory.CreateTempSubdirectory("mementomori-growth-check-");
    try
    {
        using var provider = new PhysicalFileProvider(tempDir.FullName);
        using var sp = new ServiceCollection().AddSingleton<IFileProvider>(provider).BuildServiceProvider();
        var (network, funcs) = CreateOfflineAccount(services: sp, handler: (_, _) =>
            Task.FromResult(MsgPackReply(new GetUserDataResponse
            {
                UserSyncData = new UserSyncData
                {
                    UserStatusDtoInfo = new() { PlayerId = 1, Rank = 300 },
                    EmberCollectionSyncData = new() { ReceivedRewardIdList = [11] }
                }
            })));
        using var _n = network;
        using var _f = funcs;
        funcs.UserId = 777;
        LoadBattleFixture(funcs.UserSyncData);
        var expectedPower = funcs.UserSyncData.UserCharacterDtoInfos.Sum(c =>
            BattlePowerCalculatorUtil.GetUserCharactersBattlePower(funcs.UserSyncData, [c.Guid]) + 6000);
        funcs.UserSyncData.UserStatusDtoInfo = new() { PlayerId = 1, Rank = 50 };
        await funcs.GetResponse<GetUserDataRequest, GetUserDataResponse>(new GetUserDataRequest());
        var pendingField = Field(funcs, "_growthPendingWrites");
        for (var i = 0; i < 100 && (int)pendingField.GetValue(funcs)! > 0; i++) await Task.Delay(10);
        var history = funcs.GetGrowthHistory();
        var snap = history.LastOrDefault(e => e.Kind == "Snapshot");
        Require(snap?.Values?["Rank"] == 300, $"GrowthHistory Snapshot recorded stale pre-merge Rank ({snap?.Values?.GetValueOrDefault("Rank")}) instead of 300");
        Require(snap?.Values?["BattlePower"] == expectedPower, "Snapshot must include post-merge ember rewards without team element bonuses");
    }
    finally { tempDir.Delete(true); }

    // 3. AssetCache.EnsureCachedAsync: missing parent dir on HttpRequestException returns 502 (not 500), coalesces concurrent fetches, and releases locks on pre-canceled ct
    var cacheDir = Directory.CreateTempSubdirectory("mementomori-asset-check-");
    try
    {
        var missingFile = Path.Combine(cacheDir.FullName, "nested", "dir", "icon.png");
        var failFactory = new TestHttpClientFactory(() => new HttpClient(new Handler((_, _) => throw new HttpRequestException("upstream down"))));
        var status = await AssetCache.EnsureCachedAsync(cacheDir.FullName, missingFile, "https://offline.invalid/icon.png", failFactory, CancellationToken.None);
        Require(status == 502, $"AssetCache returned {status} instead of 502 on missing parent dir + HttpRequestException");
        Require(!Directory.EnumerateFiles(cacheDir.FullName, "*.tmp", SearchOption.AllDirectories).Any(), "AssetCache left .tmp files behind");

        // Pre-canceled token must not leak a lock entry
        using var preCanceled = new CancellationTokenSource();
        preCanceled.Cancel();
        await Throws<OperationCanceledException>(() => AssetCache.EnsureCachedAsync(cacheDir.FullName, missingFile, "https://offline.invalid/icon.png", failFactory, preCanceled.Token));
        Require(AssetCache.ActivePathLockCount == 0, $"AssetCache leaked {AssetCache.ActivePathLockCount} lock entries on canceled request");

        // Concurrent miss deduplication
        var fetchCalls = 0;
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var okFile = Path.Combine(cacheDir.FullName, "ok", "sprite.png");
        var okFactory = new TestHttpClientFactory(() => new HttpClient(new Handler(async (_, _) =>
        {
            Interlocked.Increment(ref fetchCalls);
            await gate.Task;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3, 4]) };
        })));
        var t1 = AssetCache.EnsureCachedAsync(cacheDir.FullName, okFile, "https://offline.invalid/sprite.png", okFactory, CancellationToken.None);
        var t2 = AssetCache.EnsureCachedAsync(cacheDir.FullName, okFile, "https://offline.invalid/sprite.png", okFactory, CancellationToken.None);
        gate.SetResult();
        var statuses = await Task.WhenAll(t1, t2);
        Require(statuses.All(s => s == 200) && fetchCalls == 1, $"AssetCache concurrent miss made {fetchCalls} upstream fetches instead of 1");
        Require(AssetCache.ActivePathLockCount == 0, $"AssetCache leaked {AssetCache.ActivePathLockCount} lock entries after concurrent fetch");
    }
    finally { cacheDir.Delete(true); }
}

static async Task CheckCoreAndUiFixes()
{
    // 1. UserSyncData: BlockPlayerIdList replaces on empty list (unblock works) and GivenItemCountInfoList handles null UserItemDtoInfo/UserStatusDtoInfo
    var sync = new UserSyncData { BlockPlayerIdList = [100, 200] };
    sync.UserItemEditorMergeUserSyncData(new UserSyncData
    {
        BlockPlayerIdList = [],
        GivenItemCountInfoList = [new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 50 }]
    });
    Require(sync.BlockPlayerIdList.Count == 0, "BlockPlayerIdList failed to clear unblocked players");
    Require(sync.UserItemDtoInfo is [{ ItemType: ItemType.Gold, ItemCount: 50 }], "GivenItemCountInfoList failed with null UserItemDtoInfo");

    // 2. TimeZoneAwareJobRegister.DisableAll deregisters jobs even when LoginOk == false
    var auth = new Writable<AuthOption>(new() { Accounts = [new AccountInfo { UserId = 1 }] });
    var config = new Writable<GameConfig>(new() { AutoJob = new GameConfig.AutoJobModel { DisableAll = true } });
    var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    var factory = new StdSchedulerFactory();
    var scheduler = await factory.GetScheduler();
    try
    {
        var register = Construct<TimeZoneAwareJobRegister>(manager, config, factory, NullLogger<TimeZoneAwareJobRegister>.Instance);
        using var funcs = Construct<MementoMoriFuncs>(manager, auth, config, register, NullLogger<MementoMoriFuncs>.Instance);
        funcs.LoginOk = false;
        ((ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!)[1] = new Account { Funcs = funcs };
        var jobKey = new JobKey($"1-{typeof(DailyJob).FullName}");
        await scheduler.AddJob(JobBuilder.Create<DailyJob>().WithIdentity(jobKey).StoreDurably().Build(), true);
        await register.RegisterJobs(1);
        Require(!await scheduler.CheckExists(jobKey), "DisableAll did not deregister jobs when LoginOk == false");
    }
    finally { await scheduler.Shutdown(); }

    // 3. BountyQuestList.FormatRemaining handles >= 24h and <= 0 cleanly
    Require(MementoMori.BlazorShared.Components.BountyQuestList.FormatRemaining(0) == "00:00:00", "FormatRemaining(0) failed");
    Require(MementoMori.BlazorShared.Components.BountyQuestList.FormatRemaining(-5000) == "00:00:00", "FormatRemaining(<0) failed");
    Require(MementoMori.BlazorShared.Components.BountyQuestList.FormatRemaining((long)TimeSpan.FromHours(26).TotalMilliseconds) == "1d 02:00:00",
        "FormatRemaining(>=24h) dropped days");

    // 4. AccountManager: CurrentCulture updates TextResourceTable with 0 accounts, ChangeLanguage persists, DiscardTransientAccount cleans up
    var prevDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
    var prevDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
    var langConfig = new Writable<GameConfig>(new());
    var langAuth = new Writable<AuthOption>(new() { Accounts = [new AccountInfo { UserId = 1 }] });
    var langMgr = Construct<AccountManager>(langAuth, langConfig, NullLogger<AccountManager>.Instance);
    try
    {
        langMgr.ChangeLanguage("ja-JP");
        Require(Masters.TextResourceTable.LanguageType == LanguageType.jaJP && langConfig.Value.Language == "ja-JP",
            "AccountManager.ChangeLanguage did not update TextResourceTable with 0 accounts or persist language");
        Require(langMgr.ResolveStartupCulture().Name == "ja-JP", "ResolveStartupCulture did not restore saved language");
    }
    finally
    {
        CultureInfo.DefaultThreadCurrentCulture = prevDefaultCulture;
        CultureInfo.DefaultThreadCurrentUICulture = prevDefaultUiCulture;
    }
    var accDict = (ConcurrentDictionary<long, Account>)Field(langMgr, "_accounts").GetValue(langMgr)!;
    accDict[999] = new Account();
    langMgr.DiscardTransientAccount(999);
    Require(!langMgr.Contains(999), "DiscardTransientAccount did not remove unsaved account");
    accDict[1] = new Account();
    langMgr.DiscardTransientAccount(1);
    Require(langMgr.Contains(1), "DiscardTransientAccount removed a saved account");

    // 5. PresentReceiveItem deduplicates repeated stuck presents within same game day
    Masters.ItemTable.Load(MessagePackSerializer.ConvertFromJson(
        $$"""[{"ItemType":{{(int)ItemType.QuestQuickTicket}},"ItemId":1,"MaxItemCount":10,"NameKey":"ticket"}]"""));
    var (pNet, pFuncs) = CreateOfflineAccount(handler: (req, _) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/present/getList"))
            return Task.FromResult(MsgPackReply(new PresentApi.GetListResponse
            {
                userPresentDtoInfos =
                [
                    new UserPresentDtoInfo { Guid = "g1", Title = "StuckGift", IsReceived = false, ItemList = [new() { Item = new() { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 1 } }] }
                ]
            }));
        return Task.FromResult(MsgPackReply(new ApiErrorResponse { ErrorCode = ErrorCode.PresentReceiveOverLimitCountPresent }, statusCode: "1"));
    });
    using var _pn = pNet;
    using var _pf = pFuncs;
    await pFuncs.PresentReceiveItem();
    var firstCount = pFuncs.MesssageList.Count(m => m.Message.Contains("StuckGift"));
    await pFuncs.PresentReceiveItem();
    var secondCount = pFuncs.MesssageList.Count(m => m.Message.Contains("StuckGift"));
    Require(firstCount == 1 && secondCount == 1, "Repeated stuck presents were not deduplicated on the same game day");
}

static async Task CheckUpstreamPortedFixes()
{
    // 1. InfiniteTowerQuick sweeps only remaining free attempts (3 - TodayBattleCount) and alerts on diamond spend
    Masters.VipTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Lv":1,"IsQuickBossBattleAvailable":true}]"""));
    var quickCounts = new List<int>();
    var chargeDiamonds = false;
    var (tNet, tFuncs) = CreateOfflineAccount(handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/towerBattle/quick"))
        {
            var body = MessagePackSerializer.Deserialize<TowerBattleQuickRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            quickCounts.Add(body.QuickCount);
            return MsgPackReply(new TowerBattleQuickResponse
            {
                UserSyncData = chargeDiamonds
                    ? new UserSyncData { UserItemDtoInfo = [new() { ItemType = ItemType.CurrencyFree, ItemId = 1, ItemCount = 900 }] }
                    : null
            });
        }
        throw new InvalidOperationException($"Unexpected tower path: {path}");
    });
    using var _tn = tNet;
    using var _tf = tFuncs;
    tFuncs.UserSyncData.UserStatusDtoInfo = new() { PlayerId = 1, Vip = 1 };
    tFuncs.UserSyncData.UserItemDtoInfo = [new() { ItemType = ItemType.CurrencyFree, ItemId = 1, ItemCount = 1000 }];
    tFuncs.UserSyncData.UserTowerBattleDtoInfos = [new() { TowerType = TowerType.Infinite, MaxTowerBattleId = 50, TodayBattleCount = 1 }];
    await tFuncs.InfiniteTowerQuick();
    Require(quickCounts.SequenceEqual([2]), $"InfiniteTowerQuick swept [{string.Join(",", quickCounts)}] instead of remaining 2");
    Require(!tFuncs.MesssageList.Any(m => m.IsError), "InfiniteTowerQuick flagged an error when no diamonds were spent");

    tFuncs.UserSyncData.UserTowerBattleDtoInfos = [new() { TowerType = TowerType.Infinite, MaxTowerBattleId = 50, TodayBattleCount = 3 }];
    await tFuncs.InfiniteTowerQuick();
    Require(quickCounts.SequenceEqual([2]), "InfiniteTowerQuick sent a request even with 0 remaining attempts");

    chargeDiamonds = true;
    tFuncs.UserSyncData.UserTowerBattleDtoInfos = [new() { TowerType = TowerType.Infinite, MaxTowerBattleId = 50, TodayBattleCount = 2 }];
    await tFuncs.InfiniteTowerQuick();
    Require(quickCounts.SequenceEqual([2, 1]), "InfiniteTowerQuick did not sweep the 1 remaining attempt");
    Require(tFuncs.MesssageList.Any(m => m.IsError && m.Message.Contains("100")), "InfiniteTowerQuick did not warn when diamonds dropped by 100");

    // 2. Shop AutoBuy and Shop page tolerate WeeklyTopics API errors and still process regular shop tabs
    var bought = new List<string>();
    var (sNet, sFuncs) = CreateOfflineAccount(handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/tradeShop/getList"))
            return MsgPackReply(new MementoMori.Ortega.Share.Data.ApiInterface.TradeShop.GetListResponse
            {
                TradeShopTabInfoList =
                [
                    new TradeShopTabInfo
                    {
                        TradeShopTabId = 1,
                        TradeShopItems =
                        [
                            new TradeShopItem
                            {
                                TradeShopItemId = 10001,
                                GiveItem = new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 100 },
                                ConsumeItem1 = null,
                                ConsumeItem2 = null,
                                LimitTradeCount = 1,
                                TradeCount = 0
                            }
                        ]
                    }
                ]
            });
        if (path.EndsWith("/weeklyTopics/getWeeklyTopicsInfo"))
            return MsgPackReply(new ApiErrorResponse { ErrorCode = ErrorCode.CommonApiInvalidRequest }, statusCode: "1");
        if (path.EndsWith("/tradeShop/buyItem"))
        {
            var body = MessagePackSerializer.Deserialize<BuyItemRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            bought.Add($"{body.TradeShopTabId}:{body.TradeShopItemInfos[0].TradeShopItemId}");
            return MsgPackReply(new BuyItemResponse { TradeShopItems = [] });
        }
        throw new InvalidOperationException($"Unexpected shop path: {path}");
    });
    using var _sn = sNet;
    using var _sf = sFuncs;
    await sFuncs.AutoBuyShopItem();
    Require(bought.SequenceEqual(["1:10001"]), "AutoBuyShopItem aborted regular tabs when WeeklyTopics failed");

    Masters.TradeShopTabTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"SortOrder":1,"TabNameKey":"tab1"}]"""));
    using var shopPage = new MementoMori.BlazorShared.Pages.Shop();
    Field(shopPage, "Funcs").SetValue(shopPage, sFuncs);
    var getShopInfo = shopPage.GetType().GetMethod("GetShopInfo", BindingFlags.Instance | BindingFlags.NonPublic)!;
    await (Task)getShopInfo.Invoke(shopPage, [CancellationToken.None])!;
    var tabs = (List<TradeShopTabInfo>)Field(shopPage, "_tradeShopTabInfoList").GetValue(shopPage)!;
    Require(tabs.Count == 1 && tabs[0].TradeShopTabId == 1, "Shop page failed to load regular tabs when WeeklyTopics failed");

    // 3. TextResourceTable fills missing/blank non-English entries from English fallback
    var textTable = new TextResourceTable();
    textTable.SetLanguageType(LanguageType.zhCN);
    var zhBytes = MessagePackSerializer.ConvertFromJson(
        """[{"Id":1,"StringKey":"k_ok","Text":"正常"},{"Id":2,"StringKey":"k_empty","Text":""},{"Id":3,"StringKey":"k_space","Text":"   "}]""");
    var enBytes = MessagePackSerializer.ConvertFromJson(
        """[{"Id":1,"StringKey":"k_ok","Text":"Normal"},{"Id":2,"StringKey":"k_empty","Text":"English Empty"},{"Id":3,"StringKey":"k_space","Text":"English Space"},{"Id":4,"StringKey":"k_missing","Text":"English Missing"}]""");
    textTable.Load(zhBytes, enBytes);
    Require(textTable.Get("k_ok") == "正常", "TextResourceTable overwrote non-empty primary text");
    Require(textTable.Get("k_empty") == "English Empty", "TextResourceTable did not fill empty primary entry from English");
    Require(textTable.Get("k_space") == "English Space", "TextResourceTable did not fill whitespace primary entry from English");
    Require(textTable.Get("k_missing") == "English Missing", "TextResourceTable did not fill missing primary entry from English");

    // 4. Freebies (PopularityVote + EquipmentSynchro) and AutoGuildRaid / AutoReadMemories switches
    Masters.OpenContentTable.Load(MessagePackSerializer.ConvertFromJson(
        $$"""[{"OpenCommandType":{{(int)OpenCommandType.EquipmentSynchro}},"OpenContentValue":100}]"""));
    var voteRewardCalled = 0;
    var synchroCalled = 0;
    var synchroUnavailable = false;
    var (fNet, fFuncs) = CreateOfflineAccount(handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/popularityVote/getInfo"))
            return MsgPackReply(new PopularityVoteApi.GetInfoResponse
            {
                TotalVoteCount = 50,
                PopularityVoteRewardInfoList =
                [
                    new PopularityVoteRewardInfo { GoalVoteCount = 10, IsReceived = true },
                    new PopularityVoteRewardInfo { GoalVoteCount = 30, IsReceived = false },
                    new PopularityVoteRewardInfo { GoalVoteCount = 100, IsReceived = false }
                ]
            });
        if (path.EndsWith("/popularityVote/rewardVoteItem"))
        {
            var body = MessagePackSerializer.Deserialize<PopularityVoteApi.RewardVoteItemRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            Require(body.IsAllReward, "PopularityVote reward did not request IsAllReward=true");
            voteRewardCalled++;
            return MsgPackReply(new PopularityVoteApi.RewardVoteItemResponse
            {
                RewardItemList = [new UserItem { ItemType = ItemType.Gold, ItemId = 1, ItemCount = 500 }]
            });
        }
        if (path.EndsWith("/equipmentSynchro/rewardMission"))
        {
            var body = MessagePackSerializer.Deserialize<EquipmentSynchroRewardMissionRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            Require(body.IsBulk, "EquipmentSynchro reward did not request IsBulk=true");
            synchroCalled++;
            if (synchroUnavailable)
                return MsgPackReply(new ApiErrorResponse { ErrorCode = ErrorCode.EquipmentSynchroMissionUnavailableReward }, statusCode: "1");
            return MsgPackReply(new EquipmentSynchroRewardMissionResponse
            {
                RewardItem = new UserItem { ItemType = ItemType.CurrencyFree, ItemId = 1, ItemCount = 100 }
            });
        }
        throw new InvalidOperationException($"Unexpected freebie path: {path}");
    });
    using var _fn = fNet;
    using var _ff = fFuncs;
    // Without Mypage icon, PopularityVote is skipped
    await fFuncs.ReceivePopularityVoteReward();
    Require(voteRewardCalled == 0, "PopularityVote queried server without active icon");
    fFuncs.Mypage.MypageInfo = new DisplayMypageInfo
    {
        MypageIconInfos = [new MypageIconInfo { TransferDetailInfo = new TransferDetailInfo { TransferSpotType = TransferSpotType.PopularityVote } }]
    };
    await fFuncs.ReceivePopularityVoteReward();
    Require(voteRewardCalled == 1, "PopularityVote did not claim eligible vote count reward");

    // EquipmentSynchro skipped when quest progress below unlock or 0 synchro items
    fFuncs.UserSyncData.UserBattleBossDtoInfo = new() { BossClearMaxQuestId = 50 };
    await fFuncs.ReceiveEquipmentSynchroMissionReward();
    Require(synchroCalled == 0, "EquipmentSynchro called before unlock quest");
    fFuncs.UserSyncData.UserBattleBossDtoInfo = new() { BossClearMaxQuestId = 150 };
    fFuncs.UserSyncData.UserEquipmentStatusDtoInfo = new() { SynchroMaxPossessionCount = 0 };
    await fFuncs.ReceiveEquipmentSynchroMissionReward();
    Require(synchroCalled == 0, "EquipmentSynchro called with SynchroMaxPossessionCount == 0");
    fFuncs.UserSyncData.UserEquipmentStatusDtoInfo = new() { SynchroMaxPossessionCount = 5 };
    await fFuncs.ReceiveEquipmentSynchroMissionReward();
    Require(synchroCalled == 1, "EquipmentSynchro did not claim bulk mission reward");
    synchroUnavailable = true;
    await fFuncs.ReceiveEquipmentSynchroMissionReward();
    Require(synchroCalled == 2 && !fFuncs.MesssageList.Any(m => m.IsError), "EquipmentSynchro unavailable reward logged as error");

    // AutoGuildRaid / AutoReadMemories defaults & config toggles
    var defaultAutoJob = new GameConfig.AutoJobModel();
    Require(defaultAutoJob.AutoGuildRaid && defaultAutoJob.AutoReadMemories, "AutoGuildRaid and AutoReadMemories should default to true");

    // 5. LocalRaid PR #134 config defaults, quest level pinning, lower-quest stepping and dead-room tracking
    var defaultRaid = new GameConfig.LocalRaidConfig();
    Require(!defaultRaid.HostWhenNoRoom && defaultRaid.JoinWaitMinutes == 10 && defaultRaid.RoomWaitMinutes == 3
            && defaultRaid.MaxSoloLosses == 3 && defaultRaid.MaxTaskMinutes == 20 && !defaultRaid.DropToLowerQuest
            && defaultRaid.LowerQuestAfterMinutes == 3 && defaultRaid.QuestLevel == 0,
        "LocalRaidConfig defaults do not match PR #134 specification");

    var raidResp = new GetLocalRaidInfoResponse
    {
        OpenLocalRaidQuestIds = [10, 20, 30],
        OpenEventLocalRaidQuestIds = [],
        LocalRaidQuestInfos =
        [
            new LocalRaidQuestInfo { Id = 10, Level = 100, FixedBattleRewards = [new UserItem { ItemType = ItemType.ExchangePlaceItem, ItemId = 4, ItemCount = 5 }] },
            new LocalRaidQuestInfo { Id = 20, Level = 150, FixedBattleRewards = [new UserItem { ItemType = ItemType.ExchangePlaceItem, ItemId = 4, ItemCount = 10 }] },
            new LocalRaidQuestInfo { Id = 30, Level = 200, FixedBattleRewards = [new UserItem { ItemType = ItemType.ExchangePlaceItem, ItemId = 4, ItemCount = 20 }] }
        ]
    };
    var weights = new List<GameConfig.WeightedItem> { new(ItemType.ExchangePlaceItem, 4, 4) };
    Require(MementoMoriFuncs.SelectLocalRaidQuestId(raidResp, weights, 0, 0) == 30, "Auto LocalRaid quest did not pick highest weighted quest");
    Require(MementoMoriFuncs.SelectLocalRaidQuestId(raidResp, weights, 0, 1) == 20, "LocalRaid step 1 did not drop to Lv 150 quest");
    Require(MementoMoriFuncs.SelectLocalRaidQuestId(raidResp, weights, 0, 2) == 10, "LocalRaid step 2 did not drop to Lv 100 quest");
    Require(!MementoMoriFuncs.HasLowerLocalRaidQuest(raidResp, weights, 0, 2), "HasLowerLocalRaidQuest stayed true at lowest quest");
    Require(MementoMoriFuncs.SelectLocalRaidQuestId(raidResp, weights, 175, 0) == 20, "Pinned QuestLevel=175 did not pick closest lower quest (Lv 150)");
    Require(MementoMoriFuncs.SelectLocalRaidQuestId(raidResp, weights, 50, 0) == 10, "Pinned QuestLevel below all quests did not fall back to lowest quest");

    var joinReceiver = new LocalRaidJoinRoomReceiver(null!, _ => { }, default, TimeSpan.FromMinutes(5));
    var joinClock = (Stopwatch)Field(joinReceiver, "_startSw").GetValue(joinReceiver)!;
    joinClock.Stop();
    Field(joinClock, "_elapsed").SetValue(joinClock, Stopwatch.Frequency * 180); // 3 min < 5 min
    joinClock.Start();
    joinReceiver.OnError(ErrorCode.MagicOnionLocalRaidJoinRandomRoomNotExistRoom);
    Require(!joinReceiver.IsMaxTimeExceeded, "LocalRaidJoinRoomReceiver timed out before custom 5-minute maxWait");
    Field(joinClock, "_elapsed").SetValue(joinClock, Stopwatch.Frequency * 305); // > 5 min
    joinReceiver.OnError(ErrorCode.MagicOnionLocalRaidJoinRandomRoomNotExistRoom);
    Require(joinReceiver.IsMaxTimeExceeded, "LocalRaidJoinRoomReceiver did not time out after custom 5-minute maxWait");

    using var ch = GrpcChannel.ForAddress("http://offline.invalid");
    var onion = new OrtegaMagicOnionClient(ch, 1, "offline", null!);
    var proxy = DispatchProxy.Create<IOrtegaSender, ChatHubProxy>();
    Field(onion, "_sender").SetValue(onion, proxy);
    Field(onion, "_state").SetValue(onion, MementoMori.Ortega.Common.Enums.HubClientState.Ready);
    try
    {
        var roomReceiver = new LocalRaidJoinRoomReceiver(onion, _ => { }, default, TimeSpan.FromMinutes(5)) { QuestId = 30 };
        roomReceiver.OnJoinRoom(new());
        Require(roomReceiver.InRoomSw is { IsRunning: true }, "OnJoinRoom did not start InRoomSw");
        roomReceiver.OnStartBattle();
        Require(roomReceiver.InRoomSw == null, "OnStartBattle did not clear InRoomSw");
    }
    finally { await onion.DisposeAsync(); }

    // 6. BattleLog native summary helpers (parsing, side sorting, skipped enemy table fallback, number formatting)
    var tokenGuid = Guid.NewGuid().ToString("N");
    var parsedEntry = MementoMori.BlazorShared.Pages.BattleLog.ParseLogEntry($"/tmp/main-18-24-win-1700000000000-{tokenGuid}.json");
    Require(parsedEntry is { Type: MementoMori.BlazorShared.Pages.BattleLog.BattleLogType.Main, Target: "18-24", Win: true },
        "BattleLog.ParseLogEntry failed on valid main quest filename");
    var sim = new BattleSimulationResult
    {
        BattleCharacterReports =
        [
            new BattleCharacterReport { GroupType = BattleFieldCharacterGroupType.Attacker, UnitType = UnitType.Character, UnitId = 1, TotalGiveDamage = 500 },
            new BattleCharacterReport { GroupType = BattleFieldCharacterGroupType.Attacker, UnitType = UnitType.Character, UnitId = 2, TotalGiveDamage = 2500 },
            new BattleCharacterReport { GroupType = BattleFieldCharacterGroupType.Receiver, UnitType = UnitType.BossBattleEnemy, UnitId = 999999, TotalGiveDamage = 1200 }
        ]
    };
    var attackers = MementoMori.BlazorShared.Pages.BattleLog.GetSideReports(sim, BattleFieldCharacterGroupType.Attacker);
    Require(attackers.Select(a => a.UnitId).SequenceEqual([2L, 1L]), "BattleLog.GetSideReports did not sort descending by damage");
    var emptyReports = MementoMori.BlazorShared.Pages.BattleLog.GetSideReports(new BattleSimulationResult(), BattleFieldCharacterGroupType.Attacker);
    Require(emptyReports.Count == 0, "BattleLog.GetSideReports failed on null BattleCharacterReports");
    var enemyName = MementoMori.BlazorShared.Pages.BattleLog.GetUnitName(sim.BattleCharacterReports[2]);
    Require(enemyName.Contains("#999999"), $"BattleLog.GetUnitName failed fallback for skipped enemy table: {enemyName}");
    Require(MementoMori.BlazorShared.Pages.BattleLog.FormatShortNumber(1_500_000_000L) == "1.5B"
            && MementoMori.BlazorShared.Pages.BattleLog.FormatShortNumber(2_500_000L) == "2.5M"
            && MementoMori.BlazorShared.Pages.BattleLog.FormatShortNumber(4_200L) == "4.2K"
            && MementoMori.BlazorShared.Pages.BattleLog.FormatShortNumber(950L) == "950",
        "BattleLog.FormatShortNumber formatting mismatch");
}

static async Task CheckGuildProfileBookSortAndPathBase()
{
    // 1. 5.2.0 PlayerInfo, Friend, Block and BookSort wire paths + round-trip serialization
    var wirePaths = new (Type Req, string ExpectedUri)[]
    {
        (typeof(GetPlayerInfoRequest), "user/getPlayerInfo"),
        (typeof(GetFriendStatusRequest), "friend/getFriendStatus"),
        (typeof(SearchFriendRequest), "friend/searchFriend"),
        (typeof(ApplyFriendRequest), "friend/applyFriend"),
        (typeof(ReplyFriendRequest), "friend/replyFriend"),
        (typeof(UpdateBlockListRequest), "friend/updateBlockList"),
        (typeof(BookSortGetInfoRequest), "bookSort/getInfo"),
        (typeof(BookSortSelectBonusFloorRewardRequest), "bookSort/selectBonusFloorReward"),
        (typeof(BookSortUnlockGridCellRequest), "bookSort/unlockGridCell"),
        (typeof(BookSortBulkUnlockGridCellRequest), "bookSort/bulkUnlockGridCell"),
        (typeof(BookSortUpFloorRequest), "bookSort/upFloor")
    };
    foreach (var (reqType, expectedUri) in wirePaths)
    {
        var attr = reqType.GetCustomAttribute<OrtegaApiAttribute>();
        Require(attr != null && attr.Uri == expectedUri, $"{reqType.Name} OrtegaApi URI mismatch: {attr?.Uri}");
    }

    var playerInfoReq = MessagePackSerializer.Deserialize<GetPlayerInfoRequest>(
        MessagePackSerializer.Serialize(new GetPlayerInfoRequest { PlayerIds = [12345L], DeckUseContentType = DeckUseContentType.Auto, IsGlobal = true }));
    Require(playerInfoReq.PlayerIds.SequenceEqual([12345L]) && playerInfoReq.DeckUseContentType == DeckUseContentType.Auto && playerInfoReq.IsGlobal,
        "GetPlayerInfoRequest round-trip failed");
    var blockResp = MessagePackSerializer.Deserialize<UpdateBlockListResponse>(
        MessagePackSerializer.Serialize(new UpdateBlockListResponse { UserSyncData = new UserSyncData { BlockPlayerIdList = [42L] } }));
    Require(blockResp.UserSyncData.BlockPlayerIdList.SequenceEqual([42L]), "UpdateBlockListResponse round-trip failed");

    // 2. BookSort table helpers, bonus floor selection, and large-item placement tie-breaking
    Require(!new GameConfig.AutoJobModel().AutoBookSort, "AutoBookSort should default to false");
    Masters.BookSortEventTable.Load(MessagePackSerializer.ConvertFromJson(
        """[{"Id":1,"StartEndTimeZoneType":0,"StartTime":"2020-01-01 00:00:00","EndTime":"2099-01-01 00:00:00","BonusFloorRepeat":5,"BonusFloorList":[5,10]}]"""));
    Masters.BookSortBonusFloorRewardTable.Load(MessagePackSerializer.ConvertFromJson(
        """[{"Id":1,"StartFloor":1,"EndFloor":20,"SelectItemsList":[{"StartMaxClearQuestId":1,"EndMaxClearQuestId":100,"ItemList":[]},{"StartMaxClearQuestId":1,"EndMaxClearQuestId":200,"ItemList":[]},{"StartMaxClearQuestId":300,"EndMaxClearQuestId":999,"ItemList":[]}]}]"""));
    var activeEvent = Masters.BookSortEventTable.GetArray().Single();
    Require(activeEvent.IsBonusFloor(5) && activeEvent.IsBonusFloor(15) && !activeEvent.IsBonusFloor(3),
        "BookSortEventMB.IsBonusFloor failed");
    var bonusMb = Masters.BookSortBonusFloorRewardTable.GetByFloor(5);
    var bonusList = Masters.BookSortBonusFloorRewardTable.GetSelectItemsListByFloor(5);
    Require(bonusMb != null && bonusMb.GetSelectableIndexList(50).SequenceEqual([0, 1]) && bonusMb.GetSelectableIndexList(150).SequenceEqual([1]),
        "BookSortBonusFloorRewardMB.GetSelectableIndexList mismatch");
    Require(MementoMoriFuncs.SelectBestBonusFloorRewardIndex(bonusList, 150) == 1,
        "SelectBestBonusFloorRewardIndex did not pick matching quest tier");
    Require(MementoMoriFuncs.SelectBestBonusFloorRewardIndex(bonusList, 50) == 0,
        "SelectBestBonusFloorRewardIndex should default to first eligible high-value reward");
    Require(MementoMoriFuncs.ResolveBonusFloorRewardIndex(bonusMb, 50, new BookSortOption()) == 0
            && MementoMoriFuncs.ResolveBonusFloorRewardIndex(bonusMb, 50, new BookSortOption { BonusFloorRewardChoices = new() { [1] = 1 } }) == 1
            && MementoMoriFuncs.ResolveBonusFloorRewardIndex(bonusMb, 50, new BookSortOption { BonusFloorRewardChoices = new() { [1] = BookSortOption.PauseForManual } }) == BookSortOption.PauseForManual
            && MementoMoriFuncs.ResolveBonusFloorRewardIndex(bonusMb, 150, new BookSortOption { BonusFloorRewardChoices = new() { [1] = 0 } }) == 1,
        "ResolveBonusFloorRewardIndex option/fallback/pause mismatch");

    // Only cells 0 and 1 locked -> 2x1 (area 2, yield 2) should beat 3x3 (area 9, yield 2) on equal yield
    var allExceptTwo = Enumerable.Range(2, 33).ToHashSet();
    var tieItems = new UserItem[]
    {
        new() { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 8, ItemCount = 1 }, // 3x3 (area 9)
        new() { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 2, ItemCount = 1 }, // 2x1 (area 2)
    };
    var tieMove = MementoMoriFuncs.PickBestLargeUnlockMove(tieItems, allExceptTwo);
    Require(tieMove is { ItemId: 2, GridCellIndex: 0, Yield: 2, Area: 2 },
        $"BookSort tie-breaker should pick smaller 2x1 item on equal yield, got {tieMove}");

    // End-to-end offline AutoBookSort: bonus pick -> big item -> duster -> mission claim -> upFloor
    var calls = new List<string>();
    var floor = 5;
    var bonusSelected = -1;
    var winAndKey = false;
    var missionClaimed = false;
    var bPlayers = new Writable<PlayersOption>(new());
    var (bNet, bFuncs) = CreateOfflineAccount(players: bPlayers, handler: async (req, ct) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/bookSort/getInfo"))
        {
            calls.Add("getInfo");
            return MsgPackReply(new BookSortGetInfoResponse
            {
                BookSortSyncData = new BookSortSyncData
                {
                    CurrentFloor = floor,
                    SelectedBonusFloorRewardIndex = bonusSelected,
                    UnlockedGridCellInfoList = winAndKey
                        ? [new UnlockedGridCellInfo { GridCellIndex = 0, IsWin = true, IsKey = true }]
                        : Enumerable.Range(2, 33).Select(i => new UnlockedGridCellInfo { GridCellIndex = i }).ToList()
                }
            });
        }
        if (path.EndsWith("/bookSort/selectBonusFloorReward"))
        {
            var body = MessagePackSerializer.Deserialize<BookSortSelectBonusFloorRewardRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            calls.Add($"select:{body.BonusFloorRewardIndex}");
            bonusSelected = body.BonusFloorRewardIndex;
            return MsgPackReply(new BookSortSelectBonusFloorRewardResponse { BookSortSyncData = new BookSortSyncData { CurrentFloor = floor, SelectedBonusFloorRewardIndex = bonusSelected } });
        }
        if (path.EndsWith("/bookSort/unlockGridCell"))
        {
            var body = MessagePackSerializer.Deserialize<BookSortUnlockGridCellRequest>(await req.Content!.ReadAsByteArrayAsync(ct));
            calls.Add($"unlock:{body.GridCellUnlockItemId}@{body.GridCellIndex}");
            return MsgPackReply(new BookSortUnlockGridCellResponse
            {
                UserSyncData = new UserSyncData
                {
                    UserItemDtoInfo =
                    [
                        new UserItemDtoInfo { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 2, ItemCount = 0 },
                        new UserItemDtoInfo { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 1, ItemCount = 1 }
                    ]
                }
            });
        }
        if (path.EndsWith("/bookSort/bulkUnlockGridCell"))
        {
            calls.Add("bulk");
            winAndKey = true;
            return MsgPackReply(new BookSortBulkUnlockGridCellResponse
            {
                UserSyncData = new UserSyncData
                {
                    UserItemDtoInfo = [new UserItemDtoInfo { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 1, ItemCount = 0 }]
                }
            });
        }
        if (path.EndsWith("/bookSort/upFloor"))
        {
            calls.Add("upFloor");
            floor++;
            bonusSelected = -1;
            winAndKey = false;
            return MsgPackReply(new BookSortUpFloorResponse { BookSortSyncData = new BookSortSyncData { CurrentFloor = floor } });
        }
        if (path.EndsWith("/mission/getMissionInfo"))
        {
            calls.Add("missions");
            return MsgPackReply(new GetMissionInfoResponse
            {
                MissionInfoDict = missionClaimed
                    ? new()
                    : new()
                    {
                        [MissionGroupType.BookSort] = new()
                        {
                            UserMissionDtoInfoDict = new()
                            {
                                [MissionType.BookSort] = [new UserMissionDtoInfo { MissionStatusHistory = new() { [MissionStatusType.NotReceived] = [9001L] } }]
                            }
                        }
                    }
            });
        }
        if (path.EndsWith("/mission/rewardMission"))
        {
            calls.Add("claimMission");
            missionClaimed = true;
            return MsgPackReply(new RewardMissionResponse { RewardInfo = new() { ItemList = [] } });
        }
        throw new InvalidOperationException($"Unexpected BookSort path: {path}");
    });
    using var _bn = bNet;
    using var _bf = bFuncs;
    bFuncs.UserSyncData.UserBattleBossDtoInfo = new() { BossClearMaxQuestId = 150 };
    bFuncs.UserSyncData.UserItemDtoInfo =
    [
        new UserItemDtoInfo { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 2, ItemCount = 1 }
    ];
    await bFuncs.AutoBookSort();
    Require(calls.Contains("select:1") && calls.Contains("unlock:2@0") && calls.Contains("bulk")
            && calls.Contains("upFloor") && calls.Contains("claimMission"),
        $"AutoBookSort flow mismatch: [{string.Join(", ", calls)}]");

    // PauseForManual stops without selecting; UseLargeUnlockItems=false skips multi-cell unlock
    calls.Clear();
    floor = 5;
    bonusSelected = -1;
    winAndKey = false;
    bPlayers.Value[bNet.PlayerId] = new PlayerOption
    {
        PlayerId = bNet.PlayerId,
        BookSort = new BookSortOption { BonusFloorRewardChoices = new() { [1] = BookSortOption.PauseForManual } }
    };
    await bFuncs.AutoBookSort();
    Require(calls.SequenceEqual(["getInfo"]), $"BookSort PauseForManual should stop before selecting, got [{string.Join(", ", calls)}]");

    calls.Clear();
    bPlayers.Value[bNet.PlayerId].BookSort.BonusFloorRewardChoices[1] = BookSortOption.AutoFirstEligible;
    bPlayers.Value[bNet.PlayerId].BookSort.UseLargeUnlockItems = false;
    bFuncs.UserSyncData.UserItemDtoInfo =
    [
        new UserItemDtoInfo { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 2, ItemCount = 1 },
        new UserItemDtoInfo { ItemType = ItemType.BookSortGridCellUnlockItem, ItemId = 1, ItemCount = 1 }
    ];
    await bFuncs.AutoBookSort();
    Require(calls.Contains("select:1") && !calls.Any(c => c.StartsWith("unlock:")) && calls.Contains("bulk"),
        $"BookSort UseLargeUnlockItems=false should skip multi-cell items, got [{string.Join(", ", calls)}]");

    // 3. Guild helpers, WorldGroup GrandBattle schedule, PathBase normalization, and PlatformThemeSync
    Require(MementoMori.BlazorShared.Pages.Guild.PositionOrder(PlayerGuildPositionType.Leader)
            < MementoMori.BlazorShared.Pages.Guild.PositionOrder(PlayerGuildPositionType.SubLeader)
            && MementoMori.BlazorShared.Pages.Guild.PositionOrder(PlayerGuildPositionType.Veteran)
            < MementoMori.BlazorShared.Pages.Guild.PositionOrder(PlayerGuildPositionType.Member),
        "Guild.PositionOrder sorting mismatch");
    Require(MementoMori.BlazorShared.Pages.Guild.FormatSinceLogin(TimeSpan.FromMinutes(25)) == "25m"
            && MementoMori.BlazorShared.Pages.Guild.FormatSinceLogin(TimeSpan.FromHours(5)) == "5h"
            && MementoMori.BlazorShared.Pages.Guild.FormatSinceLogin(TimeSpan.FromDays(3)) == "3d"
            && MementoMori.BlazorShared.Pages.Guild.FormatSinceLogin(TimeSpan.FromDays(7)) == "7d+"
            && MementoMori.BlazorShared.Pages.Guild.FormatSinceLogin(TimeSpan.MaxValue) == "7d+",
        "Guild.FormatSinceLogin mismatch");
    Require(MementoMori.BlazorShared.Pages.Guild.IsMemberOnline(TimeSpan.Zero)
            && MementoMori.BlazorShared.Pages.Guild.IsMemberOnline(TimeSpan.FromMinutes(4.9))
            && !MementoMori.BlazorShared.Pages.Guild.IsMemberOnline(TimeSpan.FromMinutes(5))
            && !MementoMori.BlazorShared.Pages.Guild.IsMemberOnline(TimeSpan.MaxValue),
        "Guild.IsMemberOnline should match official 5-minute threshold");

    var wgTable = new WorldGroupTable();
    wgTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":1,"StartTime":"2023-08-08 04:00:00","EndTime":"2100-01-01 00:00:00","TimeServerId":3,"WorldIdList":[3001,3002],
          "GrandBattleDateTimeList":[{"StartTime":"2026-11-23 04:00:00","EndTime":"2026-11-30 03:59:59"}],
          "StartLegendLeagueDateTime":"2023-09-05 04:00:00","EndLegendLeagueDateTime":"2100-01-01 00:00:00","MonthlyOpenCount":2}]
        """));
    Require(wgTable.GetByWorldIdLocalDateTime(3001, new DateTime(2026, 11, 26, 20, 0, 0)) != null
            && wgTable.GetByWorldIdOpenGrandBattle(3001, new DateTime(2026, 11, 26, 20, 0, 0)) != null
            && wgTable.GetByWorldIdOpenGrandBattle(3001, new DateTime(2026, 11, 30, 3, 59, 59)) != null
            && wgTable.GetByWorldIdOpenGrandBattle(3001, new DateTime(2026, 11, 30, 4, 0, 0)) == null
            && wgTable.GetByWorldIdOpenGrandBattle(9999, new DateTime(2026, 11, 26, 20, 0, 0)) == null,
        "WorldGroupTable GrandBattle active window check failed");

    var (gbLocal, gbGlobal) = MementoMori.BlazorShared.Pages.Guild.ResolveGvgDisplayState(true, true, true, true);
    Require(!gbLocal.IsActive && gbLocal.Label == MementoMori.Common.Localization.ResourceStrings.GuildGvgIntermission
            && gbGlobal.IsActive && gbGlobal.Label == MementoMori.Common.Localization.ResourceStrings.GuildGvgQualified,
        "During Grand Battle week Local GvG must show intermission even when LocalGuildGvgInfo.IsOpen is true");
    var (locLocal, locGlobal) = MementoMori.BlazorShared.Pages.Guild.ResolveGvgDisplayState(true, false, true, true);
    Require(locLocal.IsActive && !locGlobal.IsActive && locGlobal.Label == MementoMori.Common.Localization.ResourceStrings.GuildGvgNotQualified,
        "During normal week Global GvG must show closed");
    var (fbLocal, fbGlobal) = MementoMori.BlazorShared.Pages.Guild.ResolveGvgDisplayState(false, false, true, false);
    Require(fbLocal.IsActive && !fbGlobal.IsActive, "Fallback without WorldGroupMB should follow raw IsOpen flags");

    // Guild component lifecycle: repeated loads + Dispose must never throw ObjectDisposedException (which kills the Blazor circuit on navigation).
    {
        var gAuth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "5.2.0", Accounts = [new AccountInfo { UserId = 1, Name = "guild-test" }] });
        var gCfg = new Writable<GameConfig>(new());
        using var gNet = Construct<MementoNetworkManager>(gAuth, gCfg, NullLogger<MementoNetworkManager>.Instance);
        Field(gNet, "_apiHost").SetValue(gNet, new Uri("https://offline.invalid/api/"));
        using var gFuncs = Construct<MementoMoriFuncs>(gAuth, gCfg, NullLogger<MementoMoriFuncs>.Instance);
        gFuncs.NetworkManager = gNet;
        var gMgr = Construct<AccountManager>(gAuth, gCfg, NullLogger<AccountManager>.Instance);
        ((ConcurrentDictionary<long, Account>)Field(gMgr, "_accounts").GetValue(gMgr)!)[1] = new Account { AccountInfo = gAuth.Value.Accounts[0], Funcs = gFuncs, NetworkManager = gNet };
        var gServices = new ServiceCollection().AddLogging().AddSingleton(gMgr).AddScoped<AccountSelection>()
            .AddSingleton<IWritableOptions<GameConfig>>(gCfg)
            .AddSingleton(Construct<MementoMori.WebUI.UI.AtlasManager>(gCfg))
            .AddSingleton<IJSRuntime, ChatJsStub>().AddSingleton<NavigationManager, ChatNavigation>()
            .AddMudServices().BuildServiceProvider();
        await using (gServices)
        {
            await using (var renderer = new HtmlRenderer(gServices, NullLoggerFactory.Instance))
            {
                await renderer.Dispatcher.InvokeAsync(async () =>
                {
                    var html = (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Guild>()).ToHtmlString();
                    Require(html.Contains("guild-page"), "Guild page failed to render");
                });
            }

            var guildComp = new MementoMori.BlazorShared.Pages.Guild
            {
                AccountManager = gMgr,
                AccountSelection = gServices.GetRequiredService<AccountSelection>(),
                Logger = NullLogger<AccountComponent>.Instance,
                DialogService = gServices.GetRequiredService<MudBlazor.IDialogService>(),
                NavigationManager = gServices.GetRequiredService<NavigationManager>(),
                Snackbar = gServices.GetRequiredService<MudBlazor.ISnackbar>()
            };
            using var checkRenderer = new CheckRenderer(gServices);
            checkRenderer.Attach(guildComp);
            await checkRenderer.Dispatcher.InvokeAsync(() =>
                (Task)typeof(AccountComponent).GetMethod("OnInitializedAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(guildComp, null)!);
            var nextToken = typeof(MementoMori.BlazorShared.Pages.Guild).GetMethod("NextLoadToken", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var t1 = (CancellationToken)nextToken.Invoke(guildComp, null)!;
            var t2 = (CancellationToken)nextToken.Invoke(guildComp, null)!;
            Require(t1.IsCancellationRequested && !t2.IsCancellationRequested, "NextLoadToken did not cancel prior load CTS cleanly");
            guildComp.Dispose();
            Require(t2.IsCancellationRequested, "Guild.Dispose did not cancel active load CTS");
            guildComp.Dispose(); // idempotent second dispose
        }
    }

    var normalize = typeof(MementoMori.WebUI.Services.AssetCache).Assembly.GetType("Program")!
        .GetMethod("NormalizePathBase", BindingFlags.Static | BindingFlags.NonPublic)!;
    Require((string)normalize.Invoke(null, [null])! == ""
            && (string)normalize.Invoke(null, ["/"])! == ""
            && (string)normalize.Invoke(null, ["mm/"])! == "/mm"
            && (string)normalize.Invoke(null, ["/sub/mm/"])! == "/sub/mm",
        "Program.NormalizePathBase normalization failed");

    var themeSync = new PlatformThemeSync();
    bool? observedDark = null;
    themeSync.ThemeChanged += dark => observedDark = dark;
    themeSync.NotifyTheme("dark", true);
    Require(observedDark == true && themeSync.Mode == "dark", "PlatformThemeSync did not notify theme change");
}

static Task Check530Protocol()
{
    Require((int)WebStoreDescriptionDialogDisplayType.None == 0
            && (int)WebStoreDescriptionDialogDisplayType.Link == 1
            && (int)WebStoreDescriptionDialogDisplayType.NoLink == 2,
        "5.3.0 WebStoreDescriptionDialogDisplayType enum values mismatch");

    var banner = MessagePackSerializer.Deserialize<ShopBannerInfo>(MessagePackSerializer.ConvertFromJson(
        """{"ShopBannerDisplayType":1,"DisplayTextKey":"[Banner]","NoticeGroupId":7,"IsDisplayCopyButton":true,"WebStoreDescriptionDialogDisplayType":1}"""));
    Require(banner.WebStoreDescriptionDialogDisplayType == WebStoreDescriptionDialogDisplayType.Link && banner.IsDisplayCopyButton,
        "ShopBannerInfo failed to decode 5.3.0 WebStoreDescriptionDialogDisplayType");

    var panel = MessagePackSerializer.Deserialize<ShopProductWebStoreGuidancePanel>(MessagePackSerializer.ConvertFromJson(
        """{"IsDisplayCopyButton":true,"NoticeGroupId":9,"WebStoreDescriptionDialogDisplayType":2}"""));
    Require(panel.WebStoreDescriptionDialogDisplayType == WebStoreDescriptionDialogDisplayType.NoLink && panel.NoticeGroupId == 9,
        "ShopProductWebStoreGuidancePanel failed to decode 5.3.0 WebStoreDescriptionDialogDisplayType");

    var legacyBanner = MessagePackSerializer.Deserialize<ShopBannerInfo>(MessagePackSerializer.ConvertFromJson(
        """{"DisplayTextKey":"[Legacy]"}"""));
    Require(legacyBanner.WebStoreDescriptionDialogDisplayType == WebStoreDescriptionDialogDisplayType.None,
        "Legacy ShopBannerInfo without WebStoreDescriptionDialogDisplayType did not default to None");
    return Task.CompletedTask;
}

static async Task Check541Protocol()
{
    Require((int)ElementType.Star == 7
            && (int)ElementClassificationType.StarElement == 3
            && (int)RewardMostElementType.Star == 7
            && (int)RewardMostElementType.Even == 8
            && (int)RankUpType.DefaultElement == 3
            && (int)RankUpType.Item == 4
            && (int)GachaSelectListType.StarElementTypePickUp == 6
            && (int)GachaGroupType.Recycle == 3
            && (int)GachaTitleColorType.BlueGreen == 8
            && (int)GachaTitleColorType.Slate == 9
            && (int)ItemType.StarMaterial == 53
            && (int)ItemType.FunctionTicket == 55
            && (int)ItemType.RecyclePoint == 58
            && (int)ChangeItemType.RecyclePointTradeCountIncreaseTicket == 2
            && (int)QuestQuickExecuteType.Ticket == 2
            && (int)NotificationType.NotVisitEmberCollection == 34
            && (int)NotificationType.ReceivableEmberCollectionReward == 35
            && (int)MaintenanceFunctionType.EmberCollection == 51
            && (int)OpenCommandType.BattleAutoQuickTicket == 630
            && (int)OpenCommandType.GachaRecycle == 660
            && (int)OpenCommandType.EmberCollection == 670
            && (int)OpenCommandType.BulkUseItemShardReversion == 680
            && (int)OpenCommandType.EquipmentSortOrderSwitch == 690
            && (int)TransferSpotType.ShardReversion == 161
            && (int)TransferSpotType.GachaRecycle == 370
            && (int)TransferSpotType.EmberCollection == 380
            && (int)TransferSpotType.ItemBoxConsumption == 390
            && (int)ShopProductType.EmberCollection == 3
            && (int)ShopProductType.EmberPack == 12
            && (int)ShopDisplayPeriodType.EmberCollection == 5
            && (int)ShopPayType.MerPay == 43
            && (int)ShopPayType.AuPayWebFlow == 49
            && (int)ShopPayType.AeonPay == 58
            && (int)ShopPayType.Atokara == 60
            && (int)MissionAchievementType.LocalRaidVictory1UnitStarType == 13010217
            && (int)MissionAchievementType.LocalRaidVictory5UnitStarType == 13010257
            && (int)MissionAchievementType.RecyclePointTradeCount == 30010100
            && (int)MissionTransitionDestinationType.RecyclePoint == 3001
            && (int)EmberCollectionRewardType.Item == 1
            && (int)EmberCollectionRewardType.Parameter == 2
            && (int)FeatureRedirectDisplayType.RecycleGachaCharacterFragment == 1
            && (int)FeatureRedirectDisplayType.EmberCollection == 2,
        "5.4.1 Share enum values mismatch");

    Require((int)ErrorCode.BattleAutoInvalidBattleTicketQuick == 102008
            && (int)ErrorCode.CharacterRankUpBulkExcludedCharacterIncluded == 162049
            && (int)ErrorCode.GachaNotRecycleGacha == 200216
            && (int)ErrorCode.GachaUserGachaRecycleDtoNotFound == 200505
            && (int)ErrorCode.EmberCollectionNotOpen == 591001
            && (int)ErrorCode.EmberCollectionInvalidReward == 591004
            && (int)ErrorCode.ItemBulkUseItemShardReversionNotOpen == 602028
            && (int)ErrorCode.ItemOpenTreasureChestShardReversionNotSupported == 602029
            && (int)ErrorCode.GmoNotFoundPayType == 6011011,
        "5.4.1 ErrorCode values mismatch");

    static string ApiUri<T>() => typeof(T).GetCustomAttribute<OrtegaApiAttribute>()?.Uri ?? "";
    Require(ApiUri<EmberCollectionApi.EmberCollectionGetInfoRequest>() == "emberCollection/getInfo"
            && ApiUri<EmberCollectionApi.EmberCollectionReceiveRewardRequest>() == "emberCollection/receiveReward"
            && ApiUri<GachaApi.BuyRecyclePointTradeCountRequest>() == "gacha/buyRecyclePointTradeCount"
            && ApiUri<GachaApi.ExchangeRecyclePointRequest>() == "gacha/exchangeRecyclePoint"
            && ApiUri<CharacterApi.ShardReversionRequest>() == "character/shardReversion"
            && ApiUri<ItemApi.BulkUseItemRequest>() == "item/bulkUseItem"
            && ApiUri<EquipmentApi.ExchangeStarMaterialRequest>() == "equipment/exchangeStarMaterial",
        "5.4.1 OrtegaApi route attributes mismatch");

    // New MasterBook tables + updated MasterBooks (5.4.1 and legacy payloads)
    var emberTable = new EmberCollectionTable();
    Require(emberTable.Load(MessagePackSerializer.ConvertFromJson("""
        [
          {"Id":1,"Value":15,"RewardType":1,"RewardItemList":[{"RarityFlags":0,"Item":{"ItemType":55,"ItemId":3,"ItemCount":3}}],"ParameterRewardInfo":null,"ShopProductDefaultId":0,"DisplayValue":500},
          {"Id":11,"Value":200,"RewardType":2,"RewardItemList":null,"ParameterRewardInfo":{"BaseParameterChangeInfos":[],"BattleParameterChangeInfos":[{"BattleParameterType":2,"ChangeParameterType":1,"Value":3000}]},"ShopProductDefaultId":690,"DisplayValue":500}
        ]
        """)), "EmberCollectionTable failed to load 5.4.1 payload");
    Require(emberTable.GetById(1)?.RewardItemList?[0].Item.ItemType == ItemType.FunctionTicket
            && emberTable.GetById(11)?.RewardType == EmberCollectionRewardType.Parameter
            && emberTable.GetById(11)?.ParameterRewardInfo?.BattleParameterChangeInfos?[0].Value == 3000,
        "EmberCollectionMB decoded fields mismatch");

    var redirectTable = new FeatureRedirectSettingsTable();
    Require(redirectTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":1001,"TextKey":"[RedirectSettings1]","DisplayType":1,"TransferDetailInfo":{"TransferSpotType":161,"NumberInfo1":0,"NumberInfo2":0,"StringInfo":null},"SortOrder":1}]
        """)), "FeatureRedirectSettingsTable failed to load 5.4.1 payload");
    Require(redirectTable.GetById(1001)?.DisplayType == FeatureRedirectDisplayType.RecycleGachaCharacterFragment
            && redirectTable.GetById(1001)?.TransferDetailInfo?.TransferSpotType == TransferSpotType.ShardReversion,
        "FeatureRedirectSettingsMB decoded fields mismatch");

    var charNew = MessagePackSerializer.Deserialize<CharacterMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":142,"ElementType":7,"NameKey":"[Char142]","IsCollaborationCharacter":true}"""));
    var charLegacy = MessagePackSerializer.Deserialize<CharacterMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":1,"ElementType":1,"NameKey":"[Char1]"}"""));
    Require(charNew.ElementType == ElementType.Star && charNew.IsCollaborationCharacter && !charLegacy.IsCollaborationCharacter,
        "CharacterMB 5.4.1 / legacy IsCollaborationCharacter decode mismatch");

    var rankUpNew = MessagePackSerializer.Deserialize<CharacterRankUpMaterialMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":301,"ElementClassification":3,"UpType":4,"RankFlags":8,"MaterialRankItem":{"ItemType":53,"ItemId":1,"ItemCount":60},"RankUpResultRarityFlags":16}"""));
    var rankUpLegacy = MessagePackSerializer.Deserialize<CharacterRankUpMaterialMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":1,"ElementClassification":1,"UpType":1,"RankFlags":8,"MaterialRankFlags":8,"RankUpResultRarityFlags":16}"""));
    Require(rankUpNew.ElementClassification == ElementClassificationType.StarElement
            && rankUpNew.UpType == RankUpType.Item
            && rankUpNew.MaterialRankItem is { ItemType: ItemType.StarMaterial, ItemId: 1, ItemCount: 60 }
            && rankUpLegacy.MaterialRankItem == null,
        "CharacterRankUpMaterialMB 5.4.1 / legacy MaterialRankItem decode mismatch");

    var tabNew = MessagePackSerializer.Deserialize<TradeShopTabMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":1,"TabNameKey":"[Shop1]","IsManualUpdate":true,"ManualUpdateCurrencyCount":100,"ManualUpdateItem":{"ItemType":55,"ItemId":5,"ItemCount":1}}"""));
    var tabLegacy = MessagePackSerializer.Deserialize<TradeShopTabMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":2,"TabNameKey":"[Shop2]","IsManualUpdate":false}"""));
    Require(tabNew.ManualUpdateItem is { ItemType: ItemType.FunctionTicket, ItemId: 5, ItemCount: 1 } && tabLegacy.ManualUpdateItem == null,
        "TradeShopTabMB 5.4.1 / legacy ManualUpdateItem decode mismatch");

    // Updated & new HTTP DTOs and UserSyncData merge
    var emberInfo = MessagePackSerializer.Deserialize<EmberCollectionApi.EmberCollectionGetInfoResponse>(MessagePackSerializer.ConvertFromJson(
        """{"PackInfoList":[{"EmberCollectionId":11,"ElapsedDayCount":2,"LocalEndTimestamp":1700000000,"ShopProductDefault":{"MBId":690}}],"DisplayFeatureRedirectSettingsIdList":[2001,2002],"UserSyncData":{"EmberCollectionSyncData":{"TotalPoint":210,"IsTransitioned":true,"LastTransitionPoint":200,"ReceivedRewardIdList":[1,2]}}}"""));
    Require(emberInfo.PackInfoList?.Count == 1 && emberInfo.PackInfoList[0].ShopProductDefault?.MBId == 690
            && emberInfo.DisplayFeatureRedirectSettingsIdList?.SequenceEqual([2001L, 2002L]) == true
            && emberInfo.UserSyncData?.EmberCollectionSyncData is { TotalPoint: 210, IsTransitioned: true, LastTransitionPoint: 200 },
        "EmberCollectionGetInfoResponse decode mismatch");

    var merged = new UserSyncData();
    merged.UserItemEditorMergeUserSyncData(emberInfo.UserSyncData);
    Require(merged.EmberCollectionSyncData is { TotalPoint: 210 } && merged.EmberCollectionSyncData.ReceivedRewardIdList?.SequenceEqual([1L, 2L]) == true,
        "UserSyncData merge did not propagate EmberCollectionSyncData");
    emberInfo.UserSyncData!.EmberCollectionSyncData!.ReceivedRewardIdList!.Add(99);
    Require(merged.EmberCollectionSyncData!.ReceivedRewardIdList!.Count == 2,
        "UserSyncData EmberCollectionSyncData merge should copy ReceivedRewardIdList");

    var gachaList = MessagePackSerializer.Deserialize<GachaApi.GetListResponse>(MessagePackSerializer.ConvertFromJson(
        """{"RecyclePointInfo":{"GachaCaseId":50001,"RemainingTradeCount":30},"DisplayFeatureRedirectSettingsIdList":[1001,1002]}"""));
    Require(gachaList.RecyclePointInfo is { GachaCaseId: 50001, RemainingTradeCount: 30 }
            && gachaList.DisplayFeatureRedirectSettingsIdList?.SequenceEqual([1001L, 1002L]) == true,
        "Gacha GetListResponse 5.4.1 decode mismatch");

    var drawResp = MessagePackSerializer.Deserialize<GachaApi.DrawResponse>(MessagePackSerializer.ConvertFromJson(
        """{"GachaRewardItemList":[{"ItemType":6,"ItemId":142,"ItemCount":1,"IsFirstGachaLotteryItem":true,"ItemSideResult":{"ChangedItemList":[{"ItemType":53,"ItemId":1,"ItemCount":60}],"AdditionalItem":{"ItemType":58,"ItemId":1,"ItemCount":10}}}],"CharacterShardReversionItemList":[{"ItemType":7,"ItemId":1,"ItemCount":60}]}"""));
    Require(drawResp.GachaRewardItemList?[0] is { IsFirstGachaLotteryItem: true, ItemSideResult.ChangedItemList.Count: 1, ItemSideResult.AdditionalItem.ItemType: ItemType.RecyclePoint }
            && drawResp.CharacterShardReversionItemList?[0] is { ItemType: ItemType.CharacterFragment, ItemCount: 60 },
        "Gacha DrawResponse 5.4.1 decode mismatch");

    var drawReq = MessagePackSerializer.Deserialize<GachaApi.DrawRequest>(MessagePackSerializer.Serialize(
        new GachaApi.DrawRequest { GachaButtonId = 99, IsAutoShardReversion = true }));
    var chestReq = MessagePackSerializer.Deserialize<ItemApi.OpenTreasureChestRequest>(MessagePackSerializer.Serialize(
        new ItemApi.OpenTreasureChestRequest { TreasureChestId = 7, OpenCount = 1, IsAutoShardReversion = true }));
    Require(drawReq.IsAutoShardReversion && chestReq.IsAutoShardReversion,
        "IsAutoShardReversion round-trip failed on DrawRequest / OpenTreasureChestRequest");

    var presentResp = MessagePackSerializer.Deserialize<PresentApi.ReceiveItemResponse>(MessagePackSerializer.ConvertFromJson(
        """{"ResultItems":[{"Item":{"ItemType":53,"ItemId":1,"ItemCount":60}}],"PresentResultItems":[{"PresentItem":{"Item":{"ItemType":6,"ItemId":142,"ItemCount":1}},"ItemSideResult":{"ChangedItemList":[{"ItemType":53,"ItemId":1,"ItemCount":60}]}}]}"""));
    Require(presentResp.ResultItems?.Count == 1
            && presentResp.PresentResultItems?[0].ItemSideResult?.ChangedItemList?[0] is { ItemType: ItemType.StarMaterial, ItemCount: 60 },
        "Present ReceiveItemResponse 5.4.1 decode mismatch");

    var shopProd = MessagePackSerializer.Deserialize<ShopProductInfo>(MessagePackSerializer.ConvertFromJson(
        """{"ShopProductType":3,"ShopProductEmberCollection":{"PackInfoList":[{"EmberCollectionId":11}]},"ShopProductEmberPack":{"ShopProductDefaultList":[{"MBId":700}]}}"""));
    Require(shopProd.ShopProductType == ShopProductType.EmberCollection
            && shopProd.ShopProductEmberCollection?.PackInfoList?[0].EmberCollectionId == 11
            && shopProd.ShopProductEmberPack?.ShopProductDefaultList?[0].MBId == 700,
        "ShopProductInfo 5.4.1 EmberCollection/EmberPack decode mismatch");

    var boxDto = MessagePackSerializer.Deserialize<UserBoxSizeDtoInfo>(MessagePackSerializer.ConvertFromJson(
        """{"CharacterBoxSizeId":5,"TicketFrameCount":10,"PlayerId":1}"""));
    var llDto = MessagePackSerializer.Deserialize<UserLevelLinkDtoInfo>(MessagePackSerializer.ConvertFromJson(
        """{"PartyLevel":400,"BuyFrameCount":5,"TicketFrameCount":2}"""));
    Require(boxDto.TicketFrameCount == 10 && llDto.TicketFrameCount == 2,
        "TicketFrameCount decode mismatch on UserBoxSizeDtoInfo / UserLevelLinkDtoInfo");

    var shardResp = MessagePackSerializer.Deserialize<CharacterApi.ShardReversionResponse>(MessagePackSerializer.ConvertFromJson(
        """{"RemovedEquipmentList":[{"ItemId":10}],"ResultItems":[{"ItemType":7,"ItemId":1,"ItemCount":60}]}"""));
    var bulkResp = MessagePackSerializer.Deserialize<ItemApi.BulkUseItemResponse>(MessagePackSerializer.ConvertFromJson(
        """{"RewardItemList":[{"Item":{"ItemType":55,"ItemId":2,"ItemCount":5}}]}"""));
    var starMatResp = MessagePackSerializer.Deserialize<EquipmentApi.ExchangeStarMaterialResponse>(MessagePackSerializer.ConvertFromJson(
        """{"ResultItem":{"ItemType":53,"ItemId":2,"ItemCount":10}}"""));
    Require(shardResp.RemovedEquipmentList?[0].EquipmentId == 10
            && shardResp.ResultItems?[0].ItemCount == 60
            && bulkResp.RewardItemList?[0].Item.ItemType == ItemType.FunctionTicket
            && starMatResp.ResultItem is { ItemType: ItemType.StarMaterial, ItemId: 2, ItemCount: 10 },
        "5.4.1 ShardReversion / BulkUseItem / ExchangeStarMaterial response decode mismatch");

    // 5.4.1 new ItemTypes (StarMaterial, FunctionTicket, RecyclePoint): ItemUtil, ToUserItemInfo and AtlasManager.GetItemIcon
    Masters.TextResourceTable.Load(MessagePackSerializer.ConvertFromJson("""
        [
          {"StringKey":"[StarMatName]","Text":"Ember of Growth"},
          {"StringKey":"[StarMatDesc]","Text":"Star material desc"},
          {"StringKey":"[FuncTicketName]","Text":"Quick Battle Ticket"},
          {"StringKey":"[FuncTicketDesc]","Text":"Function ticket desc"},
          {"StringKey":"[RecyclePointName]","Text":"Hope Sliver"},
          {"StringKey":"[RecyclePointDesc]","Text":"Recycle point desc"}
        ]
        """));
    Masters.ItemTable.Load(MessagePackSerializer.ConvertFromJson("""
        [
          {"Id":5301,"ItemType":53,"ItemId":1,"NameKey":"[StarMatName]","DescriptionKey":"[StarMatDesc]","ItemRarityFlags":64,"IconId":5301,"MaxItemCount":0},
          {"Id":5501,"ItemType":55,"ItemId":1,"NameKey":"[FuncTicketName]","DescriptionKey":"[FuncTicketDesc]","ItemRarityFlags":64,"IconId":5501,"MaxItemCount":0},
          {"Id":5801,"ItemType":58,"ItemId":1,"NameKey":"[RecyclePointName]","DescriptionKey":"[RecyclePointDesc]","ItemRarityFlags":64,"IconId":5801,"MaxItemCount":0}
        ]
        """));
    var atlas541 = Construct<MementoMori.WebUI.UI.AtlasManager>(new Writable<GameConfig>(new()));
    foreach (var (itemType, expectedName, expectedDesc, expectedIcon) in new (ItemType, string, string, string)[]
    {
        (ItemType.StarMaterial, "Ember of Growth", "Star material desc", "Item_5301.png"),
        (ItemType.FunctionTicket, "Quick Battle Ticket", "Function ticket desc", "Item_5501.png"),
        (ItemType.RecyclePoint, "Hope Sliver", "Recycle point desc", "Item_5801.png")
    })
    {
        Require(MementoMori.Ortega.Common.Utils.ItemUtil.GetItemName(itemType, 1) == expectedName
                && MementoMori.Ortega.Common.Utils.ItemUtil.GetItemRarity(itemType, 1) == ItemRarityFlags.SR.ToString(),
            $"ItemUtil failed to resolve {itemType}:1");
        Require(MementoMori.Ortega.Common.Utils.ItemUtil.GetItemName(itemType, 999) == $"{itemType}:999"
                && MementoMori.Ortega.Common.Utils.ItemUtil.GetItemRarity(itemType, 999) == $"{itemType}:999",
            $"ItemUtil missing-row fallback mismatch for {itemType}:999");

        var itemInfo = MementoMori.WebUI.Extensions.UserItemExtensions.ToUserItemInfo(new UserItem { ItemType = itemType, ItemId = 1, ItemCount = 7 });
        Require(itemInfo.Name == expectedName && itemInfo.Description == expectedDesc
                && itemInfo.Count == 7 && itemInfo.ItemRarityFlags == ItemRarityFlags.SR,
            $"ToUserItemInfo mismatch for {itemType}:1");
        var missingInfo = MementoMori.WebUI.Extensions.UserItemExtensions.ToUserItemInfo(new UserItem { ItemType = itemType, ItemId = 999, ItemCount = 2 });
        Require(missingInfo.Name == $"{itemType}:999" && missingInfo.Count == 2,
            $"ToUserItemInfo missing-row fallback mismatch for {itemType}:999");

        Require(atlas541.GetItemIcon(itemType, 1)?.EndsWith($"/AddressableConvertAssets/Icon/Item/{expectedIcon}") == true
                && atlas541.GetItemIcon(itemType, 999) == null,
            $"AtlasManager.GetItemIcon mismatch for {itemType}");
    }

    // AutoRankUpCharacter must skip Star-element characters (whose SR->SR+ uses Item material, not duplicate cards) and characters missing from Master
    Masters.CharacterTable.Load(MessagePackSerializer.ConvertFromJson("""
        [
          {"Id":142,"ElementType":7,"NameKey":"[Char142]","Name2Key":""},
          {"Id":10,"ElementType":1,"NameKey":"[Char10]","Name2Key":""}
        ]
        """));
    var (net, funcs) = CreateOfflineAccount();
    var rankUpTargets = new List<string>();
    ReplaceClient(net, "_httpClient", new HttpClient(new Handler(async (req, _) =>
    {
        if (req.RequestUri!.AbsolutePath.EndsWith("character/rankUp"))
        {
            var body = MessagePackSerializer.Deserialize<CharacterApi.RankUpRequest>(await req.Content!.ReadAsByteArrayAsync());
            rankUpTargets.AddRange(body.RankUpList.Select(x => x.TargetGuid));
            return MsgPackReply(new CharacterApi.RankUpResponse { UserSyncData = new UserSyncData() });
        }
        throw new InvalidOperationException($"Unexpected request {req.RequestUri}");
    })));
    funcs.UserSyncData.UserCharacterDtoInfos =
    [
        new UserCharacterDtoInfo { Guid = "star-1", CharacterId = 142, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new UserCharacterDtoInfo { Guid = "star-2", CharacterId = 142, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new UserCharacterDtoInfo { Guid = "missing-1", CharacterId = 999, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new UserCharacterDtoInfo { Guid = "missing-2", CharacterId = 999, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new UserCharacterDtoInfo { Guid = "blue-1", CharacterId = 10, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new UserCharacterDtoInfo { Guid = "blue-2", CharacterId = 10, RarityFlags = CharacterRarityFlags.SR, Level = 1 }
    ];
    funcs.UserSyncData.UserLevelLinkMemberDtoInfos = [];
    await funcs.AutoRankUpCharacter();
    Require(rankUpTargets.SequenceEqual(["blue-1"]),
        $"AutoRankUpCharacter should skip Star-element and missing-Master characters, got [{string.Join(", ", rankUpTargets)}]");
}

static Task Check550ProtocolAndEquipment()
{
    var profile = MessagePackSerializer.Deserialize<CharacterProfileMB>(MessagePackSerializer.ConvertFromJson("""
        {"Id":550,"Birthday":1225,"BloodType":1,"Height":150,"Weight":40,"CharacterVoiceJPKey":"legacy-jp",
         "CharacterVoiceUSKey":"legacy-us","SearchKeywordsJP":["twins"],"Birthdays":[1225,1226],"BloodTypes":[1,2],
         "Heights":[150,151],"Weights":[40,41],"CharacterVoiceJPKeys":["jp-one","jp-two"],
         "CharacterVoiceUSKeys":["us-one","us-two"],"IsMultipleCharacterDisplay":true,"SwitchButtonNameKeys":["one","two"]}
        """));
    var restored = MessagePackSerializer.Deserialize<CharacterProfileMB>(MessagePackSerializer.Serialize(profile));
    foreach (var value in new[] { profile, restored })
        Require(value.Id == 550 && value.Birthday == 1225 && value.Height == 150 && value.Weight == 40
            && value.CharacterVoiceJPKey == "legacy-jp" && value.CharacterVoiceUSKey == "legacy-us"
            && value.SearchKeywordsJP.SequenceEqual(["twins"]) && value.Birthdays.SequenceEqual([1225, 1226])
            && value.BloodTypes.SequenceEqual([1, 2]) && value.Heights.SequenceEqual([150, 151])
            && value.Weights.SequenceEqual([40, 41]) && value.CharacterVoiceJPKeys.SequenceEqual(["jp-one", "jp-two"])
            && value.CharacterVoiceUSKeys.SequenceEqual(["us-one", "us-two"]) && value.IsMultipleCharacterDisplay
            && value.SwitchButtonNameKeys.SequenceEqual(["one", "two"]),
            "5.5.0 multi-character profile fields or legacy scalar fields were lost during serialization");
    var legacy = MessagePackSerializer.Deserialize<CharacterProfileMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":1,"Birthday":101,"Height":160,"Weight":45,"CharacterVoiceJPKey":"single"}"""));
    Require(legacy.Birthday == 101 && legacy.Height == 160 && legacy.Weight == 45 && legacy.CharacterVoiceJPKey == "single"
        && !legacy.IsMultipleCharacterDisplay && legacy.Birthdays == null && legacy.BloodTypes == null
        && legacy.Heights == null && legacy.Weights == null && legacy.CharacterVoiceJPKeys == null
        && legacy.CharacterVoiceUSKeys == null && legacy.SwitchButtonNameKeys == null,
        "Historical character profiles require 5.5.0 fields or acquire multi-character values");
    var effects = MessagePackSerializer.Deserialize<Effect[]>(MessagePackSerializer.ConvertFromJson(
        """[{"EffectType":1029,"EffectValue":20},{"EffectType":5029,"EffectValue":30},{"EffectType":5030,"EffectValue":40}]"""));
    Require(effects.Select(e => e.EffectType).SequenceEqual([EffectType.ReceiveElementBonusDown, EffectType.ElementBonusDown, EffectType.ReceiveElementBonusUp]),
        "5.5.0 element bonus effect numbers drifted");
    var unlock = MessagePackSerializer.Deserialize<OpenContentMB>(MessagePackSerializer.ConvertFromJson(
        """{"Id":1,"OpenContentType":5,"OpenContentValue":120}"""));
    Require(unlock.OpenContentType == OpenContentType.MaxCharacterLevel && unlock.OpenContentValue == 120,
        "Maximum character level unlock used reserved value 4 or lost its threshold");
    var maintenance = MessagePackSerializer.Deserialize<MaintenanceFunctionType[]>(MessagePackSerializer.ConvertFromJson("[52,53,54]"));
    Require(maintenance.SequenceEqual([MaintenanceFunctionType.WebStoreMerPay, MaintenanceFunctionType.WebStoreAeonPay, MaintenanceFunctionType.WebStoreAtokara]),
        "5.5.0 web-store maintenance numbers drifted");

    var equipmentBefore = MessagePackSerializer.Serialize(Masters.EquipmentTable.GetArray());
    var spheresBefore = MessagePackSerializer.Serialize(Masters.SphereTable.GetArray());
    try
    {
        Masters.EquipmentTable.Load(MessagePackSerializer.ConvertFromJson("""
            [{"Id":5501,"SlotType":1,"EquipmentSetId":8},{"Id":5502,"SlotType":2,"EquipmentSetId":8}]
            """));
        var sync = new UserSyncData
        {
            UserEquipmentDtoInfos =
            [
                new() { Guid = "weapon", CharacterGuid = "hero", EquipmentId = 5501 },
                new() { Guid = "sub", CharacterGuid = "hero", EquipmentId = 5502 },
                new() { Guid = "unknown", CharacterGuid = "hero", EquipmentId = 5599 },
                new() { Guid = "other", CharacterGuid = "another-hero", EquipmentId = 5501 }
            ],
            UserItemDtoInfo =
            [
                new() { ItemType = ItemType.Sphere, ItemId = 5501, ItemCount = 2 },
                new() { ItemType = ItemType.Sphere, ItemId = 5599, ItemCount = 3 },
                new() { ItemType = ItemType.Sphere, ItemId = 5502, ItemCount = 0 },
                new() { ItemType = ItemType.Gold, ItemId = 5501, ItemCount = 1 }
            ]
        };
        var slots = sync.GetUserEquipmentDtoInfoSlotTypeDictionaryByCharacterGuid("hero");
        Require(slots.Count == Enum.GetValues<EquipmentSlotType>().Length
            && slots[EquipmentSlotType.Weapon]?.Guid == "weapon" && slots[EquipmentSlotType.Sub]?.Guid == "sub"
            && slots[EquipmentSlotType.Gauntlet] == null,
            "A missing equipment master erased valid equipment or empty slots");
        Require(sync.GetChangedSetEquipmentCount("hero", 8, EquipmentSlotType.Gauntlet) == 3
            && sync.GetChangedSetEquipmentCount("hero", 8, EquipmentSlotType.Weapon) == 2
            && sync.GetChangedSetEquipmentCount("hero", 9, EquipmentSlotType.Weapon) == 1
            && sync.GetChangedSetEquipmentCount("", 8, EquipmentSlotType.Weapon) == 0
            && sync.GetChangedSetEquipmentCount("hero", 0, EquipmentSlotType.Weapon) == 0,
            "Prospective set count lost the replacement slot or counted unknown/other-character equipment");
        Masters.EquipmentTable.Load(MessagePackSerializer.ConvertFromJson("[]"));
        Require(sync.GetUserEquipmentDtoInfoSlotTypeDictionaryByCharacterGuid("hero").Values.All(v => v == null)
            && sync.GetChangedSetEquipmentCount("hero", 8, EquipmentSlotType.Gauntlet) == 1,
            "Unavailable equipment masters crash the slot list or the prospective set count");
        Masters.SphereTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":5501},{"Id":5502}]"""));
        var spheres = sync.GetSpheres();
        Require(spheres.Count == 1 && spheres[0].Item1.ItemId == 5501 && spheres[0].Item1.ItemCount == 2 && spheres[0].Item2.Id == 5501,
            "Sphere list includes missing masters, empty stacks or unrelated items");
    }
    finally
    {
        Masters.EquipmentTable.Load(equipmentBefore);
        Masters.SphereTable.Load(spheresBefore);
    }
    return Task.CompletedTask;
}

static async Task CheckRankUpTeams()
{
    Masters.CharacterTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":1,"ElementType":1,"NameKey":"[SR]"},{"Id":2,"ElementType":2,"NameKey":"[R]"},{"Id":3,"ElementType":3,"NameKey":"[SR2]"}]
        """));
    var sent = new List<CharacterRankUpMaterialInfo>();
    UserSyncData nextUpdate = new()
    {
        UserDeckDtoInfos = [new() { DeckUseContentType = DeckUseContentType.Boss, DeckNo = 2, UserCharacterGuid1 = "newly-deployed" }]
    };
    var (network, funcs) = CreateOfflineAccount(handler: async (request, token) =>
    {
        Require(request.RequestUri!.AbsolutePath.EndsWith("/character/rankUp"), "Unexpected rank-up request");
        var body = MessagePackSerializer.Deserialize<CharacterApi.RankUpRequest>(await request.Content!.ReadAsByteArrayAsync(token));
        sent.AddRange(body.RankUpList);
        var update = body.RankUpList.Single().TargetGuid == "auto" ? nextUpdate : new UserSyncData();
        return MsgPackReply(new CharacterApi.RankUpResponse { UserSyncData = update });
    });
    using var networkLifetime = network;
    using var funcsLifetime = funcs;
    var data = funcs.UserSyncData;
    data.UserDeckDtoInfos =
    [
        new() { DeckUseContentType = DeckUseContentType.Auto, DeckNo = 1, UserCharacterGuid1 = "auto" },
        new() { DeckUseContentType = DeckUseContentType.Auto, DeckNo = 2, UserCharacterGuid5 = "auto-2" },
        new() { DeckUseContentType = DeckUseContentType.Boss, UserCharacterGuid3 = "boss" }
    ];
    data.UserLevelLinkMemberDtoInfos = [new() { UserCharacterGuid = "linked" }];
    data.UserCharacterDtoInfos =
    [
        new() { Guid = "spare", CharacterId = 1, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new() { Guid = "auto", CharacterId = 1, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new() { Guid = "spare-sr", CharacterId = 3, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new() { Guid = "newly-deployed", CharacterId = 3, RarityFlags = CharacterRarityFlags.SR, Level = 1 },
        new() { Guid = "boss", CharacterId = 2, RarityFlags = CharacterRarityFlags.R, Level = 10 },
        new() { Guid = "auto-2", CharacterId = 2, RarityFlags = CharacterRarityFlags.R, Level = 1 },
        new() { Guid = "locked", CharacterId = 2, RarityFlags = CharacterRarityFlags.R, Level = 1, IsLocked = true },
        new() { Guid = "linked", CharacterId = 2, RarityFlags = CharacterRarityFlags.R, Level = 1 },
        new() { Guid = "spare-r", CharacterId = 2, RarityFlags = CharacterRarityFlags.R, Level = 1 }
    ];
    await funcs.AutoRankUpCharacter();
    Require(sent is [{ TargetGuid: "auto", MaterialGuid1: "spare", MaterialGuid2: null },
                     { TargetGuid: "newly-deployed", MaterialGuid1: "spare-sr", MaterialGuid2: null }],
        "Rank-up consumed a protected character or skipped an eligible target");
    var originalCards = data.UserCharacterDtoInfos;
    foreach (var update in new UserSyncData[]
    {
        new() { DeletedCharacterGuidList = ["spare-sr"] },
        new() { UserCharacterDtoInfos = [new() { Guid = "spare-sr", CharacterId = 3, RarityFlags = CharacterRarityFlags.SR, Level = 1, IsLocked = true }] },
        new() { UserCharacterDtoInfos = [new() { Guid = "spare-sr", CharacterId = 3, RarityFlags = CharacterRarityFlags.SRPlus, Level = 1 }] }
    })
    {
        sent.Clear();
        data.UserCharacterDtoInfos = originalCards.ToList();
        nextUpdate = update;
        await funcs.AutoRankUpCharacter();
        Require(sent is [{ TargetGuid: "auto" }], "Another group used a card removed, locked or promoted by the preceding response");
    }
    sent.Clear();
    data.UserCharacterDtoInfos.RemoveAll(c => c.CharacterId != 2);
    data.UserCharacterDtoInfos.Add(new() { Guid = "spare-r2", CharacterId = 2, RarityFlags = CharacterRarityFlags.R, Level = 1 });
    await funcs.AutoRankUpCharacter();
    Require(sent is [{ TargetGuid: "boss", MaterialGuid1: "spare-r", MaterialGuid2: "spare-r2" }],
        "The boss team member should rank up using only the two spare R cards");
}

static void LoadBattleFixture(UserSyncData data)
{
    Masters.CharacterTable.Load(MessagePackSerializer.ConvertFromJson("""
        [
          {"Id":1,"NameKey":"Hero","JobFlags":1,"RarityFlags":8,"ElementType":1,
           "BaseParameterCoefficient":{"Muscle":1,"Health":1,"Energy":1,"Intelligence":1},
           "InitialBattleParameter":{"HP":-3,"Avoidance":-2,"HpDrain":500,"DamageEnhance":73,"CriticalDamageEnhance":250,
                                     "PhysicalCriticalDamageRelax":14,"MagicCriticalDamageRelax":17,"DebuffResist":12}},
          {"Id":2,"NameKey":"Second","JobFlags":1,"RarityFlags":8,"ElementType":1,"BaseParameterCoefficient":{"Muscle":1},"InitialBattleParameter":{}},
          {"Id":3,"NameKey":"Third","JobFlags":1,"RarityFlags":8,"ElementType":1,"BaseParameterCoefficient":{"Muscle":1},"InitialBattleParameter":{}}
        ]
        """));
    Masters.CharacterPotentialTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":1,"CharacterLevel":300,"CharacterSubLevel":0,"TotalBaseParameter":400},
         {"Id":2,"CharacterLevel":300,"CharacterSubLevel":5,"TotalBaseParameter":480}]
        """));
    Masters.CharacterPotentialCoefficientTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":1,"InitialRarityFlags":8,"RarityFlags":512,"RarityCoefficientInfo":{"m":1,"b":0}}]
        """));
    Masters.PlayerRankTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":300,"Rank":300},{"Id":660,"Rank":660,"AttackPowerBonus":7,"AttackPowerPercentBonus":1000,"AvoidanceBonus":9}]
        """));
    Masters.EmberCollectionTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":11,"ParameterRewardInfo":{"BattleParameterChangeInfos":[{"BattleParameterType":2,"ChangeParameterType":1,"Value":3000}]}}]
        """));
    Masters.ElementBonusTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":1,"ConditionType":0,"Phase":1,"BattleParameterChangeInfos":[{"BattleParameterType":2,"ChangeParameterType":2,"Value":1000}]}]
        """));
    Masters.EquipmentTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"Id":1,"NameKey":"Test weapon","SlotType":1,"EquipmentSetId":999,"ExclusiveEffectId":999,"EquipmentExclusiveSkillDescriptionId":999,
          "BattleParameterChangeInfo":{"BattleParameterType":2,"ChangeParameterType":1,"Value":359}}]
        """));
    Masters.EquipmentReinforcementParameterTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"ReinforcementCoefficient":2}]"""));
    Masters.EquipmentLegendSacredTreasureTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"Lv":1,"WeaponAttackPowerPercent":500}]"""));
    Masters.EquipmentMatchlessSacredTreasureTable.Load(MessagePackSerializer.ConvertFromJson("""[{"Id":1,"Lv":1,"WeaponAttackPower":21}]"""));
    data.UserCharacterDtoInfos =
    [
        new() { Guid = "a", CharacterId = 1, RarityFlags = CharacterRarityFlags.LR, Level = 1 },
        new() { Guid = "b", CharacterId = 2, RarityFlags = CharacterRarityFlags.LR, Level = 300 },
        new() { Guid = "c", CharacterId = 3, RarityFlags = CharacterRarityFlags.LR, Level = 300 }
    ];
    data.UserStatusDtoInfo = new() { Rank = 300 };
    data.UserLevelLinkMemberDtoInfos = [new() { UserCharacterGuid = "a" }];
    data.UserLevelLinkDtoInfo = new() { PartyLevel = 300, PartySubLevel = 5 };
    data.UserEquipmentDtoInfos = [];
}

static Task CheckBattleParameters()
{
    var data = new UserSyncData();
    LoadBattleFixture(data);
    var hero = data.GetUserCharacterInfoByUserCharacterGuid("a")!;
    var bonuses = BattleParameterExtension.CalcCharacterParameterInfo([], []);
    var (basis, stats) = hero.CalcCharacterBattleParameter([], bonuses, 660);
    Require(basis.Muscle == 120 && stats is { HP: 1197, AttackPower: 139, Avoidance: 67, DebuffResist: 12,
            PhysicalCriticalDamageRelax: 14, MagicCriticalDamageRelax: 17 },
        "Link sublevel, rank scaling, negative initial values or independent resistance fields were lost");
    Require(Masters.CharacterPotentialTable.GetByLevelAndSubLevel(300, 7)?.TotalBaseParameter == 400
        && Masters.CharacterPotentialTable.GetByLevelAndSubLevel(301, 5) == null,
        "A missing sublevel should only fall back to sublevel zero of the same level");
    var linked = data.UserLevelLinkDtoInfo;
    data.UserLevelLinkDtoInfo = null;
    Require(data.GetUserCharacterInfoByUserCharacterGuid("a") is { Level: 1, SubLevel: 0 } && data.IsLevelLinkMember("a"),
        "Incomplete level-link data must preserve both the original level and rank-up protection");
    data.UserLevelLinkDtoInfo = linked;

    long Power() => BattlePowerCalculatorUtil.GetUserCharactersBattlePower(data, ["a"]);
    var original = Power();
    data.UserItemEditorMergeUserSyncData(new UserSyncData { EmberCollectionSyncData = new() { ReceivedRewardIdList = [11, 99] } });
    Require(Power() == original + 6000, "A claimed +3000 attack ember tier should grant +6000 power, ignoring unknown tiers");
    var weapon = new UserEquipmentDtoInfo { CharacterGuid = "a", EquipmentId = 1, SphereId1 = 999, LegendSacredTreasureLv = 999 };
    data.UserEquipmentDtoInfos = [weapon, new() { CharacterGuid = "a", EquipmentId = 999, MatchlessSacredTreasureLv = 1 }];
    Require(Power() == original + 6000 + 2 * 359, "Unreinforced weapon or missing sphere/equipment/set/treasure master broke the calculation");
    weapon.ReinforcementLv = 1;
    Require(Power() == original + 6000 + 2 * 718, "Equipment reinforcement coefficient was lost");
    weapon.ReinforcementLv = 999;
    weapon.LegendSacredTreasureLv = weapon.MatchlessSacredTreasureLv = 1;
    var (_, equipped) = hero.CalcCharacterBattleParameter(data.UserEquipmentDtoInfos, bonuses, 300);
    Require(equipped.AttackPower == 525, "Expected (120 base + 359 weapon + 21 matchless) multiplied by the 5% legend bonus");
    return Task.CompletedTask;
}

static Task CheckDeckPower()
{
    var data = new UserSyncData();
    LoadBattleFixture(data);
    data.UserDeckDtoInfos =
    [
        new() { DeckUseContentType = DeckUseContentType.Auto, DeckNo = 2, UserCharacterGuid1 = "b" },
        new() { DeckUseContentType = DeckUseContentType.Auto, DeckNo = 1, UserCharacterGuid1 = "a", UserCharacterGuid2 = "b",
            UserCharacterGuid3 = "c", UserCharacterGuid4 = "a", UserCharacterGuid5 = "missing" }
    ];
    long Team(params string[] guids) => BattlePowerCalculatorUtil.GetUserCharactersBattlePower(data, guids.ToList());
    var one = Team("a");
    Require(one > 0 && Team("a", "a", "a", "", "missing") == one, "Repeated or missing slots increased power or triggered an element bonus");
    var second = data.UserCharacterDtoInfos[1];
    second.Level = 301;
    Require(Team("b") == 0 && Team("a", "b", "c") == one + Team("c"), "Missing potential rows must not trigger an element bonus");
    second.Level = 300;
    second.RarityFlags = CharacterRarityFlags.SSR;
    Require(Team("b") == 0 && Team("a", "b", "c") == one + Team("c"), "Missing rarity coefficients must not contribute to deck power");
    second.RarityFlags = CharacterRarityFlags.LR;
    var expected = one + Team("b") + Team("c") + 2 * (12 + 40 + 40); // three Blue characters get +10% attack
    Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.Auto) == expected
        && BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.Auto, deckNo: 2) == Team("b")
        && BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.Auto, deckNo: 9) == 0,
        "Selecting a numbered deck or computing its element bonus failed");
    data.UserDeckDtoInfos.Reverse();
    Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.Auto) == expected, "Default deck changed with response order");
    data.UserItemEditorMergeUserSyncData(new UserSyncData
    {
        UserDeckDtoInfos = [new() { DeckUseContentType = DeckUseContentType.Auto, DeckNo = 2, UserCharacterGuid1 = "a" }]
    });
    Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.Auto, deckNo: 2) == one
        && BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.Auto) == expected,
        "A sparse deck update changed the wrong team");

    data.LockedEquipmentCharacterGuidListMap = [];
    data.LockedUserEquipmentDtoInfoListMap = [];
    foreach (var (content, equipmentLock) in new[]
    {
        (DeckUseContentType.BlueTower, LockEquipmentDeckType.ElementTowerBlue),
        (DeckUseContentType.BattleLeagueDefense, LockEquipmentDeckType.League),
        (DeckUseContentType.GrandBattle, LockEquipmentDeckType.GuildBattle)
    })
    {
        data.UserDeckDtoInfos.Add(new() { DeckUseContentType = content, UserCharacterGuid1 = "a" });
        data.LockedEquipmentCharacterGuidListMap[equipmentLock] = ["a"];
        data.LockedUserEquipmentDtoInfoListMap[equipmentLock] = [new() { CharacterGuid = "a", EquipmentId = 1 }];
        Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, content) == one + 718
            && BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, content, LockEquipmentDeckType.None) == one,
            $"Equipment snapshot or explicit live equipment override failed for {content}");
    }
    data.UserDeckDtoInfos.Add(new() { DeckUseContentType = DeckUseContentType.FriendBattleOffense, UserCharacterGuid1 = "a" });
    Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.FriendBattleOffense) == one,
        "Friendly battles should only use the league snapshot when enabled");
    data.UserItemEditorMergeUserSyncData(new UserSyncData { UserFriendBattleOptionDtoInfo = new() { IsUsedLockEquipmentInOffenseParty = true } });
    Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.FriendBattleOffense) == one + 718,
        "A friendly battle option update did not select the league snapshot");
    data.UserItemEditorMergeUserSyncData(new UserSyncData { LockedEquipmentCharacterGuidListMap = new() { [LockEquipmentDeckType.League] = [] } });
    Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.BattleLeagueDefense) == one,
        "Released equipment was still used after clearing the lock list");
    data.UserStatusDtoInfo.Rank = 9999;
    Require(Team("a") == 0, "A missing rank master should return zero power");
    data.UserStatusDtoInfo = null;
    Require(BattlePowerCalculatorUtil.GetUserDeckBattlePower(data, DeckUseContentType.Auto) == 0, "A missing player status should return zero power");
    return Task.CompletedTask;
}

static async Task CheckCombatTeams()
{
    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/" });
    var config = new Writable<GameConfig>(new());
    var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    var filter = new PvpOption
    {
        SelectStrategy = TargetSelectStrategy.LowestBattlePower,
        CharacterFilters = [new() { CharacterId = 1, FilterStrategy = CharacterFilterStrategy.PropertyMoreThanSelf }]
    };
    var players = new Writable<PlayersOption>(new()
    {
        [1] = new PlayerOption { BattleLeague = filter, LegendLeague = filter }
    });
    var opponents = new List<long>();
    var party = new List<string>();
    var (network, funcs) = CreateOfflineAccount(auth, config, players, manager, handler: async (req, token) =>
    {
        var path = req.RequestUri!.AbsolutePath;
        if (path.EndsWith("/battle/getPvpInfo"))
            return MsgPackReply(new GetPvpInfoResponse
            {
                MatchingRivalList =
                [
                    new() { PlayerInfo = new() { PlayerId = 2 }, DefenseBattlePower = 200, UserCharacterInfoList = [new() { Guid = "opponent", CharacterId = 1 }] },
                    new() { PlayerInfo = new() { PlayerId = 3 }, DefenseBattlePower = 400, UserCharacterInfoList = [] }
                ]
            });
        if (path.EndsWith("/battle/getLegendLeagueInfo"))
            return MsgPackReply(new GetLegendLeagueInfoResponse
            {
                IsInTimeCanChallenge = true,
                MatchingRivalList =
                [
                    new() { PlayerInfo = new() { PlayerId = 2 }, DefenseBattlePower = 200, UserCharacterDtoInfoList = [new() { Guid = "opponent", CharacterId = 1 }] },
                    new() { PlayerInfo = new() { PlayerId = 3 }, DefenseBattlePower = 400, UserCharacterDtoInfoList = [] }
                ]
            });
        if (path.EndsWith("/character/getDetailsInfo"))
            return MsgPackReply(new CharacterApi.GetDetailsInfoResponse { CharacterDetailInfos = [new() { BattleParameter = new() { AttackPower = 200 } }] });
        if (path.EndsWith("/battle/pvpStart"))
        {
            var body = MessagePackSerializer.Deserialize<PvpStartRequest>(await req.Content!.ReadAsByteArrayAsync(token));
            opponents.Add(body.RivalPlayerId);
            return MsgPackReply(new ApiErrorResponse { ErrorCode = ErrorCode.BattlePvpOverLegendLeagueChallengeMaxCount }, "1");
        }
        if (path.EndsWith("/battle/legendLeagueStart"))
        {
            var body = MessagePackSerializer.Deserialize<LegendLeagueStartRequest>(await req.Content!.ReadAsByteArrayAsync(token));
            opponents.Add(body.RivalPlayerId);
            return MsgPackReply(new ApiErrorResponse { ErrorCode = ErrorCode.BattlePvpOverLegendLeagueChallengeMaxCount }, "1");
        }
        if (path.EndsWith("/badge/getCompetitionInfo")) return MsgPackReply(new GetCompetitionInfoResponse());
        if (path.EndsWith("/dungeonBattle/getDungeonBattleInfo"))
            return MsgPackReply(new GetDungeonBattleInfoResponse
            {
                CurrentDungeonBattleLayer = new() { LayerCount = 1, DungeonGrids = [new() { DungeonGridGuid = "fight", DungeonGridId = 3 }] },
                GridBattlePowerDict = [],
                UserDungeonDtoInfo = new() { CurrentGridGuid = "fight", CurrentGridState = DungeonBattleGridState.Selected, DoneRewardClearLayers = [], RelicIds = [] },
                UserDungeonBattleCharacterDtoInfos = [new() { Guid = "a", CurrentHpPerMill = 500 }, new() { Guid = "dead" },
                    new() { Guid = "b", CurrentHpPerMill = 500 }, new() { Guid = "b", CurrentHpPerMill = 500 },
                    new() { Guid = "c", CurrentHpPerMill = 500 }, new() { Guid = "d", CurrentHpPerMill = 500 }, new() { Guid = "e", CurrentHpPerMill = 500 }]
            });
        if (path.EndsWith("/dungeonBattle/execBattle"))
        {
            party = MessagePackSerializer.Deserialize<ExecBattleRequest>(await req.Content!.ReadAsByteArrayAsync(token)).CharacterGuids;
            return MsgPackReply(new ApiErrorResponse { ErrorCode = ErrorCode.DungeonBattleNotOpen }, "1");
        }
        throw new InvalidOperationException($"Unexpected combat request: {path}");
    });
    using var networkLifetime = network;
    using var funcsLifetime = funcs;
    network.PlayerId = 1;
    var data = funcs.UserSyncData;
    LoadBattleFixture(data);
    data.UserBattlePvpDtoInfo = new();
    data.LockedEquipmentCharacterGuidListMap = new() { [LockEquipmentDeckType.League] = ["a"] };
    data.LockedUserEquipmentDtoInfoListMap = new() { [LockEquipmentDeckType.League] = [new() { CharacterGuid = "a", EquipmentId = 1 }] };
    var accounts = (ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!;
    accounts[funcs.UserId] = new Account { Funcs = funcs, NetworkManager = network };
    using var services = new ServiceCollection().AddSingleton(manager).BuildServiceProvider();
    var field = typeof(MementoMori.Common.Services).GetField("_serviceProvider", BindingFlags.Static | BindingFlags.NonPublic)!;
    var previous = field.GetValue(null);
    MementoMori.Common.Services.Setup(services);
    try
    {
        // Self has 479 attack in the locked set and 120 in the live set. The filter threshold is 200.
        await funcs.PvpAuto();
        data.LockedEquipmentCharacterGuidListMap[LockEquipmentDeckType.League] = [];
        await funcs.PvpAuto();
        Require(opponents.SequenceEqual([2L, 3L]), "Arena comparison used cooldown metadata instead of actual equipment locks");

        // Two copies of the same character are deployed in different leagues. Only a has a locked weapon.
        data.LockedEquipmentCharacterGuidListMap[LockEquipmentDeckType.League] = ["a"];
        data.UserCharacterDtoInfos.Insert(0, new() { Guid = "copy", CharacterId = 1, RarityFlags = CharacterRarityFlags.LR, Level = 300 });
        data.UserDeckDtoInfos =
        [
            new() { DeckUseContentType = DeckUseContentType.BattleLeagueOffense, DeckNo = 2, UserCharacterGuid1 = "copy" },
            new() { DeckUseContentType = DeckUseContentType.BattleLeagueOffense, DeckNo = 1, UserCharacterGuid2 = "a" },
            new() { DeckUseContentType = DeckUseContentType.LegendLeagueOffense, UserCharacterGuid1 = "copy" }
        ];
        opponents.Clear();
        await funcs.PvpAuto();
        await funcs.LegendLeagueAuto();
        data.UserCharacterDtoInfos.Reverse();
        await funcs.PvpAuto();
        await funcs.LegendLeagueAuto();
        Require(opponents.SequenceEqual([2L, 3L, 2L, 3L]),
            $"Arena filter used the wrong copy of the attacker, got [{string.Join(", ", opponents)}]");

        Masters.DungeonBattleGridTable.Load(MessagePackSerializer.ConvertFromJson(
            $$"""[{"Id":3,"DungeonGridType":{{(int)DungeonBattleGridType.BattleNormal}}}]"""));
        data.UserDeckDtoInfos = [new() { DeckUseContentType = DeckUseContentType.DungeonBattle, UserCharacterGuid1 = "a", UserCharacterGuid2 = "a", UserCharacterGuid3 = "dead" }];
        await Throws<ApiErrorException>(() => funcs.AutoDungeonBattle(_ => { }, CancellationToken.None));
        Require(party.Count == 5 && party[0] == "a" && party.ToHashSet().SetEquals(["a", "b", "c", "d", "e"]),
            "Duplicate slots, dead characters or duplicate reinforcements displaced an available character");
    }
    finally { field.SetValue(null, previous); }
}

static async Task CheckBattleViews()
{
    var auth = new Writable<AuthOption>(new() { Accounts = [new AccountInfo { UserId = 1 }] });
    var config = new Writable<GameConfig>(new());
    var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    var (network, funcs) = CreateOfflineAccount(auth, config, manager: manager);
    using var networkLifetime = network;
    using var funcsLifetime = funcs;
    funcs.UserId = 1;
    funcs.LoginOk = true;
    LoadBattleFixture(funcs.UserSyncData);
    Masters.TextResourceTable.Load(MessagePackSerializer.ConvertFromJson("""
        [{"StringKey":"[BattleParameterPercentFormat]","Text":"{0:0.0}%"}]
        """));
    var accounts = (ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!;
    accounts[1] = new Account { AccountInfo = auth.Value.Accounts[0], Funcs = funcs, NetworkManager = network };
    await using var services = new ServiceCollection().AddLogging().AddSingleton(manager).AddScoped<AccountSelection>()
        .AddSingleton<IWritableOptions<GameConfig>>(config)
        .AddSingleton(Construct<MementoMori.WebUI.UI.AtlasManager>(config))
        .AddSingleton<IJSRuntime, ChatJsStub>().AddSingleton<NavigationManager, ChatNavigation>()
        .AddMudServices().BuildServiceProvider();
    var field = typeof(MementoMori.Common.Services).GetField("_serviceProvider", BindingFlags.Static | BindingFlags.NonPublic)!;
    var previous = field.GetValue(null);
    MementoMori.Common.Services.Setup(services);
    try
    {
        var before = BattlePowerCalculatorUtil.GetUserCharacterBattlePower(1, "a");
        funcs.UserSyncData.EmberCollectionSyncData = new() { ReceivedRewardIdList = [11] };
        Require(BattlePowerCalculatorUtil.GetUserCharacterBattlePower(1, funcs.UserSyncData.UserCharacterDtoInfos[0]) == before + 6000,
            "Character page's single-character calculation omitted the ember bonus");
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var character = (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Character>()).ToHtmlString();
            var percent = 5.0.ToString("0.0") + "%";
            Require(character.Contains($">{percent}</dd>") && character.Contains(">73</dd>"),
                "Character stats must show HP drain as a percentage and damage enhancement as a flat value");
            funcs.UserSyncData.UserLevelLinkDtoInfo = null;
            funcs.UserSyncData.UserCharacterDtoInfos[0].Level = 80;
            var partial = (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Pages.Character>()).ToHtmlString();
            Require(partial.Contains("Lv 80</span>") && partial.Contains("Hero Lv.80") && !partial.Contains("Lv 0</span>"),
                "Partial level-link data showed level zero on the character page");
            var weapon = new UserEquipmentDtoInfo { EquipmentId = 1, LegendSacredTreasureLv = 999, MatchlessSacredTreasureLv = 999, SphereId1 = 999 };
            async Task<string> RenderWeapon()
            {
                var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["EquipmentDtoInfo"] = weapon });
                return (await renderer.RenderComponentAsync<MementoMori.BlazorShared.Components.EquipmentInfo>(parameters)).ToHtmlString();
            }
            var html = await RenderWeapon();
            Require(html.Contains(">359</dd>") && !html.Contains("[EquipmentSacredTreasureBonusLabel]") && !html.Contains("[CharacterEquipmentSeriesEffect]"),
                "Missing set, exclusive, sphere or treasure data hid the base effect or produced empty sections");
            weapon.LegendSacredTreasureLv = 1;
            weapon.ReinforcementLv = 1;
            html = await RenderWeapon();
            Require(html.Contains(">718</dd>") && html.Contains($">{percent}</strong>"),
                "A missing matchless level hid a valid legend effect or reinforcement");
        });
    }
    finally { field.SetValue(null, previous); }
}

static Task CheckExecutionLogClear()
{
    var (_, funcs) = CreateOfflineAccount();
    var changeCount = 0;
    funcs.MesssageList.CollectionChanged += (_, _) => changeCount++;
    funcs.ClearLogs();
    Require(changeCount == 0 && funcs.MesssageList.Count == 0, "ClearLogs on empty list should be a no-op");
    lock (funcs.MesssageList)
    {
        funcs.MesssageList.Insert(0, new LogEntry(DateTime.Now, "line 1", false));
        funcs.MesssageList.Insert(0, new LogEntry(DateTime.Now, "line 2", true));
    }
    Require(funcs.MesssageList.Count == 2, "Expected two test log entries");
    var beforeClear = changeCount;
    funcs.ClearLogs();
    Require(funcs.MesssageList.Count == 0 && changeCount == beforeClear + 1, "ClearLogs did not clear MesssageList cleanly");
    return Task.CompletedTask;
}

static async Task CheckHomeStaleRefresh()
{
    var (network, funcs) = CreateOfflineAccount();
    Field(network, "_apiHost").SetValue(network, new Uri("http://offline.invalid/"));
    var mypageCalls = 0;
    var missionCalls = 0;
    var guildCalls = 0;
    var mypageGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var mypageEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var gateFirst = false;

    using var client = new HttpClient(new Handler(async (req, ct) =>
    {
        var p = req.RequestUri!.AbsolutePath;
        if (p.EndsWith("/user/getMypage"))
        {
            var n = Interlocked.Increment(ref mypageCalls);
            if (gateFirst && n == 1)
            {
                mypageEntered.TrySetResult();
                await mypageGate.Task.WaitAsync(ct);
            }
            return MsgPackResponse(new MementoMori.Ortega.Share.Data.ApiInterface.User.GetMypageResponse
            {
                ExistNotReceivedMissionReward = n == 1,
                MypageInfo = new() { MypageIconInfos = [] }
            });
        }
        if (p.EndsWith("/guildInfo/getGuildId"))
        {
            Interlocked.Increment(ref guildCalls);
            return MsgPackResponse(new MementoMori.Ortega.Share.Data.ApiInterface.Guild.GetGuildIdResponse { GuildId = 0 });
        }
        if (p.EndsWith("/mission/getMissionInfo"))
        {
            Interlocked.Increment(ref missionCalls);
            return MsgPackResponse(new MementoMori.Ortega.Share.Data.ApiInterface.Mission.GetMissionInfoResponse
            {
                MissionInfoDict = new Dictionary<MissionGroupType, MementoMori.Ortega.Share.Data.Mission.MissionInfo>()
            });
        }
        throw new InvalidOperationException($"Unexpected request: {p}");
    }));
    ReplaceClient(network, "_httpClient", client);

    // 1. Logged out: must not call any API.
    funcs.LoginOk = false;
    await funcs.RefreshHomeIfStaleAsync(TimeSpan.FromMinutes(2));
    Require(mypageCalls == 0 && missionCalls == 0, "RefreshHomeIfStaleAsync fired while logged out");

    // 2. Single-flight + initial stale refresh when logged in.
    funcs.LoginOk = true;
    gateFirst = true;
    var first = funcs.RefreshHomeIfStaleAsync(TimeSpan.FromMinutes(2));
    await mypageEntered.Task;
    var duplicate = funcs.RefreshHomeIfStaleAsync(TimeSpan.FromMinutes(2));
    await duplicate; // skipped immediately while first is in flight
    mypageGate.TrySetResult();
    await first;
    Require(mypageCalls == 1 && missionCalls == 1 && guildCalls == 1, $"Expected 1 mypage/mission refresh, got mypage={mypageCalls} mission={missionCalls}");
    Require(funcs.MypageUpdatedAt != default && funcs.MissionInfoUpdatedAt != default, "Freshness timestamps were not recorded");
    Require(funcs.Mypage.ExistNotReceivedMissionReward, "First Mypage snapshot not applied");

    // 3. Within maxAge: must be a no-op (zero extra API calls).
    await funcs.RefreshHomeIfStaleAsync(TimeSpan.FromMinutes(2));
    Require(mypageCalls == 1 && missionCalls == 1, "Fresh cache triggered redundant refresh");

    // 4. Stale (maxAge = 0): refreshes and clears stale red dot.
    await funcs.RefreshHomeIfStaleAsync(TimeSpan.Zero);
    Require(mypageCalls == 2 && missionCalls == 2, "Stale cache did not refresh");
    Require(!funcs.Mypage.ExistNotReceivedMissionReward, "Second Mypage snapshot did not clear red dot");

    // 5. Logout clears freshness timestamps.
    await funcs.Logout();
    Require(funcs.MypageUpdatedAt == default && funcs.MissionInfoUpdatedAt == default && funcs.BountyQuestUpdatedAt == default,
        "Logout did not reset Home freshness timestamps");
}

static async Task CheckStartupAndAccountEmptyState()
{
    // 1. PlatformThemeSync UI ready signal & system dark-mode sync lifecycle.
    var sync = new PlatformThemeSync();
    var readyCount = 0;
    var themeEvents = new List<bool>();
    sync.UiReady += () => readyCount++;
    sync.ThemeChanged += isDark => themeEvents.Add(isDark);
    Require(!sync.IsUiReady, "PlatformThemeSync should start not ready");
    sync.NotifyUiReady();
    Require(sync.IsUiReady && readyCount == 1, "NotifyUiReady did not signal readiness");
    sync.ResetUiReady();
    Require(!sync.IsUiReady, "ResetUiReady did not reset IsUiReady");
    sync.NotifyUiReady();
    Require(sync.IsUiReady && readyCount == 2, "Second NotifyUiReady did not fire after reset");
    // System theme change while Mode=="system" must keep cached IsDark accurate so an explicit switch fires ThemeChanged.
    sync.NotifyTheme("system", false);
    Require(sync.IsDark == false && themeEvents.Count == 1, "Initial system light theme did not fire");
    sync.SyncSystemDarkMode(true);
    Require(sync.IsDark == true && themeEvents.Count == 1, "SyncSystemDarkMode should update IsDark without re-entering ThemeChanged");
    sync.NotifyTheme("light", false);
    Require(sync.IsDark == false && themeEvents.Count == 2 && themeEvents[^1] == false,
        "Explicit light toggle after OS switch to dark was dropped due to stale cached IsDark");
    // Duplicate same-mode/same-polarity call is deduplicated; switching mode ("light" -> "system") with same polarity still notifies host to update UserAppTheme.
    sync.NotifyTheme("light", false);
    Require(themeEvents.Count == 2, "Identical NotifyTheme call should be deduplicated");
    sync.NotifyTheme("system", false);
    Require(sync.Mode == "system" && themeEvents.Count == 3, "Mode-only transition did not notify host to sync UserAppTheme");

    // 2. All new startup & empty-account & keep-alive localization keys must exist directly in EVERY satellite .resx (no English fallback).
    var keys = new[]
    {
        "AccountManagementEmpty", "AppName", "GameAssistant",
        "AndroidKeepAliveTitle", "AndroidKeepAliveText", "AndroidKeepAliveStop",
        "StartupInitializing", "StartupConnecting",
        "StartupCheckingMaster", "StartupUpdatingMasterFormat", "StartupLoadingMaster",
        "StartupOpeningUi", "StartupFailed", "StartupUsingCachedMaster",
        "StartupRetry", "StartupShowDetails", "StartupHideDetails"
    };
    foreach (var culture in new[]
    {
        CultureInfo.InvariantCulture,
        CultureInfo.GetCultureInfo("zh"),
        CultureInfo.GetCultureInfo("zh-Hant"),
        CultureInfo.GetCultureInfo("ja-JP"),
        CultureInfo.GetCultureInfo("ko-KR")
    })
    {
        var set = MementoMori.Common.Localization.ResourceStrings.ResourceManager
            .GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        Require(set != null, $"Missing satellite ResourceSet for culture '{culture.Name}'");
        foreach (var key in keys)
        {
            var value = set!.GetString(key);
            Require(!string.IsNullOrWhiteSpace(value), $"Missing key '{key}' in ResourceSet '{culture.Name}'");
        }
        var formatted = string.Format(culture, set!.GetString("StartupUpdatingMasterFormat")!, 3, 12);
        Require(formatted.Contains('3') && formatted.Contains("12"),
            $"Invalid StartupUpdatingMasterFormat placeholders in '{culture.Name}': {formatted}");
    }

    // 3. Zero-account AccountManagement renders empty hint instead of an empty MudList; with an account it renders the list.
    var auth = new Writable<AuthOption>(new() { AuthUrl = "https://offline.invalid/api/", AppVersion = "5.4.1", Accounts = [] });
    var config = new Writable<GameConfig>(new());
    using var net0 = Construct<MementoNetworkManager>(auth, config, NullLogger<MementoNetworkManager>.Instance);
    using var funcs0 = Construct<MementoMoriFuncs>(auth, config, NullLogger<MementoMoriFuncs>.Instance);
    funcs0.NetworkManager = net0;
    var manager = Construct<AccountManager>(auth, config, NullLogger<AccountManager>.Instance);
    var accountMap = (ConcurrentDictionary<long, Account>)Field(manager, "_accounts").GetValue(manager)!;
    accountMap[0] = new Account { Funcs = funcs0, NetworkManager = net0 };
    var services = new ServiceCollection()
        .AddSingleton<IWritableOptions<AuthOption>>(auth)
        .AddSingleton<IWritableOptions<GameConfig>>(config)
        .AddSingleton(manager)
        .AddScoped<AccountSelection>()
        .AddSingleton(Construct<MementoMori.WebUI.UI.AtlasManager>(config))
        .AddSingleton<IJSRuntime, ChatJsStub>()
        .AddSingleton<NavigationManager, ChatNavigation>()
        .AddLogging()
        .AddMudServices()
        .BuildServiceProvider();
    await using (services)
    await using (var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance))
    {
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<MementoMori.BlazorShared.Components.Settings.AccountManagement>();
            var emptyHtml = root.ToHtmlString();
            Require(emptyHtml.Contains("setting-empty-hint"), "Zero-account AccountManagement did not render setting-empty-hint");
            Require(WebUtility.HtmlDecode(emptyHtml).Contains(MementoMori.Common.Localization.ResourceStrings.AccountManagementEmpty),
                "Zero-account AccountManagement did not render localized empty hint text");
            Require(!emptyHtml.Contains("mud-list"), "Zero-account AccountManagement should not render an empty MudList");

            // Live 0 -> 1 transition via AccountManager.AccountInfos change notification on the same component instance.
            var sample = new AccountInfo { UserId = 42, Name = "Main" };
            auth.Value.Accounts.Add(sample);
            accountMap[42] = new Account { AccountInfo = sample, Funcs = funcs0, NetworkManager = net0 };
            manager.RaisePropertyChanged(nameof(AccountManager.AccountInfos));
            await Task.Yield();
            var populatedHtml = root.ToHtmlString();
            Require(populatedHtml.Contains("account-row") && populatedHtml.Contains("mud-list"),
                "Live 0 -> 1 AccountManagement transition did not render account list");
            Require(!populatedHtml.Contains("setting-empty-hint"),
                "Live 0 -> 1 AccountManagement transition kept empty hint");

            // Live 1 -> 0 transition restores empty-state hint without leaving an empty MudList.
            auth.Value.Accounts.Clear();
            accountMap.TryRemove(42, out _);
            manager.RaisePropertyChanged(nameof(AccountManager.AccountInfos));
            await Task.Yield();
            var emptyAgainHtml = root.ToHtmlString();
            Require(emptyAgainHtml.Contains("setting-empty-hint") && !emptyAgainHtml.Contains("mud-list"),
                "Live 1 -> 0 AccountManagement transition did not restore empty-state hint");
        });
    }

    // Cold start selects zh-CN before downloaded masters exist, initially using the zh-TW fallback.
    var coldStartDirectory = Directory.CreateTempSubdirectory("mementomori-language-check-");
    var coldStartOriginalDirectory = Directory.GetCurrentDirectory();
    var coldStartCulture = CultureInfo.CurrentCulture;
    var coldStartUiCulture = CultureInfo.CurrentUICulture;
    var coldStartDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
    var coldStartDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
    var textTable = Masters.TextResourceTable;
    var textCacheField = Field(textTable, "_cached");
    var textLanguageField = Field(textTable, "_languageType");
    var previousTextCache = textCacheField.GetValue(textTable);
    var previousTextLanguage = textLanguageField.GetValue(textTable);
    try
    {
        Directory.SetCurrentDirectory(coldStartDirectory.FullName);
        textTable.SetLanguageType(LanguageType.zhTW);
        textTable.Load(MessagePackSerializer.ConvertFromJson("[]"));
        var startupLogger = new RecordingLogger<AccountManager>();
        var startupConfig = new Writable<GameConfig>(new() { Language = "zh-CN" });
        var startupManager = Construct<AccountManager>(new Writable<AuthOption>(new()), startupConfig, startupLogger);
        var startupCulture = startupManager.ResolveStartupCulture();
        startupManager.CurrentCulture = startupCulture;
        Require(startupManager.CurrentCulture.Name == "zh-CN" && textTable.LanguageType == LanguageType.zhTW
            && !startupLogger.Entries.Any(entry => entry.Level >= LogLevel.Warning),
            "Selecting the startup language before the Master directory exists emitted a warning or lost the language choice");

        Directory.CreateDirectory("Master");
        startupManager.CurrentCulture = startupCulture;
        Require(!startupLogger.Entries.Any(entry => entry.Level >= LogLevel.Warning),
            "Selecting the startup language before its text file exists emitted a warning");

        const string startupTextKey = "[ColdStartLanguageCheck]";
        File.WriteAllBytes("Master/TextResourceZhTwMB", MessagePackSerializer.ConvertFromJson(
            """[{"StringKey":"[ColdStartLanguageCheck]","Text":"cached text"}]"""));
        startupManager.CurrentCulture = startupCulture;
        Require(textTable.Get(startupTextKey) == "cached text"
            && !startupLogger.Entries.Any(entry => entry.Level >= LogLevel.Warning),
            "The startup language did not load its text file after it became available");

        File.WriteAllBytes("Master/TextResourceZhTwMB", [0xc1]);
        startupManager.CurrentCulture = startupCulture;
        var corruptionWarnings = startupLogger.Entries.Where(entry => entry.Level >= LogLevel.Warning).ToArray();
        Require(corruptionWarnings is [{ Level: LogLevel.Warning, Exception: MessagePackSerializationException }]
            && textTable.Get(startupTextKey) == "cached text",
            "A corrupt startup text table was silently ignored or replaced the working text cache");

        File.WriteAllBytes("Master/TextResourceZhTwMB", MessagePackSerializer.ConvertFromJson(
            """[{"StringKey":"[ColdStartLanguageCheck]","Text":"repaired text"}]"""));
        startupManager.CurrentCulture = startupCulture;
        Require(textTable.Get(startupTextKey) == "repaired text",
            "A repaired text table did not replace the preserved startup cache");
        File.WriteAllBytes("Master/TextResourceZhCnMB", MessagePackSerializer.ConvertFromJson(
            """[{"StringKey":"[ColdStartLanguageCheck]","Text":"simplified text"}]"""));
        startupManager.CurrentCulture = startupCulture;
        Require(textTable.LanguageType == LanguageType.zhCN && textTable.Get(startupTextKey) == "simplified text"
            && startupLogger.Entries.Count(entry => entry.Level >= LogLevel.Warning) == 1,
            "The downloaded Simplified Chinese table did not replace the fallback cleanly");
    }
    finally
    {
        Directory.SetCurrentDirectory(coldStartOriginalDirectory);
        textCacheField.SetValue(textTable, previousTextCache);
        textLanguageField.SetValue(textTable, previousTextLanguage);
        CultureInfo.DefaultThreadCurrentCulture = coldStartDefaultCulture;
        CultureInfo.DefaultThreadCurrentUICulture = coldStartDefaultUiCulture;
        if (!Equals(CultureInfo.CurrentCulture, coldStartCulture)) CultureInfo.CurrentCulture = coldStartCulture;
        if (!Equals(CultureInfo.CurrentUICulture, coldStartUiCulture)) CultureInfo.CurrentUICulture = coldStartUiCulture;
        coldStartDirectory.Delete(true);
    }

    // 4. Language normalization, Accept-Language auto-detection, explicit override precedence and WebUI HTML request filter.
    var prevDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
    var prevDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
    try
    {
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.InvariantCulture).Name == "en-US", "InvariantCulture did not normalize to en-US");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("zh-Hans-CN")).Name == "zh-CN", "zh-Hans-CN did not normalize to zh-CN");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("zh-Hans-HK")).Name == "zh-CN", "zh-Hans-HK did not respect Hans script");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("zh-SG")).Name == "zh-CN", "zh-SG did not normalize to zh-CN");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("zh-Hant-TW")).Name == "zh-TW", "zh-Hant-TW did not normalize to zh-TW");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("zh-HK")).Name == "zh-TW", "zh-HK did not normalize to zh-TW");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("zh-MO")).Name == "zh-TW", "zh-MO did not normalize to zh-TW");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("ja")).Name == "ja-JP", "ja did not normalize to ja-JP");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("ko")).Name == "ko-KR", "ko did not normalize to ko-KR");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("en-GB")).Name == "en-US", "en-GB did not normalize to en-US");
        Require(AccountManager.NormalizeSupportedCulture(CultureInfo.GetCultureInfo("fr-FR")).Name == "en-US", "Unsupported locale did not normalize to en-US");

        // Canonical cultures must resolve their own localized strings (no cross-fallback mismatch between zh-CN and zh-TW).
        Require(MementoMori.Common.Localization.ResourceStrings.ResourceManager.GetString("StartupFailed", CultureInfo.GetCultureInfo("zh-CN")) == "启动初始化失败",
            "zh-CN did not resolve Simplified Chinese resources");
        Require(MementoMori.Common.Localization.ResourceStrings.ResourceManager.GetString("StartupFailed", CultureInfo.GetCultureInfo("zh-TW")) == "啟動初始化失敗",
            "zh-TW did not resolve Traditional Chinese resources");
        Require(MementoMori.Common.Localization.ResourceStrings.ResourceManager.GetString("StartupFailed", CultureInfo.GetCultureInfo("ja-JP")) == "起動に失敗しました",
            "ja-JP did not resolve Japanese resources");
        Require(MementoMori.Common.Localization.ResourceStrings.ResourceManager.GetString("StartupFailed", CultureInfo.GetCultureInfo("ko-KR")) == "시작 초기화 실패",
            "ko-KR did not resolve Korean resources");
        Require(MementoMori.Common.Localization.ResourceStrings.ResourceManager.GetString("StartupFailed", CultureInfo.GetCultureInfo("en-US")) == "Startup failed",
            "en-US did not resolve English resources");

        // Accept-Language parsing: quality order, unsupported skip, q=0 exclusion, underscore normalization, fallback and empty/invalid ignore.
        Require(AccountManager.ResolveAcceptLanguage("zh-CN,zh;q=0.9,en-US;q=0.8")?.Name == "zh-CN", "Standard Chinese Accept-Language failed");
        Require(AccountManager.ResolveAcceptLanguage("en-US;q=0.5,zh-Hans-CN;q=0.9")?.Name == "zh-CN", "Higher-q zh-Hans-CN did not win");
        Require(AccountManager.ResolveAcceptLanguage("fr-FR,fr;q=0.9,zh-HK;q=0.8,en;q=0.7")?.Name == "zh-TW", "Unsupported-first Accept-Language did not match zh-HK -> zh-TW");
        Require(AccountManager.ResolveAcceptLanguage("zh-CN;q=0,ja_JP;q=0.8")?.Name == "ja-JP", "q=0 exclusion or underscore normalization failed");
        Require(AccountManager.ResolveAcceptLanguage("fr-FR,de-DE;q=0.8")?.Name == "en-US", "Unsupported-only Accept-Language did not fall back to en-US");
        Require(AccountManager.ResolveAcceptLanguage("") == null && AccountManager.ResolveAcceptLanguage("*") == null,
            "Empty or wildcard-only Accept-Language should not override startup culture");

        // Auto-detect applies in-memory when GameConfig.Language is unset, skips redundant reload, and yields to explicit ChangeLanguage (even if persistence fails).
        var langCfg = new Writable<GameConfig>(new());
        var langMgr = Construct<AccountManager>(auth, langCfg, NullLogger<AccountManager>.Instance);
        langMgr.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        Require(langMgr.TryApplyPreferredLanguage("zh-CN,zh;q=0.9") && langMgr.CurrentCulture.Name == "zh-CN",
            "TryApplyPreferredLanguage did not apply browser language");
        Require(string.IsNullOrEmpty(langCfg.Value.Language) && langCfg.Updates == 0,
            "TryApplyPreferredLanguage must not mutate persisted GameConfig.Language");
        Require(!langMgr.TryApplyPreferredLanguage("zh-Hans-CN"),
            "Matching browser language should be a no-op");
        langCfg.RejectUpdates = true;
        langMgr.ChangeLanguage("ja");
        Require(langMgr.CurrentCulture.Name == "ja-JP" && langMgr.HasExplicitLanguage,
            "Explicit ChangeLanguage failed to normalize or mark explicit preference on read-only config");
        Require(!langMgr.TryApplyPreferredLanguage("ko-KR,ko;q=0.9") && langMgr.CurrentCulture.Name == "ja-JP",
            "Browser Accept-Language overrode explicit user language");

        // Configured non-canonical GameConfig.Language normalizes on startup.
        var nonCanonicalCfg = new Writable<GameConfig>(new() { Language = "zh-Hant-HK" });
        var nonCanonicalMgr = Construct<AccountManager>(auth, nonCanonicalCfg, NullLogger<AccountManager>.Instance);
        Require(nonCanonicalMgr.ResolveStartupCulture().Name == "zh-TW", "Configured zh-Hant-HK did not normalize to zh-TW");

        // WebUI HTML document filter accepts page GETs and ignores healthz/asset-cache/_blazor/non-HTML/POST.
        var isHtmlPageRequest = typeof(MementoMori.WebUI.Services.AssetCache).Assembly.GetType("Program")!
            .GetMethod("IsHtmlPageRequest", BindingFlags.Static | BindingFlags.NonPublic)!;
        bool IsHtmlPage(Microsoft.AspNetCore.Http.HttpRequest req) => (bool)isHtmlPageRequest.Invoke(null, [req])!;

        var htmlReq = new Microsoft.AspNetCore.Http.DefaultHttpContext().Request;
        htmlReq.Method = "GET";
        htmlReq.Path = "/Settings";
        htmlReq.Headers.Accept = "text/html,application/xhtml+xml";
        Require(IsHtmlPage(htmlReq), "HTML page GET was rejected");

        var healthReq = new Microsoft.AspNetCore.Http.DefaultHttpContext().Request;
        healthReq.Method = "GET";
        healthReq.Path = "/healthz";
        healthReq.Headers.Accept = "text/html,*/*";
        Require(!IsHtmlPage(healthReq), "/healthz should be excluded from browser language detection");

        var blazorReq = new Microsoft.AspNetCore.Http.DefaultHttpContext().Request;
        blazorReq.Method = "GET";
        blazorReq.Path = "/_blazor";
        blazorReq.Headers.Accept = "text/html";
        Require(!IsHtmlPage(blazorReq), "/_blazor should be excluded from browser language detection");

        var apiReq = new Microsoft.AspNetCore.Http.DefaultHttpContext().Request;
        apiReq.Method = "GET";
        apiReq.Path = "/";
        apiReq.Headers.Accept = "application/json";
        Require(!IsHtmlPage(apiReq), "Non-HTML Accept header should be excluded");

        var postReq = new Microsoft.AspNetCore.Http.DefaultHttpContext().Request;
        postReq.Method = "POST";
        postReq.Path = "/";
        postReq.Headers.Accept = "text/html";
        Require(!IsHtmlPage(postReq), "POST request should be excluded");

        // 5. PlayerInfoDialog CopyPlayerId prefers optional IPlatformClipboard (Android/MAUI) and falls back to JS clipboard / info snackbar.
        var copyMethod = typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog)
            .GetMethod("CopyPlayerId", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var jsCalls = new List<(string Id, object?[]? Args)>();
        var recordingJs = new RecordingJsRuntime((id, args) => jsCalls.Add((id, args)));
        var nativeCopied = new List<string>();
        var nativeClipboard = new StubPlatformClipboard(text => { nativeCopied.Add(text); return true; });
        var failingClipboard = new StubPlatformClipboard(_ => false);
        using var mauiSp = new ServiceCollection()
            .AddSingleton<MementoMori.BlazorShared.IPlatformClipboard>(nativeClipboard)
            .AddSingleton<NavigationManager, ChatNavigation>()
            .AddMudServices()
            .BuildServiceProvider();
        using var fallbackSp = new ServiceCollection()
            .AddSingleton<MementoMori.BlazorShared.IPlatformClipboard>(failingClipboard)
            .AddSingleton<NavigationManager, ChatNavigation>()
            .AddMudServices()
            .BuildServiceProvider();
        using var webSp = new ServiceCollection()
            .AddSingleton<NavigationManager, ChatNavigation>()
            .AddMudServices()
            .BuildServiceProvider();

        // These renderer-free checks set parameters directly to exercise each clipboard fallback.
#pragma warning disable BL0005
        using var dialogNative = new MementoMori.BlazorShared.Components.PlayerInfoDialog { PlayerId = 123456 };
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("JS", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogNative, recordingJs);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Services", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogNative, mauiSp);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Snackbar", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogNative, mauiSp.GetRequiredService<MudBlazor.ISnackbar>());
        await (Task)copyMethod.Invoke(dialogNative, null)!;
        Require(nativeCopied.SequenceEqual(["123456"]) && jsCalls.Count == 0,
            "PlayerInfoDialog did not prefer IPlatformClipboard when available");

        using var dialogFallback = new MementoMori.BlazorShared.Components.PlayerInfoDialog { PlayerId = 246810 };
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("JS", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogFallback, recordingJs);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Services", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogFallback, fallbackSp);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Snackbar", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogFallback, fallbackSp.GetRequiredService<MudBlazor.ISnackbar>());
        await (Task)copyMethod.Invoke(dialogFallback, null)!;
        Require(jsCalls.Count == 1
                && jsCalls[0].Id == "navigator.clipboard.writeText"
                && jsCalls[0].Args is ["246810"],
            "PlayerInfoDialog did not fall back to JS clipboard when IPlatformClipboard returned false");

        jsCalls.Clear();
        using var dialogWeb = new MementoMori.BlazorShared.Components.PlayerInfoDialog { PlayerId = 654321 };
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("JS", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogWeb, recordingJs);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Services", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogWeb, webSp);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Snackbar", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogWeb, webSp.GetRequiredService<MudBlazor.ISnackbar>());
        await (Task)copyMethod.Invoke(dialogWeb, null)!;
        Require(jsCalls.Count == 1
                && jsCalls[0].Id == "navigator.clipboard.writeText"
                && jsCalls[0].Args is ["654321"],
            "PlayerInfoDialog did not fall back to JS clipboard with exact ID when IPlatformClipboard is absent");

        var throwingJs = new RecordingJsRuntime((_, _) => throw new JSException("NotAllowedError"));
        using var dialogJsError = new MementoMori.BlazorShared.Components.PlayerInfoDialog { PlayerId = 999001 };
#pragma warning restore BL0005
        var errorSnackbar = webSp.GetRequiredService<MudBlazor.ISnackbar>();
        errorSnackbar.Clear();
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("JS", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogJsError, throwingJs);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Services", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogJsError, webSp);
        typeof(MementoMori.BlazorShared.Components.PlayerInfoDialog).GetProperty("Snackbar", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(dialogJsError, errorSnackbar);
        await (Task)copyMethod.Invoke(dialogJsError, null)!;
        Require(errorSnackbar.ShownSnackbars.Any(s => s.Message == "999001" && s.Severity == MudBlazor.Severity.Info),
            "PlayerInfoDialog did not show info snackbar fallback when JS clipboard threw JSException");
    }
    finally
    {
        CultureInfo.DefaultThreadCurrentCulture = prevDefaultCulture;
        CultureInfo.DefaultThreadCurrentUICulture = prevDefaultUiCulture;
    }
}

static HttpResponseMessage MsgPackResponse<T>(T body)
{
    var resp = new HttpResponseMessage(System.Net.HttpStatusCode.OK)
    {
        Content = new ByteArrayContent(MessagePackSerializer.Serialize(body))
    };
    resp.Headers.Add("ortegastatuscode", "0");
    return resp;
}

static void ReplaceClient(MementoNetworkManager network, string field, HttpClient replacement)
{
    ((HttpClient)Field(network, field).GetValue(network)!).Dispose();
    Field(network, field).SetValue(network, replacement);
}

static async Task Throws<T>(Func<Task> action) where T : Exception
{
    try { await action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static T Construct<T>(params object[] services)
{
    var ctor = typeof(T).GetConstructors().Single();
    return (T)ctor.Invoke(ctor.GetParameters().Select(parameter => services.FirstOrDefault(parameter.ParameterType.IsInstanceOfType)).ToArray());
}

static FieldInfo Field(object value, string name)
{
    for (var type = value.GetType(); type != null; type = type.BaseType)
        if (type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) is { } field) return field;
    throw new MissingFieldException(value.GetType().Name, name);
}

public class ChatHubProxy : DispatchProxy
{
    public Func<SendMessageRequest, Task> Send { get; set; } = _ => Task.CompletedTask;
    public Func<Task> JoinRandomRoom { get; set; } = () => Task.CompletedTask;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "SendMessageAsync" => Send((SendMessageRequest)args![0]!),
        "JoinRandomRoomAsync" => JoinRandomRoom(),
        "ReadyAsync" => Task.CompletedTask,
        "DisposeAsync" => Task.CompletedTask,
        _ => throw new NotSupportedException(method?.Name)
    };
}

sealed class ChatJsStub : IJSRuntime
{
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
}

sealed class ChatNavigation : NavigationManager
{
    public ChatNavigation() => Initialize("http://offline.invalid/", "http://offline.invalid/Chat");
    protected override void NavigateToCore(string uri, bool forceLoad) { }
}

sealed class ChatFileSaver : MementoMori.BlazorShared.IFileSaver
{
    public Task SaveFile(string content, string filename) => Task.CompletedTask;
}

sealed class Monitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue => value;
    public T Get(string? name) => value;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

sealed class RecordingLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Entries.Add((logLevel, exception, formatter(state, exception)));
}

sealed class Writable<T>(T value) : IWritableOptions<T> where T : class, new()
{
    public T Value => value;
    public int Updates { get; private set; }
    public bool RejectUpdates { get; set; }
    public void Update(Action<T> change)
    {
        Updates++;
        if (RejectUpdates) throw new InvalidOperationException("Expected offline login failure");
        change(value);
    }
}

sealed class AccountProbe : AccountComponent
{
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Switched { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public long BoundUserId => AccountInfo?.UserId ?? throw new InvalidOperationException("Account probe has no saved account");
    public int Changes { get; private set; }
    public Task Initialize() => base.OnInitializedAsync();
    public CancellationToken NewReadToken() => CreateAccountCancellation();
    protected override Task AccountChanged()
    {
        Changes++;
        Started.TrySetResult();
        if (BoundUserId == 2) Switched.TrySetResult();
        return Release.Task;
    }
}

#pragma warning disable BL0006
sealed class CheckRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
{
    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();
    public void Attach(IComponent component) => AssignRootComponentId(component);
    protected override void HandleException(Exception exception) => throw exception;
    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
}

sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
}

sealed class TestHttpClientFactory(Func<HttpClient> create) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => create();
}

sealed class StubPlatformClipboard(Func<string, bool> onCopy) : MementoMori.BlazorShared.IPlatformClipboard
{
    public Task<bool> TryCopyTextAsync(string text) => Task.FromResult(onCopy(text));
}

sealed class RecordingJsRuntime(Action<string, object?[]?> onInvoke) : IJSRuntime
{
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        onInvoke(identifier, args);
        return ValueTask.FromResult(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);
}
