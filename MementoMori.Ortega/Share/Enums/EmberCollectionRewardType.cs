using System.ComponentModel;

namespace MementoMori.Ortega.Share.Enums;

[Description("種火収集報酬タイプ")]
public enum EmberCollectionRewardType
{
    [Description("アイテム")]
    Item = 1,
    [Description("パラメータ")]
    Parameter = 2,
}
