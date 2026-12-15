using System.ComponentModel;
using MementoMori.Ortega.Share.Data.EmberCollection;
using MementoMori.Ortega.Share.Data.Shop;
using MementoMori.Ortega.Share.Enums;
using MementoMori.Ortega.Share.Master.Attributes;
using MessagePack;

namespace MementoMori.Ortega.Share.Master.Data;

[Description("種火収集")]
[MessagePackObject(true)]
public class EmberCollectionMB : MasterBookBase
{
    [Description("必要種火収集Pt")]
    [PropertyOrder(1)]
    public long Value { get; }

    [Description("無料報酬タイプ")]
    [PropertyOrder(2)]
    public EmberCollectionRewardType RewardType { get; }

    [Description("無料報酬アイテム")]
    [PropertyOrder(3)]
    [Nest(false, 0)]
    public IReadOnlyList<RarityItem> RewardItemList { get; }

    [Description("無料報酬パラメータ")]
    [PropertyOrder(4)]
    [Nest(false, 0)]
    public EmberCollectionParameterRewardInfo ParameterRewardInfo { get; }

    [Description("有償パックのShopProductDefaultMBのID")]
    [PropertyOrder(5)]
    public long ShopProductDefaultId { get; }

    [Description("この要求値達成後に表示する要求値の上限")]
    [PropertyOrder(6)]
    public long DisplayValue { get; }

    [SerializationConstructor]
    public EmberCollectionMB(long id, bool? isIgnore, string memo, long value, EmberCollectionRewardType rewardType,
        IReadOnlyList<RarityItem> rewardItemList, EmberCollectionParameterRewardInfo parameterRewardInfo,
        long shopProductDefaultId, long displayValue) : base(id, isIgnore, memo)
    {
        Value = value;
        RewardType = rewardType;
        RewardItemList = rewardItemList;
        ParameterRewardInfo = parameterRewardInfo;
        ShopProductDefaultId = shopProductDefaultId;
        DisplayValue = displayValue;
    }

    public EmberCollectionMB() : base(0, null, null) { }
}
