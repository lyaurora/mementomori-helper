using MementoMori.Ortega.Share.Data.TreasureChest;
using MessagePack;

namespace MementoMori.Ortega.Share.Data.ApiInterface.Item;

[OrtegaApi("item/bulkUseItem", true, false)]
[MessagePackObject(true)]
public class BulkUseItemRequest : ApiRequestBase
{
    public List<long> ItemMBIdList { get; set; }
    public List<long> TreasureChestMBIdList { get; set; }
    public bool IsAutoShardReversion { get; set; }
}

[MessagePackObject(true)]
public class BulkUseItemResponse : ApiResponseBase, IUserSyncApiResponse
{
    public List<TreasureChestReward> RewardItemList { get; set; }
    public UserSyncData UserSyncData { get; set; }
}
