using MementoMori.Ortega.Share.Data.DtoInfo;

namespace MementoMori.BlazorShared.Models;

public class CharacterEquipment
{
    public required string CharacterGuid { get; set; }
    public required string CharacterName { get; set; }
    public required string EquipmentGuid { get; set; }
    public required string EquipmentName { get; set; }
    public required UserEquipmentDtoInfo UserEquipmentDtoInfo { get; set; }
}
