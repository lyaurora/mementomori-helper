using System.ComponentModel;

namespace MementoMori.Ortega.Share.Enums;

[Description("Webストア説明ダイアログ表示タイプ")]
public enum WebStoreDescriptionDialogDisplayType
{
    [Description("なし")]
    None = 0,
    [Description("Webストアリンク付きダイアログ")]
    Link = 1,
    [Description("Webストアリンク無しダイアログ")]
    NoLink = 2,
}
