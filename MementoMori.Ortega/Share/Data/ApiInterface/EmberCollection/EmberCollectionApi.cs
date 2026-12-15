using MementoMori.Ortega.Share.Data.EmberCollection;
using MementoMori.Ortega.Share.Data.Shop;
using MessagePack;

namespace MementoMori.Ortega.Share.Data.ApiInterface.EmberCollection;

[OrtegaApi("emberCollection/getInfo", true, false)]
[MessagePackObject(true)]
public class EmberCollectionGetInfoRequest : ApiRequestBase
{
}

[MessagePackObject(true)]
public class EmberCollectionGetInfoResponse : ApiResponseBase, IUserSyncApiResponse
{
    public List<EmberCollectionPackInfo> PackInfoList { get; set; }
    public List<long> DisplayFeatureRedirectSettingsIdList { get; set; }
    public UserSyncData UserSyncData { get; set; }
}

[OrtegaApi("emberCollection/receiveReward", true, false)]
[MessagePackObject(true)]
public class EmberCollectionReceiveRewardRequest : ApiRequestBase
{
    public long EmberCollectionId { get; set; }
}

[MessagePackObject(true)]
public class EmberCollectionReceiveRewardResponse : ApiResponseBase, IUserSyncApiResponse
{
    public List<RarityItem> RewardItemList { get; set; }
    public UserSyncData UserSyncData { get; set; }
}
