using AutoCtor;
using MementoMori.Option;
using Microsoft.Extensions.Options;
using Quartz;

namespace MementoMori.Jobs;

[AutoConstruct]
[DisallowConcurrentExecution]
public partial class HourlyJob : IJob
{
    private readonly IWritableOptions<GameConfig> _gameConfig;
    private readonly AccountManager _accountManager;


    public async Task Execute(IJobExecutionContext context)
    {
        var userId = context.MergedJobDataMap.GetLongValue("userId");
        if (userId <= 0) return;
        if (!_accountManager.TryGet(userId, out var account)) return;
        await account.Funcs.ExecuteScheduledJob(async () =>
        {
            await account.Funcs.GetLoginBonus();
            await account.Funcs.BountyQuestRewardAuto();
            await account.Funcs.BountyQuestStartAuto();
            await account.Funcs.PresentReceiveItem();
            await account.Funcs.GetAutoBattleReward();
            if (_gameConfig.Value.AutoJob.AutoGuildRaid) await account.Funcs.GuildRaid();
            await account.Funcs.AutoGuildTower();
            await account.Funcs.ReceiveGvgReward();
            await account.Funcs.BulkTransferFriendPoint();
            await account.Funcs.CompleteMissions();
            await account.Funcs.RewardMissonActivity();
            await account.Funcs.ReceiveRentalRaidShareReward();
            await account.Funcs.ReceivePopularityVoteReward();
            await account.Funcs.ReceiveEquipmentSynchroMissionReward();
            if (_gameConfig.Value.AutoJob.AutoBookSort) await account.Funcs.AutoBookSort();
            if (_gameConfig.Value.AutoJob.AutoReadMemories) await account.Funcs.ReadAllMemories();
            if (_gameConfig.Value.AutoJob.AutoFreeGacha) await account.Funcs.FreeGacha();
            if (_gameConfig.Value.AutoJob.AutoUseItems) await account.Funcs.AutoUseItems();
            await account.Funcs.GetMyPage();
        }, context.CancellationToken, jobName: context.JobDetail.Key.Name, retryAfterRelogin: true);
    }
}
