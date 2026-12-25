using MementoMori.AddressableTools.JSON;

namespace MementoMori.AddressableTools.Catalog
{
    public class ObjectInitializationData
    {
        public string? Id { get; set; }
        public SerializedType ObjectType { get; set; } = new();
        public string? Data { get; set; }

        internal void Read(ObjectInitializationDataJson obj)
        {
            Id = obj.m_Id;
            ObjectType = new SerializedType();
            ObjectType.Read(obj.m_ObjectType ?? throw new InvalidDataException("The catalog provider has no object type."));
            Data = obj.m_Data;
        }
    }
}