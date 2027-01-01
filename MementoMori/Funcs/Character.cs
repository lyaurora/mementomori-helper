using MementoMori.Exceptions;
using MementoMori.Ortega.Custom;
using MementoMori.Ortega.Share.Data.ApiInterface.Character;
using MementoMori.Ortega.Share.Data.Character;
using MementoMori.Ortega.Share.Data.DtoInfo;
using MementoMori.Ortega.Share.Extensions;

namespace MementoMori.Funcs;

public partial class MementoMoriFuncs
{
    public async Task ReadAllMemories()
    {
        await ExecuteQuickAction(async (log, token) =>
        {
            foreach (var userCharacterBook in UserSyncData.UserCharacterBookDtoInfos)
            {
                var stories = CharacterStoryTable.GetListByCharacterId(userCharacterBook.CharacterId);
                // var episodeIds = new List<long>();
                foreach (var storyMB in stories)
                {
                    if (storyMB.Level <= userCharacterBook.MaxCharacterLevel && storyMB.EpisodeId > userCharacterBook.MaxEpisodeId)
                    {
                        // episodeIds.Add(storyMB.Id);
                        var resp = await GetResponse<GetCharacterStoryRewardRequest, GetCharacterStoryRewardResponse>(new GetCharacterStoryRewardRequest
                        {
                            IsSkip = true,
                            CharacterStoryIdList = new List<long> {storyMB.Id}
                        });
                        resp.RewardItemList.PrintUserItems(log);
                    }
                }

                // if (episodeIds.Count > 0)
                // {
                //     var resp = await GetResponse<GetCharacterStoryRewardRequest, GetCharacterStoryRewardResponse>(new GetCharacterStoryRewardRequest()
                //     {
                //         IsSkip = true,
                //         CharacterStoryIdList = episodeIds
                //     });
                //     resp.RewardItemList.PrintUserItems(log);
                // }
            }
        });
    }

    public async Task AutoRankUpCharacter()
    {
        await ExecuteQuickAction(async (log, token) =>
        {
            await RankUp(CharacterRarityFlags.R, 3, log);
            await RankUp(CharacterRarityFlags.SR, 2, log);
            log($"{TextResourceTable.Get("[CharacterMenuTabCharacterRankUp]")} {ResourceStrings.Finished}");
        });

        async Task RankUp(CharacterRarityFlags rarityFlags, int count, Action<string> log)
        {
            bool IsCandidate(UserCharacterDtoInfo card) => (card.RarityFlags & rarityFlags) != 0 && !string.IsNullOrEmpty(card.Guid);
            var candidateIds = (UserSyncData.UserCharacterDtoInfos ?? [])
                .Where(IsCandidate)
                .GroupBy(d => d.CharacterId)
                .Where(group => group.Count() >= count)
                .Select(group => group.Key)
                .ToArray();
            foreach (var characterId in candidateIds)
            {
                if (CharacterTable.GetById(characterId) is not { ElementType: not ElementType.Star }) continue;
                // 前一组的响应可能改变角色、锁定状态或编队。每次都从合并后的数据重新选素材。
                var data = UserSyncData;
                var deployedGuids = (data.UserDeckDtoInfos ?? [])
                    .Where(deck => deck.DeckUseContentType is DeckUseContentType.Boss or DeckUseContentType.Auto)
                    .SelectMany(deck => deck.GetUserCharacterGuids())
                    .ToHashSet();
                bool IsProtected(UserCharacterDtoInfo d) => d.IsLocked || data.IsLevelLinkMember(d.Guid) || deployedGuids.Contains(d.Guid);

                var infos = (data.UserCharacterDtoInfos ?? [])
                    .Where(d => d.CharacterId == characterId && IsCandidate(d))
                    .DistinctBy(d => d.Guid)
                    .OrderByDescending(IsProtected).ThenByDescending(d => d.Level).ToList();
                if (infos.Count < count) continue;
                var main = infos[0];
                var materials = infos.Skip(1).Where(d => !IsProtected(d) && d.Level <= main.Level).OrderBy(d => d.Level).Take(count - 1).ToList();
                if (materials.Count < count - 1) continue;

                try
                {
                    await GetResponse<RankUpRequest, RankUpResponse>(new RankUpRequest
                    {
                        RankUpList = new List<CharacterRankUpMaterialInfo>
                        {
                            new() {TargetGuid = main.Guid, MaterialGuid1 = materials[0].Guid, MaterialGuid2 = materials.Count == 1 ? null : materials[1].Guid}
                        }
                    });
                }
                catch (ApiErrorException e) when (e.ErrorCode is not (ErrorCode.CommonNoSession or ErrorCode.CommonLoggedInAnotherDevice))
                {
                    // 一组失败不影响其他组；会话失效仍然向上抛，让任务停下
                    log(e.Message);
                    continue;
                }

                CharacterTable.GetCharacterName(main.CharacterId, out var name1, out var name2);
                if (!name2.IsNullOrEmpty()) name1 = $"[{name2}] {name1}";

                log(
                    $"{TextResourceTable.Get("[ItemBoxButtonUse]")} {TextResourceTable.Get("[CommonFooterCharacterButtonLabel]")} {name1} X {count}, {TextResourceTable.Get(main.RarityFlags)}");
            }
        }
    }
}
