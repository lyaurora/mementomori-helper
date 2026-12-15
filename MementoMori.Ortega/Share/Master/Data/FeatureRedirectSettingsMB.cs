using System.ComponentModel;
using MementoMori.Ortega.Share.Data.MyPage;
using MementoMori.Ortega.Share.Enums;
using MementoMori.Ortega.Share.Master.Attributes;
using MessagePack;

namespace MementoMori.Ortega.Share.Master.Data;

[Description("機能リダイレクト設定MB")]
[MessagePackObject(true)]
public class FeatureRedirectSettingsMB : MasterBookBase
{
    [Description("テキスト")]
    [PropertyOrder(1)]
    public string TextKey { get; }

    [Description("機能リダイレクト設定の表示タイプ")]
    [PropertyOrder(2)]
    public FeatureRedirectDisplayType DisplayType { get; }

    [Description("遷移タイプ")]
    [PropertyOrder(3)]
    [Nest(false, 0)]
    public TransferDetailInfo TransferDetailInfo { get; }

    [Description("表示優先度")]
    [PropertyOrder(4)]
    public int SortOrder { get; }

    [SerializationConstructor]
    public FeatureRedirectSettingsMB(long id, bool? isIgnore, string memo, string textKey,
        FeatureRedirectDisplayType displayType, TransferDetailInfo transferDetailInfo, int sortOrder) : base(id, isIgnore, memo)
    {
        TextKey = textKey;
        DisplayType = displayType;
        TransferDetailInfo = transferDetailInfo;
        SortOrder = sortOrder;
    }

    public FeatureRedirectSettingsMB() : base(0, null, null) { }
}
