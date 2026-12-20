// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: AutoGenerateComponentState.

using Content.Shared.Containers.ItemSlots;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Chronicles.Atmos.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OxygenRegeneratorComponent : Component
{
    public const string CartridgeSlotId = "cartridge_slot";

    [DataField]
    public ItemSlot CartridgeSlot = new();

    [DataField, AutoNetworkedField]
    public bool Enabled = true;

    [DataField]
    public string InletName = "inlet";

    [DataField]
    public string OutletName = "outlet";

    [DataField]
    public float TransferRate = 20f;

    [DataField]
    public float MaxOutletPressure = 300f;

    [DataField]
    public float ConversionEfficiency = 0.65f;

    [DataField]
    public float ImpurityWearMultiplier = 0.25f;

    [DataField]
    public float HeatPerMoleCO2 = 1200f;
}

[Serializable, NetSerializable]
public enum OxygenRegeneratorVisuals : byte
{
    State
}

[Serializable, NetSerializable]
public enum OxygenRegeneratorState : byte
{
    Off,
    NoCartridge,
    Depleted,
    Active
}
