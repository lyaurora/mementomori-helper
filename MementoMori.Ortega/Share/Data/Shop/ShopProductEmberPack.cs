using System.ComponentModel;
using MessagePack;

namespace MementoMori.Ortega.Share.Data.Shop;

[MessagePackObject(true)]
public class ShopProductEmberPack
{
    [Description("種火パックの商品一覧")]
    public List<ShopProductDefault> ShopProductDefaultList { get; set; }
}
