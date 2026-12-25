using MementoMori.MagicOnion;
using MementoMori.Ortega.Common.Enums;
using MementoMori.Ortega.Custom;
using MementoMori.Ortega.Share.Data.ApiInterface.GlobalGvg;
using MementoMori.Ortega.Share.Data.ApiInterface.Guild;
using MementoMori.Ortega.Share.Data.ApiInterface.LocalGvg;
using Microsoft.Extensions.Logging;

namespace MementoMori.Funcs;

public partial class MementoMoriFuncs
{
    public async Task GuildCheckin()
    {
        await ExecuteQuickAction(async (log, token) =>
        {
            var response1 = await GetResponse<GetGuildIdRequest, GetGuildIdResponse>(new GetGuildIdRequest());
            if (response1.GuildId == 0) return;
            var response2 = await GetResponse<GetGuildBaseInfoRequest, GetGuildBaseInfoResponse>(new GetGuildBaseInfoRequest {BelongGuildId = response1.GuildId});
            log($"{TextResourceTable.Get("[MissionName533]")} {ResourceStrings.Finished}");
            response2.UserSyncData?.GivenItemCountInfoList?.PrintUserItems(log);
        });
    }

    public async Task SetupLocalGvgDefense()
    {
        await ExecuteQuickAction(async (log, token) =>
        {
            var response1 = await GetResponse<GetGuildIdRequest, GetGuildIdResponse>(new GetGuildIdRequest());
            if (response1.GuildId == 0)
            {
                log(TextResourceTable.Get("[RankingNotGuild]"));
                return;
            }

            var response2 = await GetResponse<GetGuildBaseInfoRequest, GetGuildBaseInfoResponse>(new GetGuildBaseInfoRequest {BelongGuildId = response1.GuildId});
            if (!response2.LocalGuildGvgInfo.IsOpen)
            {
                log(TextResourceTable.GetErrorCodeMessage(ErrorCode.MagicOnionNotOpenGuildBattle));
                return;
            }

            var client = NetworkManager.GetOnionClient();
            var localGvgReceiver = new MagicOnionGvgReceiver(client, log);
            client.SetupGvg(localGvgReceiver, localGvgReceiver, BattleType.GuildBattle);
            using var keepaliveCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            var keepaliveTask = Task.CompletedTask;
            try
            {
                await client.Connect(token);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromMinutes(1));
                while (client.GetState() != HubClientState.Ready) await Task.Delay(1000, timeout.Token);
                keepaliveTask = client.KeepAlive(keepaliveCts.Token);
                // net-1: stop on hub OnError or after 1 minute instead of waiting forever
                async Task<bool> WaitGvg(Func<bool> done, string waitingMessage)
                {
                    var deadline = DateTime.UtcNow.AddMinutes(1);
                    while (!done())
                    {
                        if (token.IsCancellationRequested) return false;
                        if (localGvgReceiver.Error is { } error) throw new Exceptions.ApiErrorException(error);
                        if (DateTime.UtcNow > deadline) throw new TimeoutException(waitingMessage);
                        log(waitingMessage);
                        await Task.Delay(1000, token);
                        if (keepaliveTask.IsFaulted) await keepaliveTask;
                    }

                    return true;
                }

                client.SendGvgOpenMap(BattleType.GuildBattle, 0);
                if (!await WaitGvg(() => localGvgReceiver.IsCastleInfoUpdated, ResourceStrings.GvgWaitingCastleInfo)) return;

                var castleInfos = localGvgReceiver.CastleInfos
                    .Where(d => d.GvgCastleState is GvgCastleState.None or GvgCastleState.InBattle && d.GuildId == response1.GuildId)
                    .OrderByDescending(d => LocalGvgCastleTable.GetById(d.CastleId).CastleType)
                    .ToList();

                if (castleInfos.Count == 0)
                {
                    log(ResourceStrings.No_deployable_castles_available);
                    return;
                }

                var noMoreDeploy = false;
                var queue = new Queue<int>(new[] {5, 3, 3, 3});
                while (!noMoreDeploy && !token.IsCancellationRequested)
                {
                    foreach (var castleInfo in castleInfos)
                    {
                        if (token.IsCancellationRequested) break;

                        // open deploy dialog to update character list
                        localGvgReceiver.IsDeployCharacterUpdated = false;
                        client.SendGvgOpenPartyDeployDialog(BattleType.GuildBattle, castleInfo.CastleId);
                        if (!await WaitGvg(() => localGvgReceiver.IsDeployCharacterUpdated, ResourceStrings.GvgWaitingDeployDialog)) return;

                        // calculate character count
                        var characterCount = queue.TryDequeue(out var i) ? i : 1;
                        var deployment = localGvgReceiver.OnUpdateDeployCharacterResponse
                            ?? throw new InvalidOperationException("The guild deployment response has not arrived.");
                        var characterInfos = deployment.PartyCharacterInfos
                            .Where(d => !d.IsDeployed)
                            .OrderByDescending(d => d.UserGvgCharacterInfo.BattlePower)
                            .Take(characterCount).ToList();
                        if (characterInfos.Count == 0)
                        {
                            noMoreDeploy = true;
                            break;
                        }

                        var characterIds = characterInfos.Select(d => d.UserGvgCharacterInfo.UserCharacterInfo.CharacterId).ToList();
                        localGvgReceiver.IsDeployCharacterUpdated = false;
                        // deploy
                        client.SendGvgAddCastleParty(BattleType.GuildBattle, castleInfo.CastleId, characterIds, characterInfos.Count);
                        if (!await WaitGvg(() => localGvgReceiver.IsDeployCharacterUpdated, ResourceStrings.GvgWaitingDeploy)) return;

                        // log
                        var name = TextResourceTable.Get(LocalGvgCastleTable.GetById(castleInfo.CastleId).NameKey);
                        var characters = string.Join(", ", characterIds.Select(d => CharacterTable.GetById(d).GetCombinedName()));
                        log(string.Format(ResourceStrings.Successfully_deployed, name, characters));
                        client.SendGvgCloseCastleDialog(BattleType.GuildBattle, GvgDialogType.Deploy);
                        await Task.Delay(1000, token);
                            if (keepaliveTask.IsFaulted) await keepaliveTask;
                    }
                }
            }
            finally
            {
                keepaliveCts.Cancel();
                try { await keepaliveTask; }
                catch (OperationCanceledException) when (keepaliveCts.IsCancellationRequested) { }
                catch (Exception e)
                {
                    _logger.LogWarning(e, "GvG keepalive ended with error");
                }
                finally
                {
                    client.ClearGvgReceiver();
                    await client.DisposeAsync();
                }
            }

            log($"{ResourceStrings.Deploy_defense} {ResourceStrings.Finished}");
        });
    }

    public async Task ReceiveGvgReward()
    {
        await ExecuteQuickAction(async (log, token) =>
        {
            var guildIdResponse = await GetResponse<GetGuildIdRequest, GetGuildIdResponse>(new GetGuildIdRequest());
            if (guildIdResponse.GuildId <= 0) return;

            var guildBaseInfoResponse = await GetResponse<GetGuildBaseInfoRequest, GetGuildBaseInfoResponse>(new GetGuildBaseInfoRequest
            {
                BelongGuildId = guildIdResponse.GuildId
            });

            if (guildBaseInfoResponse.LocalGuildGvgInfo?.CanGetCastleRewardInfoList.IsNotNullOrEmpty() == true)
            {
                log($"{TextResourceTable.Get("[CommonHeaderGvgLabel]")} {TextResourceTable.Get("[GuildRewardTitle]")}");
                var localGvgRewardResponse = await GetResponse<ReceiveLocalGvgRewardRequest, ReceiveLocalGvgRewardResponse>(new ReceiveLocalGvgRewardRequest
                {
                    CastleIdList = guildBaseInfoResponse.LocalGuildGvgInfo.CanGetCastleRewardInfoList.Select(d => d.CastleId).ToList()
                });
                localGvgRewardResponse.RewardItems.PrintUserItems(log);
            }

            if (guildBaseInfoResponse.GlobalGuildGvgInfo?.CanGetCastleRewardInfoList.IsNotNullOrEmpty() == true)
            {
                log($"{TextResourceTable.Get("[CommonHeaderGlobalGvgLabel]")} {TextResourceTable.Get("[GuildRewardTitle]")}");
                var receiveGlobalGvgRewardResponse = await GetResponse<ReceiveGlobalGvgRewardRequest, ReceiveGlobalGvgRewardResponse>(new ReceiveGlobalGvgRewardRequest
                {
                    CastleIdList = guildBaseInfoResponse.GlobalGuildGvgInfo.CanGetCastleRewardInfoList.Select(d => d.CastleId).ToList()
                });
                receiveGlobalGvgRewardResponse.RewardItems.PrintUserItems(log);
            }
        });
    }
}