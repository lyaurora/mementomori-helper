using MementoMori.Ortega.Share.Data.Item;
using MementoMori.Ortega.Share.Data.Item.Model;
using MessagePack;

namespace MementoMori.Ortega.Share.Data.ApiInterface.Character;

[OrtegaApi("character/shardReversion", true, false)]
[MessagePackObject(true)]
public class ShardReversionRequest : ApiRequestBase
{
    public List<string> UserCharacterGuids { get; set; }
}

[MessagePackObject(true)]
public class ShardReversionResponse : ApiResponseBase, IUserSyncApiResponse
{
    public List<UserEquipment> RemovedEquipmentList { get; set; }
    public List<UserItem> ResultItems { get; set; }
    public UserSyncData UserSyncData { get; set; }
}
