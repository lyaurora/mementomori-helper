using MementoMori.Ortega.Share.Data.Item;
using MessagePack;

namespace MementoMori.Ortega.Share.Data.Present;

[MessagePackObject(true)]
public class PresentResultItem
{
    public PresentItem PresentItem { get; set; }
    public ItemSideResult ItemSideResult { get; set; }
}
