using MementoMori.Exceptions;
using MementoMori.Ortega.Common.Utils;
using MementoMori.Ortega.Custom;
using MementoMori.Ortega.Share.Data.ApiInterface.Battle;
using MementoMori.Ortega.Share.Data.ApiInterface.DungeonBattle;
using MementoMori.Ortega.Share.Data.ApiInterface.Equipment;
using MementoMori.Ortega.Share.Data.DtoInfo;
using MementoMori.Ortega.Share.Data.DungeonBattle;
using MementoMori.Ortega.Share.Data.Equipment;
using Microsoft.Extensions.Logging;

namespace MementoMori.Funcs;

public partial class MementoMoriFuncs
{
    private bool IsDungeonBattleHardModeAvailable =>
        OpenContentTable.GetByOpenCommandType(OpenCommandType.DungeonBattleHardMode) is { } oc
        && UserSyncData?.UserBattleBossDtoInfo?.BossClearMaxQuestId >= oc.OpenContentValue;

    public async Task AutoDungeonBattle(Action<string> log, CancellationToken cancellationToken)
    {
        // 脱装备进副本，然后穿装备（已通关当日地图时不再无谓脱穿装备）
        GetDungeonBattleInfoResponse? battleInfoResponse = null;
        var competitionInfoResponse = await GetResponse<GetCompetitionInfoRequest, GetCompetitionInfoResponse>(new GetCompetitionInfoRequest());
        if (competitionInfoResponse.IsDungeonBattleEventOpen && _writableGameConfig.Value.DungeonBattle.AutoRemoveEquipment && (!LoginOk || IsNotClearDungeonBattleMap))
        {
            var equips = (UserSyncData.UserEquipmentDtoInfos ?? []).Where(d => !string.IsNullOrEmpty(d.CharacterGuid)).GroupBy(d => d.CharacterGuid).ToList();
            var removedEquips = new List<IGrouping<string, UserEquipmentDtoInfo>>();
            Exception? operationException = null;
            try
            {
                foreach (var g in equips)
                {
                    var characterDto = UserSyncData.UserCharacterDtoInfos?.Find(d => d.Guid == g.Key);
                    if (characterDto == null) continue;
                    var name = TextResourceTable.Get(CharacterTable.GetById(characterDto.CharacterId)?.NameKey);
                    log(string.Format(ResourceStrings.RemoveEquipmentOfCharacter, name, characterDto.Level));

                    // 脱装备
                    var removeSlots = g.Select(d => EquipmentTable.GetById(d.EquipmentId)).Where(mb => mb != null).Select(mb => mb.SlotType).ToList();
                    if (removeSlots.Count == 0) continue;
                    try
                    {
                        await GetResponse<RemoveEquipmentRequest, RemoveEquipmentResponse>(new RemoveEquipmentRequest
                        {
                            UserCharacterGuid = g.Key,
                            EquipmentSlotTypes = removeSlots
                        });
                        removedEquips.Add(g);
                    }
                    catch (Exception e)
                    {
                        // Timeout/network ambiguity may have applied on server; restore just in case.
                        if (e is not ApiErrorException) removedEquips.Add(g);
                        throw;
                    }
                }

                // 进副本（首次进入时锁定怪物战力）
                battleInfoResponse = await GetResponse<GetDungeonBattleInfoRequest, GetDungeonBattleInfoResponse>(new GetDungeonBattleInfoRequest());
            }
            catch (Exception e)
            {
                operationException = e;
                throw;
            }
            finally
            {
                Exception? restoreException = null;
                foreach (var g in removedEquips)
                {
                    try
                    {
                        var characterDto = UserSyncData.UserCharacterDtoInfos?.Find(d => d.Guid == g.Key);
                        if (characterDto == null) continue;
                        var name = TextResourceTable.Get(CharacterTable.GetById(characterDto.CharacterId)?.NameKey);
                        log(string.Format(ResourceStrings.PutOnEquipmentOfCharacter, name, characterDto.Level));
                        // 穿装备
                        var changeInfos = g.Select(d => (Equip: d, Mb: EquipmentTable.GetById(d.EquipmentId)))
                            .Where(x => x.Mb != null)
                            .Select(x => new EquipmentChangeInfo
                            {
                                EquipmentGuid = x.Equip.Guid,
                                EquipmentId = x.Equip.EquipmentId,
                                EquipmentSlotType = x.Mb.SlotType,
                                IsInherit = false
                            }).ToList();
                        if (changeInfos.Count == 0) continue;
                        await GetResponse<ChangeEquipmentRequest, ChangeEquipmentResponse>(new ChangeEquipmentRequest
                        {
                            UserCharacterGuid = g.Key, EquipmentChangeInfos = changeInfos
                        }, ignoreOperationCancellation: true);
                    }
                    catch (Exception e)
                    {
                        _logger.LogError(e, "Failed to restore equipment");
                        // the first failure is rethrown below and logged by the caller, unless the operation itself already failed
                        if (restoreException != null || operationException != null) log(e.Message);
                        restoreException ??= e;
                    }
                }

                if (restoreException != null && operationException == null) throw restoreException;
            }
        }

        battleInfoResponse ??= await GetResponse<GetDungeonBattleInfoRequest, GetDungeonBattleInfoResponse>(new GetDungeonBattleInfoRequest());

        log($"{ResourceStrings.Enter} {TextResourceTable.Get("[CommonHeaderDungeonBattleLabel]")}");

        if (battleInfoResponse.UserDungeonDtoInfo.IsDoneRewardClearLayer(3))
        {
            IsNotClearDungeonBattleMap = false;
            log($"{TextResourceTable.Get("[CommonHeaderDungeonBattleLabel]")} {ResourceStrings.Finished}");
            return;
        }

        var layerBestPaths = new Dictionary<int, List<DungeonBattleGrid>>();
        var gridData = new Dictionary<string, GetBattleGridDataResponse>();
        var layerSteps = new Dictionary<int, int>();

        var shouldStop = false;
        string? lastProgressKey = null;
        var unchangedRounds = 0;
        var firstIteration = true;
        while (!cancellationToken.IsCancellationRequested && !shouldStop)
        {
            // 获取副本信息（首轮复用刚拉取到的响应，避免重复请求）
            if (firstIteration) firstIteration = false;
            else battleInfoResponse = await GetResponse<GetDungeonBattleInfoRequest, GetDungeonBattleInfoResponse>(new GetDungeonBattleInfoRequest());

            var grids = battleInfoResponse.CurrentDungeonBattleLayer.DungeonGrids.Select(d =>
            {
                var dungeonBattleGridMb = DungeonBattleGridTable.GetById(d.DungeonGridId);
                var power = battleInfoResponse.GridBattlePowerDict.TryGetValue(d.DungeonGridGuid, out var n) ? n : 0;
                return new
                {
                    Grid = d, GridMb = dungeonBattleGridMb, Power = power
                };
            }).ToList();
            var gridDict = grids.ToDictionary(d => d.Grid.DungeonGridGuid, d => d.GridMb);
            foreach (var dungeonBattleGrid in battleInfoResponse.CurrentDungeonBattleLayer.DungeonGrids)
            {
                if (gridData.ContainsKey(dungeonBattleGrid.DungeonGridGuid)) continue;
                // 仅活动战斗格需要查询掉落数量用于路径评分，常规战斗格跳过可减少约 45-60 次请求
                if (gridDict[dungeonBattleGrid.DungeonGridGuid].DungeonGridType is not (DungeonBattleGridType.EventBattleNormal
                    or DungeonBattleGridType.EventBattleElite or DungeonBattleGridType.EventBattleSpecial))
                    continue;
                var data = await GetResponse<GetBattleGridDataRequest, GetBattleGridDataResponse>(new GetBattleGridDataRequest
                    {CurrentTermId = battleInfoResponse.CurrentTermId, DungeonGridGuid = dungeonBattleGrid.DungeonGridGuid});
                gridData[dungeonBattleGrid.DungeonGridGuid] = data;
            }

            // 当前节点状态
            var currentGrid = grids.First(d =>
                d.Grid.DungeonGridGuid == battleInfoResponse.UserDungeonDtoInfo.CurrentGridGuid);
            // grids 是石台列表, 共11层, 每层的石台数量分别为 1,2,3,2,3,2,3,2,3,2,1
            var allGrids = battleInfoResponse.CurrentDungeonBattleLayer.DungeonGrids
                .GroupBy(d => d.Y)
                .OrderBy(d => d.Key)
                .Select(d => d.OrderBy(d => d.X).ToArray())
                .ToArray();
            var layer = battleInfoResponse.CurrentDungeonBattleLayer.LayerCount;
            var state = battleInfoResponse.UserDungeonDtoInfo.CurrentGridState;
            var type = currentGrid.GridMb.DungeonGridType;
            layerSteps[layer] = layerSteps.GetValueOrDefault(layer) + 1;

            // 连续 3 轮状态没有变化就停止，避免占着账号锁原地重试
            var progressKey = $"{layer}|{currentGrid.Grid.DungeonGridGuid}|{state}|{battleInfoResponse.UserDungeonDtoInfo.UseDungeonRecoveryItemCount}|" +
                              $"{battleInfoResponse.UserDungeonDtoInfo.RelicIds.Count}|{battleInfoResponse.UserDungeonBattleCharacterDtoInfos.Sum(d => (long) d.CurrentHpPerMill)}";
            if (progressKey != lastProgressKey)
            {
                lastProgressKey = progressKey;
                unchangedRounds = 0;
            }
            else if (++unchangedRounds >= 3)
            {
                log(ResourceStrings.DungeonBattleNoProgress);
                return;
            }

            async Task DoBattle()
            {
                // 检查用户编队
                var battleCharacterGuids = new List<string>();
                var userDeckDtoInfo = UserSyncData.UserDeckDtoInfos.Find(d => d.DeckUseContentType == DeckUseContentType.DungeonBattle);
                if (userDeckDtoInfo == null) throw new InvalidOperationException("The dungeon battle deck is missing.");
                foreach (var characterGuid in userDeckDtoInfo.GetUserCharacterGuids())
                {
                    var characterDtoInfo = battleInfoResponse.UserDungeonBattleCharacterDtoInfos.Find(d => d.Guid == characterGuid);
                    if (characterDtoInfo == null || characterDtoInfo.CurrentHpPerMill == 0)
                        // 没有角色或者角色挂掉了
                        continue;

                    battleCharacterGuids.Add(characterGuid);
                }

                // 检查是否需要补充角色
                var emptyPosition = 5 - battleCharacterGuids.Count;
                // 按照战力排序
                battleCharacterGuids.AddRange(battleInfoResponse.UserDungeonBattleCharacterDtoInfos
                    .Where(d => !battleCharacterGuids.Contains(d.Guid) && d.CurrentHpPerMill != 0)
                    .OrderByDescending(d => BattlePowerCalculatorUtil.GetUserCharacterBattlePower(UserId, d.Guid))
                    .Select(d => d.Guid).Take(emptyPosition));

                // 全灭, 如果已使用的苹果没有超过限制
                if (battleCharacterGuids.Count == 0 && battleInfoResponse.UserDungeonDtoInfo.UseDungeonRecoveryItemCount < GameConfig.DungeonBattle.MaxUseRecoveryItem)
                {
                    var useRecoveryItemResponse = await GetResponse<UseRecoveryItemRequest, UseRecoveryItemResponse>(new UseRecoveryItemRequest {CurrentTermId = battleInfoResponse.CurrentTermId});
                    return;
                }

                if (battleCharacterGuids.Count == 0)
                {
                    log(ResourceStrings.DungeonBattleAllCharactersDown);
                    shouldStop = true;
                    return;
                }

                var execBattleResponse = await GetResponse<ExecBattleRequest, ExecBattleResponse>(
                    new ExecBattleRequest
                    {
                        CurrentTermId = battleInfoResponse.CurrentTermId,
                        DungeonGridGuid = currentGrid.Grid.DungeonGridGuid,
                        CharacterGuids = battleCharacterGuids
                    });
                var finishBattleResponse = await GetResponse<FinishBattleRequest, FinishBattleResponse>(
                    new FinishBattleRequest
                    {
                        DungeonGridGuid = currentGrid.Grid.DungeonGridGuid,
                        CurrentTermId = battleInfoResponse.CurrentTermId,
                        VisitDungeonCount = 0
                    });
            }

            DungeonBattleGrid? SelectNextGrid()
            {
                // 如果当前层还没有计算过最佳路径，或者最佳路径不包含当前节点，重新从当前节点计算
                if (!layerBestPaths.TryGetValue(layer, out var bestPath) || bestPath.All(d => d.DungeonGridGuid != currentGrid.Grid.DungeonGridGuid))
                {
                    var allPaths = CalcAllPathsToEndFromGrid(currentGrid.Grid);
                    if (allPaths.Count == 0) return null;

                    allPaths.Sort(Comparison);

                    int Comparison(List<DungeonBattleGrid> x, List<DungeonBattleGrid> y)
                    {
                        // 活动节点优先
                        var countX = CountEventGridCount(x);
                        var countY = CountEventGridCount(y);
                        if (countX > countY) return -1;
                        if (countX < countY) return 1;

                        // 然后商店节点，并且有目标物品
                        countX = CountShopGridCount(x);
                        countY = CountShopGridCount(y);
                        if (countX > countY) return -1;
                        if (countX < countY) return 1;

                        if (GameConfig.DungeonBattle.PreferTreasureChest)
                        {
                            // 优先宝箱节点
                            countX = CountTreasureChestGridCount(x);
                            countY = CountTreasureChestGridCount(y);
                            if (countX > countY) return -1;
                            if (countX < countY) return 1;

                            // 然后战斗节点
                            countX = CountBattleGridCount(x);
                            countY = CountBattleGridCount(y);
                            if (countX > countY) return -1;
                            if (countX < countY) return 1;
                        }
                        else
                        {
                            // 优先战斗节点
                            countX = CountBattleGridCount(x);
                            countY = CountBattleGridCount(y);
                            if (countX > countY) return -1;
                            if (countX < countY) return 1;

                            // 然后宝箱节点
                            countX = CountTreasureChestGridCount(x);
                            countY = CountTreasureChestGridCount(y);
                            if (countX > countY) return -1;
                            if (countX < countY) return 1;
                        }

                        // 然后回复节点
                        countX = CountRecoveryGridCount(x);
                        countY = CountRecoveryGridCount(y);
                        if (countX > countY) return -1;
                        if (countX < countY) return 1;

                        // 然后复活节点
                        countX = CountRevivalGridCount(x);
                        countY = CountRevivalGridCount(y);
                        if (countX > countY) return -1;
                        if (countX < countY) return 1;

                        return 0;
                    }

                    bestPath = allPaths[0];
                    layerBestPaths[layer] = bestPath;
                }

                var currentIndex = bestPath.FindIndex(d => d.DungeonGridGuid == currentGrid.Grid.DungeonGridGuid);
                if (currentIndex < 0 || currentIndex == bestPath.Count - 1)
                {
                    // 已经到达最后一个节点
                    return null;
                }

                return bestPath[currentIndex + 1];
            }

            List<List<DungeonBattleGrid>> CalcAllPathsToEndFromGrid(DungeonBattleGrid currentGrid)
            {
                var allPaths = new List<List<DungeonBattleGrid>>();
                CalcPaths(currentGrid, new List<DungeonBattleGrid>(), allPaths);
                return allPaths;
            }

            void CalcPaths(DungeonBattleGrid currentGrid, List<DungeonBattleGrid> currentPath, List<List<DungeonBattleGrid>> allPaths)
            {
                currentPath.Add(currentGrid);

                if (currentGrid.Y == 10) // 到达最后一层
                    allPaths.Add(new List<DungeonBattleGrid>(currentPath));
                else
                {
                    // 获取下一层相邻的石台
                    var nextLayer = allGrids[currentGrid.Y + 1];
                    foreach (var nextGrid in nextLayer)
                    {
                        if (IsAdjacent(currentGrid, nextGrid)) CalcPaths(nextGrid, currentPath, allPaths);
                    }
                }

                currentPath.RemoveAt(currentPath.Count - 1); // 回溯
            }

            bool IsAdjacent(DungeonBattleGrid currentGrid, DungeonBattleGrid nextGrid)
            {
                // 判断两个石台是否相邻
                if (allGrids[currentGrid.Y].Length > allGrids[nextGrid.Y].Length)
                    return nextGrid.X == currentGrid.X || nextGrid.X == currentGrid.X - 1;
                return nextGrid.X == currentGrid.X || nextGrid.X == currentGrid.X + 1;
            }

            long CountEventGridCount(List<DungeonBattleGrid> pathGrids)
            {
                var eventGrids = pathGrids.Where(d => gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.EventBattleElite ||
                                                      gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.EventBattleNormal ||
                                                      gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.EventBattleSpecial).ToList();

                // 计算全路径能获得的活动道具数量
                var totalEventItemCount = 0L;
                foreach (var d in eventGrids)
                {
                    if (gridData.TryGetValue(d.DungeonGridGuid, out var data))
                    {
                        totalEventItemCount +=
                            data.NormalRewardItemList.FirstOrDefault(x => x.ItemType == battleInfoResponse.EventItemType && x.ItemId == battleInfoResponse.EventItemId)?.ItemCount ?? 0L;
                    }
                }

                return totalEventItemCount;
            }

            int CountShopGridCount(ICollection<DungeonBattleGrid> grids)
            {
                return grids.Count(d => gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.Shop &&
                                        GameConfig.DungeonBattle.ShopTargetItems.Any(x =>
                                            battleInfoResponse.UserDungeonBattleShopDtoInfos?.Find(y => y.GridGuid == d.DungeonGridGuid)?.TradeShopItemList?.Any(
                                                y => // 商店有目标物品
                                                    y.SalePercent >= x.MinDiscountPercent && y.GiveItem.ItemType == x.ItemType && y.GiveItem.ItemId == x.ItemId) == true)); // 商店的
            }

            int CountTreasureChestGridCount(ICollection<DungeonBattleGrid> grids)
            {
                return grids.Count(d => gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.TreasureChest);
            }

            int CountBattleGridCount(ICollection<DungeonBattleGrid> grids)
            {
                return grids.Count(d => gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.BattleNormal ||
                                        gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.BattleElite ||
                                        gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.BattleBoss ||
                                        gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.BattleBossNoRelic ||
                                        gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.EventBattleElite ||
                                        gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.EventBattleNormal ||
                                        gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.EventBattleSpecial ||
                                        gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.BattleAndRelicReinforce);
            }

            int CountRecoveryGridCount(ICollection<DungeonBattleGrid> grids)
            {
                return grids.Count(d => gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.Recovery);
            }

            int CountRevivalGridCount(ICollection<DungeonBattleGrid> grids)
            {
                return grids.Count(d => gridDict[d.DungeonGridGuid].DungeonGridType == DungeonBattleGridType.Revival);
            }

            switch (state)
            {
                case DungeonBattleGridState.Done:
                    var nextGrid = SelectNextGrid();
                    if (nextGrid == null)
                    {
                        if (!battleInfoResponse.UserDungeonDtoInfo.IsDoneRewardClearLayer(battleInfoResponse.CurrentDungeonBattleLayer.LayerCount))
                        {
                            // 获取当前层奖励
                            var rewardClearLayerResponse = await GetResponse<RewardClearLayerRequest, RewardClearLayerResponse>(new RewardClearLayerRequest
                            {
                                ClearedLayer = battleInfoResponse.CurrentDungeonBattleLayer.LayerCount,
                                CurrentTermId = battleInfoResponse.CurrentTermId,
                                DungeonBattleDifficultyType = battleInfoResponse.CurrentDungeonBattleLayer
                                    .DungeonDifficultyType
                            });
                        }

                        if (battleInfoResponse.CurrentDungeonBattleLayer.LayerCount == 3)
                        {
                            // 结束
                            IsNotClearDungeonBattleMap = false;
                            log(string.Format(ResourceStrings.DungeonBattleLayerProgress, layer, layerSteps.GetValueOrDefault(layer)));
                            return;
                        }

                        log(string.Format(ResourceStrings.DungeonBattleLayerProgress, layer, layerSteps.GetValueOrDefault(layer)));
                        var diff = battleInfoResponse.CurrentDungeonBattleLayer.LayerCount == 2
                            ? IsDungeonBattleHardModeAvailable ? DungeonBattleDifficultyType.Hard : DungeonBattleDifficultyType.Normal
                            : DungeonBattleDifficultyType.Normal;
                        var proceedLayerResponse = await GetResponse<ProceedLayerRequest, ProceedLayerResponse>(
                            new ProceedLayerRequest
                            {
                                CurrentTermId = battleInfoResponse.CurrentTermId,
                                DungeonDifficultyType = diff
                            });
                    }
                    else
                    {
                        switch (gridDict[nextGrid.DungeonGridGuid].DungeonGridType)
                        {
                            case DungeonBattleGridType.JoinCharacter:
                            {
                                // GuestCharacterMap 存的是 DungeonBattleGuestMB id，请求也要发 MB id（不是 CharacterId）
                                var guestMbIds = battleInfoResponse.UserDungeonDtoInfo
                                    .GuestCharacterMap[nextGrid.DungeonGridGuid]
                                    .OrderByDescending(id => battleInfoResponse.UserDungeonBattleGuestCharacterDtoInfos
                                        .FirstOrDefault(d => d.CharacterId == DungeonBattleGuestTable.GetById(id)?.CharacterId)?.BattlePower ?? -1)
                                    .ToList();
                                foreach (var guestMbId in guestMbIds)
                                {
                                    try
                                    {
                                        var execGuestResponse = await GetResponse<ExecGuestRequest, ExecGuestResponse>(new ExecGuestRequest
                                        {
                                            DungeonGridGuid = nextGrid.DungeonGridGuid,
                                            GuestMBId = guestMbId,
                                            CurrentTermId = battleInfoResponse.CurrentTermId
                                        });
                                        break;
                                    }
                                    catch (ApiErrorException e) when (e.ErrorCode is not (ErrorCode.CommonNoSession or ErrorCode.CommonLoggedInAnotherDevice))
                                    {
                                        log(string.Format(ResourceStrings.CaveErrorSelectSupport, e.Message));
                                    }
                                }

                                break;
                            }
                            default:
                            {
                                var selectGridResponse = await GetResponse<SelectGridRequest, SelectGridResponse>(new SelectGridRequest
                                {
                                    CurrentTermId = battleInfoResponse.CurrentTermId,
                                    DungeonGridGuid = nextGrid.DungeonGridGuid
                                });
                                break;
                            }
                        }
                    }

                    break;
                case DungeonBattleGridState.Selected:
                    switch (type)
                    {
                        case DungeonBattleGridType.Start:
                            break;
                        case DungeonBattleGridType.BattleNormal:
                        case DungeonBattleGridType.BattleElite:
                        case DungeonBattleGridType.BattleBoss:
                        case DungeonBattleGridType.BattleBossNoRelic:
                        case DungeonBattleGridType.EventBattleNormal:
                        case DungeonBattleGridType.EventBattleElite:
                        case DungeonBattleGridType.EventBattleSpecial:
                            await DoBattle();
                            break;
                        case DungeonBattleGridType.Recovery:
                            var execRecoveryResponse = await GetResponse<ExecRecoveryRequest, ExecRecoveryResponse>(
                                new ExecRecoveryRequest
                                {
                                    CurrentTermId = battleInfoResponse.CurrentTermId,
                                    DungeonGridGuid = currentGrid.Grid.DungeonGridGuid,
                                    IsHealed = true
                                });
                            break;
                        case DungeonBattleGridType.JoinCharacter:
                            break;
                        case DungeonBattleGridType.Shop:
                            var tradeShopItemList = battleInfoResponse.UserDungeonBattleShopDtoInfos?.Find(d => d.GridGuid == currentGrid.Grid.DungeonGridGuid)?.TradeShopItemList;
                            if (tradeShopItemList != null && GameConfig.DungeonBattle.ShopTargetItems.Count > 0)
                            {
                                foreach (var tradeShopItem in tradeShopItemList)
                                {
                                    if (tradeShopItem.IsSoldOut() || tradeShopItem.Disabled) continue;
                                    if (!GameConfig.DungeonBattle.ShopTargetItems.Any(d =>
                                            d.ItemType == tradeShopItem.GiveItem.ItemType && d.ItemId == tradeShopItem.GiveItem.ItemId && tradeShopItem.SalePercent >= d.MinDiscountPercent))
                                        continue;
                                    // diamond prices count free diamonds only, never paid (same as Shop.cs)
                                    if (tradeShopItem.ConsumeItem1 != null && tradeShopItem.ConsumeItem1.ItemCount > UserSyncData.GetUserItemCount(tradeShopItem.ConsumeItem1.ItemType, tradeShopItem.ConsumeItem1.ItemId))
                                        continue;
                                    if (tradeShopItem.ConsumeItem2 != null && tradeShopItem.ConsumeItem2.ItemCount > UserSyncData.GetUserItemCount(tradeShopItem.ConsumeItem2.ItemType, tradeShopItem.ConsumeItem2.ItemId))
                                        continue;

                                    try
                                    {
                                        // 购买
                                        var execShopResponse = await GetResponse<ExecShopRequest, ExecShopResponse>(new ExecShopRequest
                                        {
                                            CurrentTermId = battleInfoResponse.CurrentTermId,
                                            DungeonGridGuid = currentGrid.Grid.DungeonGridGuid,
                                            TradeShopItemId = tradeShopItem.TradeShopItemId
                                        });
                                        log(string.Format(ResourceStrings.CaveBuyItemSuccess, ItemUtil.GetItemName(tradeShopItem.GiveItem), tradeShopItem.GiveItem.ItemCount));
                                    }
                                    catch (ApiErrorException e) when (e.ErrorCode is not (ErrorCode.CommonNoSession or ErrorCode.CommonLoggedInAnotherDevice))
                                    {
                                        // 购买失败也要离开商店，否则之后每次都卡在这里
                                        log(e.Message);
                                    }
                                }
                            }

                            var leaveShopResponse = await GetResponse<LeaveShopRequest, LeaveShopResponse>(
                                new LeaveShopRequest
                                {
                                    CurrentTermId = battleInfoResponse.CurrentTermId,
                                    DungeonGridGuid = currentGrid.Grid.DungeonGridGuid
                                });
                            break;
                        case DungeonBattleGridType.RelicReinforce:
                            var execReinforceRelicResponse =
                                await GetResponse<ExecReinforceRelicRequest, ExecReinforceRelicResponse>(
                                    new ExecReinforceRelicRequest
                                    {
                                        CurrentTermId = battleInfoResponse.CurrentTermId,
                                        DungeonGridGuid = currentGrid.Grid.DungeonGridGuid
                                    });
                            break;
                        case DungeonBattleGridType.BattleAndRelicReinforce:
                        {
                            // 仅执行战斗；战斗结束后的遗物强化由下一轮 DungeonBattleGridState.Reward 状态处理
                            await DoBattle();
                            break;
                        }
                        case DungeonBattleGridType.TreasureChest:
                            await DoBattle();
                            break;
                        case DungeonBattleGridType.Revival:
                            var execReviveResponse = await GetResponse<ExecReviveRequest, ExecReviveResponse>(
                                new ExecReviveRequest
                                {
                                    CurrentTermId = battleInfoResponse.CurrentTermId,
                                    DungeonGridGuid = currentGrid.Grid.DungeonGridGuid,
                                    IsRevived = true
                                });
                            break;
                        default:
                            throw new ArgumentOutOfRangeException();
                    }

                    break;
                case DungeonBattleGridState.Reward:
                {
                    if (type == DungeonBattleGridType.BattleAndRelicReinforce)
                        await RewardBattleReinforceRelic(battleInfoResponse.UserDungeonDtoInfo.RelicIds, battleInfoResponse.UserDungeonDtoInfo.RelicIds);
                    else
                    {
                        // 选择加成奖励
                        var relicId = 0L;
                        var rewardRelicIds = battleInfoResponse.RewardRelicIds
                            ?? throw new InvalidDataException("The dungeon reward relic list is missing.");

                        foreach (var info in GameConfig.DungeonBattleRelicSort ?? [])
                        {
                            if (rewardRelicIds.Contains(info.Id))
                            {
                                relicId = info.Id;
                                break;
                            }
                        }

                        if (relicId == 0) relicId = rewardRelicIds.FirstOrDefault();

                        var rewardBattleReceiveRelicResponse =
                            await GetResponse<RewardBattleReceiveRelicRequest, RewardBattleReceiveRelicResponse>(
                                new RewardBattleReceiveRelicRequest
                                {
                                    CurrentTermId = battleInfoResponse.CurrentTermId,
                                    DungeonGridGuid = currentGrid.Grid.DungeonGridGuid,
                                    SelectedRelicId = relicId
                                });
                    }

                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }

            async Task RewardBattleReinforceRelic(List<long> newRelicIds, List<long> currentRelicIds)
            {
                // 选择加成奖励
                var upgradableRelics = (newRelicIds ?? []).Where(d =>
                {
                    var mb = DungeonBattleRelicTable.GetByReinforceFrom(d);
                    if (mb == null)
                        // 不可升级
                        return false;

                    if (currentRelicIds.Contains(mb.Id))
                        // 升级后的已经存在了
                        return false;

                    return true;
                }).ToList();

                var preferredOrder = (GameConfig.DungeonBattleRelicSort ?? [])
                    .Select(info => info.Id)
                    .Where(upgradableRelics.Contains)
                    .Concat(upgradableRelics)
                    .Distinct();

                foreach (var relicId in preferredOrder)
                {
                    try
                    {
                        var rewardBattleReceiveRelicResponse = await GetResponse<RewardBattleReinforceRelicRequest, RewardBattleReinforceRelicResponse>(
                            new RewardBattleReinforceRelicRequest
                            {
                                CurrentTermId = battleInfoResponse.CurrentTermId,
                                DungeonGridGuid = currentGrid.Grid.DungeonGridGuid,
                                SelectedRelicId = relicId
                            });
                        break;
                    }
                    catch (ApiErrorException e) when (e.ErrorCode == ErrorCode.DungeonBattleAlreadyHaveRelic)
                    {
                        log($"{TextResourceTable.GetErrorCodeMessage(e.ErrorCode)}, {ResourceStrings.CaveErrorRelicExist}");
                    }
                }
            }
        }
    }

    public async Task AutoDungeonBattle()
    {
        await ExecuteQuickAction(async (log, token) =>
        {
            await AutoDungeonBattle(log, token);
            log($"{TextResourceTable.Get("[CommonHeaderDungeonBattleLabel]")}{ResourceStrings.Finished}");
        });
    }
}