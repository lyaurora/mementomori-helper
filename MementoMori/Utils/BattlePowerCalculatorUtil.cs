using MementoMori.Common;
using MementoMori.Ortega.Custom;
using MementoMori.Ortega.Share.Calculators;
using MementoMori.Ortega.Share.Data.Battle;
using MementoMori.Ortega.Share.Data.Character;
using MementoMori.Ortega.Share.Data.DtoInfo;
using MementoMori.Ortega.Share.Extensions;
using MementoMori.Ortega.Share.Master.Data;

namespace MementoMori.Ortega.Common.Utils;

public static class BattlePowerCalculatorUtil
{
    public static long GetCharacterBattlePower(long characterId)
    {
        var characterMb = CharacterTable.GetById(characterId);
        return BattlePowerCalculator.CalculateBattlePower(characterMb.InitialBattleParameter, characterMb.BaseParameterCoefficient);
    }

    public static long GetCharacterBattlePower(List<long> characterIds)
    {
        long result = 0;
        foreach (var characterId in characterIds)
        {
            var characterMb = CharacterTable.GetById(characterId);
            result += BattlePowerCalculator.CalculateBattlePower(characterMb.InitialBattleParameter, characterMb.BaseParameterCoefficient);
        }

        return result;
    }

    public static long GetUserCharacterBattlePower(long userId, string userCharacterGuid, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        var syncData = GetSyncDataOrDefault(userId);
        if (syncData == null) return 0;
        var info = syncData.GetUserCharacterInfoByUserCharacterGuid(userCharacterGuid);
        if (info == null) return 0;
        return GetUserCharacterBattlePower(userId, info, lockEquipmentDeckType);
    }

    public static long GetUserCharacterBattlePower(long userId, UserCharacterDtoInfo userCharacterDtoInfo, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (userCharacterDtoInfo == null) return 0;
        var syncData = GetSyncDataOrDefault(userId);
        if (syncData == null) return 0;
        var info = syncData.GetUserCharacterInfoByUserCharacterDtoInfo(userCharacterDtoInfo);
        if (info == null) return 0;
        return GetUserCharacterBattlePower(userId, info, lockEquipmentDeckType);
    }

    public static long GetUserCharacterBattlePower(long userId, UserCharacterInfo userCharacterInfo, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (userCharacterInfo == null) return 0;
        var (baseParameter, battleParameter) = CalcCharacterBattleParameter(userId, userCharacterInfo, lockEquipmentDeckType);
        return BattlePowerCalculator.CalculateBattlePower(battleParameter, baseParameter);
    }

    public static long GetUserCharacterBattlePower(Ortega.Share.Data.UserSyncData syncData, UserCharacterDtoInfo userCharacterDtoInfo,
        ICharacterParameterInfo collectionParameterInfo,
        LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (syncData == null || userCharacterDtoInfo == null) return 0;
        var info = syncData.GetUserCharacterInfoByUserCharacterDtoInfo(userCharacterDtoInfo);
        if (info == null) return 0;
        var rank = syncData.UserStatusDtoInfo?.Rank ?? 0;
        var userEquipmentDtoInfos = syncData.GetUserEquipmentDtoInfosByCharacterGuid(info.Guid, lockEquipmentDeckType);
        var (baseParameter, battleParameter) = info.CalcCharacterBattleParameter(userEquipmentDtoInfos, collectionParameterInfo, rank);
        return BattlePowerCalculator.CalculateBattlePower(battleParameter, baseParameter);
    }

    public static long GetUserCharacterBattlePower(long userId, List<string> userCharacterGuids, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (userCharacterGuids == null || userCharacterGuids.Count == 0) return 0;
        var syncData = GetSyncDataOrDefault(userId);
        if (syncData == null) return 0;
        return GetUserCharactersBattlePower(syncData, userCharacterGuids, lockEquipmentDeckType);
    }

    public static long GetUserCharactersBattlePower(long userId, List<string> userCharacterGuids, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (userCharacterGuids == null || userCharacterGuids.Count == 0) return 0;
        var syncData = GetSyncDataOrDefault(userId);
        if (syncData == null) return 0;
        return GetUserCharactersBattlePower(syncData, userCharacterGuids, lockEquipmentDeckType);
    }

    /// <summary>Total battle power of the given characters including element bonus, collection and ember collection parameter bonuses.</summary>
    public static long GetUserCharactersBattlePower(Ortega.Share.Data.UserSyncData syncData, List<string> userCharacterGuids, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (syncData == null || userCharacterGuids == null || userCharacterGuids.Count == 0) return 0;

        var characters = new List<UserCharacterInfo>();
        var characterMbs = new List<CharacterMB>();
        foreach (var guid in userCharacterGuids)
        {
            if (string.IsNullOrEmpty(guid)) continue;
            var info = syncData.GetUserCharacterInfoByUserCharacterGuid(guid);
            if (info == null) continue;
            var characterMb = Masters.CharacterTable.GetById(info.CharacterId);
            if (characterMb == null) continue;
            characters.Add(info);
            characterMbs.Add(characterMb);
        }
        if (characters.Count == 0) return 0;

        var elementBonusDict = BattleParameterExtension.CalcElementParameterBonus(characterMbs, characters.Count);
        var rank = syncData.UserStatusDtoInfo?.Rank ?? 0;
        var characterParameterInfo = (syncData.UserCharacterCollectionDtoInfos ?? []).CalcCharacterParameterInfo(syncData.EmberCollectionSyncData?.ReceivedRewardIdList);

        long totalPower = 0;
        for (var i = 0; i < characters.Count; i++)
        {
            var info = characters[i];
            var characterMb = characterMbs[i];
            var userEquipmentDtoInfos = syncData.GetUserEquipmentDtoInfosByCharacterGuid(info.Guid, lockEquipmentDeckType);
            var (baseParameter, battleParameter) = info.CalcCharacterBattleParameter(userEquipmentDtoInfos, characterParameterInfo, rank);
            if (elementBonusDict.TryGetValue(characterMb.ElementType, out var bonusList) && bonusList.Count > 0)
            {
                BattleParameterExtension.GetParameterBonusResult(battleParameter, bonusList, info.Level);
            }
            totalPower += BattlePowerCalculator.CalculateBattlePower(battleParameter, baseParameter);
        }
        return totalPower;
    }

