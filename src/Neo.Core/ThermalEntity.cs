namespace Neo.Core;

[Flags]
public enum ThermalTags
{
    None = 0,
    Freezable = 1,
    Cookable = 2,
    HeatSensitiveOrgan = 4,
    HeatGenerator = 8,
    Corpse = 16
}

public enum CookingStage { Raw, Cooked, Charred }

public sealed record ThermalEntity(
    string InstanceId,
    string DefinitionId,
    string PositionId,
    int Heat,
    int Capacity,
    ThermalTags Tags = ThermalTags.None)
{
    public CookingStage Cooking { get; internal init; }
    public bool OrganInactive { get; internal init; }

    public bool IsIceBridge => Tags.HasFlag(ThermalTags.Freezable) && Heat == 0;
    public bool IsEdible => Tags.HasFlag(ThermalTags.Cookable) && Cooking != CookingStage.Charred;
    public bool HasActiveOrgan => Tags.HasFlag(ThermalTags.HeatSensitiveOrgan) && !OrganInactive;
}
