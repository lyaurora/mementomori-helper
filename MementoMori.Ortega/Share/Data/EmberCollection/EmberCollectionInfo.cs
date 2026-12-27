using System.ComponentModel;
using MementoMori.Ortega.Share.Data.Equipment;
using MementoMori.Ortega.Share.Data.Shop;
using MementoMori.Ortega.Share.Master.Attributes;
using MementoMori.Ortega.Share.Master.Table;
using MessagePack;

namespace MementoMori.Ortega.Share.Data.EmberCollection;

[MessagePackObject(true)]
public class EmberCollectionPackInfo
{
    public long EmberCollectionId { get; set; }
    public int ElapsedDayCount { get; set; }
    public long LocalEndTimestamp { get; set; }
    public ShopProductDefault ShopProductDefault { get; set; }
}

[MessagePackObject(true)]
public class EmberCollectionParameterInfo
{
    [Description("全キャラのベースパラメータ変化")]
    public List<BaseParameterChangeInfo> BaseParameterChangeInfos { get; set; }

    [Description("全キャラのバトルパラメータ変化")]
    public List<BattleParameterChangeInfo> BattleParameterChangeInfos { get; set; }

    public void Init()
    {
        BaseParameterChangeInfos = new List<BaseParameterChangeInfo>();
        BattleParameterChangeInfos = new List<BattleParameterChangeInfo>();
    }

    public void Clear()
    {
        BaseParameterChangeInfos?.Clear();
        BattleParameterChangeInfos?.Clear();
    }

    public void Setup(List<long> receivedRewardIdList)
    {
        if (receivedRewardIdList == null || receivedRewardIdList.Count == 0) return;
        foreach (var rewardId in receivedRewardIdList)
        {
            var mb = Masters.EmberCollectionTable.GetById(rewardId);
            if (mb?.ParameterRewardInfo == null) continue;
            if (mb.ParameterRewardInfo.BaseParameterChangeInfos != null)
            {
                BaseParameterChangeInfos.AddRange(mb.ParameterRewardInfo.BaseParameterChangeInfos);
            }
            if (mb.ParameterRewardInfo.BattleParameterChangeInfos != null)
            {
                BattleParameterChangeInfos.AddRange(mb.ParameterRewardInfo.BattleParameterChangeInfos);
            }
        }
    }
}

[Description("種火収集パラメータ報酬")]
[MessagePackObject(true)]
public class EmberCollectionParameterRewardInfo
{
    [Description("ベースパラメータ効果")]
    [PropertyOrder(1)]
    [Nest(true, 1)]
    public IReadOnlyList<BaseParameterChangeInfo> BaseParameterChangeInfos { get; set; }

    [Description("バトルパラメータ効果")]
    [PropertyOrder(2)]
    [Nest(true, 1)]
    public IReadOnlyList<BattleParameterChangeInfo> BattleParameterChangeInfos { get; set; }
}

[MessagePackObject(true)]
public class EmberCollectionSyncData
{
    public long TotalPoint { get; set; }
    public bool IsTransitioned { get; set; }
    public long LastTransitionPoint { get; set; }
    public List<long> ReceivedRewardIdList { get; set; }
}
