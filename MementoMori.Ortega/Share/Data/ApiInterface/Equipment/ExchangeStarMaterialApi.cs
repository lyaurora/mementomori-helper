using MementoMori.Ortega.Share.Data.Item;
using MessagePack;

namespace MementoMori.Ortega.Share.Data.ApiInterface.Equipment;

[OrtegaApi("equipment/exchangeStarMaterial", true, false)]
[MessagePackObject(true)]
public class ExchangeStarMaterialRequest : ApiRequestBase
{
    public int ConsumeCount { get; set; }
}

[MessagePackObject(true)]
public class ExchangeStarMaterialResponse : ApiErrorResponse, IUserSyncApiResponse
{
    public UserItem ResultItem { get; set; }
    public UserSyncData UserSyncData { get; set; }
}