    public static long GetUserCharacterNextRarityBattlePower(UserCharacterDtoInfo userCharacterDtoInfo)
    {
        throw new NotImplementedException();
    }

    public static long GetUserCharacterNextLevelBattlePower(UserCharacterDtoInfo userCharacterDtoInfo)
    {
        throw new NotImplementedException();
    }

    public static long GetUserCharacterPrevLevelBattlePower(UserCharacterDtoInfo userCharacterDtoInfo)
    {
        throw new NotImplementedException();
    }

    public static long GetUserDeckBattlePower(long userId, DeckUseContentType deckUseContentType, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        var syncData = GetSyncDataOrDefault(userId);
        if (syncData == null) return 0;
        return GetUserDeckBattlePower(syncData, deckUseContentType, lockEquipmentDeckType);
    }

    public static long GetUserDeckBattlePower(Ortega.Share.Data.UserSyncData syncData, DeckUseContentType deckUseContentType, LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (syncData?.UserDeckDtoInfos == null) return 0;
        var userDeckDtoInfo = syncData.UserDeckDtoInfos.FirstOrDefault(d => d.DeckUseContentType == deckUseContentType);
        if (userDeckDtoInfo == null) return 0;
        return GetUserCharactersBattlePower(syncData, userDeckDtoInfo.GetUserCharacterGuids(), lockEquipmentDeckType);
    }

    public static ValueTuple<BaseParameter, BattleParameter> CalcCharacterBattleParameter(long userId, string userCharacterGuid,
        LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        var userCharacterDtoInfo = GetSyncDataOrDefault(userId)?.GetUserCharacterInfoByUserCharacterGuid(userCharacterGuid);
        if (userCharacterDtoInfo == null) return (new BaseParameter(), new BattleParameter());
        return CalcCharacterBattleParameter(userId, userCharacterDtoInfo, lockEquipmentDeckType);
    }

    public static ValueTuple<BaseParameter, BattleParameter> CalcCharacterBattleParameter(long userId, UserCharacterInfo? userCharacterInfo,
        LockEquipmentDeckType lockEquipmentDeckType = LockEquipmentDeckType.None)
    {
        if (userCharacterInfo == null) return (new BaseParameter(), new BattleParameter());
        var syncData = GetSyncDataOrDefault(userId);
        if (syncData == null) return (new BaseParameter(), new BattleParameter());
        var rank = syncData.UserStatusDtoInfo?.Rank ?? 0;
        var userEquipmentDtoInfos = syncData.GetUserEquipmentDtoInfosByCharacterGuid(userCharacterInfo.Guid, lockEquipmentDeckType);
        var characterCollectionDtoInfos = syncData.UserCharacterCollectionDtoInfos();
        var emberRewardIds = syncData.EmberCollectionSyncData?.ReceivedRewardIdList;
        var characterParameterInfo = (characterCollectionDtoInfos ?? []).CalcCharacterParameterInfo(emberRewardIds);
        var parameter = userCharacterInfo.CalcCharacterBattleParameter(userEquipmentDtoInfos, characterParameterInfo, rank);
        return parameter;
    }

    private static Ortega.Share.Data.UserSyncData? GetSyncDataOrDefault(long userId)
    {
        var accountManager = Services.Get<AccountManager>();
        return accountManager.TryGet(userId, out var account) ? account.Funcs?.UserSyncData : null;
    }

    public static ValueTuple<BaseParameter, BattleParameter> CalcCharacterBattleParameterForPictureBook(long characterId, CharacterRarityFlags rarityFlags, long level)
    {
        // CharacterTable CharacterTable = Masters.CharacterTable;
        // CharacterMB characterMB;
        // BaseParameterType mainParameterType = CharacterUtil.GetMainParameterType(characterMB.JobFlags);
        // BattleParameter InitialBattleParameter = characterMB.InitialBattleParameter;
        // int num = 0;
        // BattleParameter battleParameter = InitialBattleParameter.DeepCopy();
        // battleParameter.HP = (long)num;
        // BaseParameter baseParameter;
        // battleParameter.AttackPower = baseParameter;
        // long PhysicalDamageRelax = battleParameter.PhysicalDamageRelax;
        // battleParameter.PhysicalDamageRelax = PhysicalDamageRelax;
        // long MagicDamageRelax = battleParameter.MagicDamageRelax;
        // battleParameter.MagicDamageRelax = MagicDamageRelax;
        // int num2 = 0;
        // characterId.m_value = (long)num2;
        // throw new NullReferenceException();
        throw new NotImplementedException();
    }
}