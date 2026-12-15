using MessagePack;

namespace MementoMori.Ortega.Share.Data.ApiInterface.Gacha;

[OrtegaApi("gacha/buyRecyclePointTradeCount", true, false)]
[MessagePackObject(true)]
public class BuyRecyclePointTradeCountRequest : ApiRequestBase
{
    public long GachaCaseId { get; set; }
    public long BuyCount { get; set; }
}

[MessagePackObject(true)]
public class BuyRecyclePointTradeCountResponse : ApiResponseBase, IUserSyncApiResponse
{
    public long RemainingTradeCount { get; set; }
    public UserSyncData UserSyncData { get; set; }
}

[OrtegaApi("gacha/exchangeRecyclePoint", true, false)]
[MessagePackObject(true)]
public class ExchangeRecyclePointRequest : ApiRequestBase
{
    public long GachaCaseId { get; set; }
    public Dictionary<long, long> TradeCountDict { get; set; }
}

[MessagePackObject(true)]
public class ExchangeRecyclePointResponse : ApiResponseBase, IUserSyncApiResponse
{
    public long RemainingTradeCount { get; set; }
    public UserSyncData UserSyncData { get; set; }
}
