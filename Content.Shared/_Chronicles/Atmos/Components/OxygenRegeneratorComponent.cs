// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: OxygenRegenerator component powered by APC network with static CO2 processing rate.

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
    public string PortName = "port";

    [DataField]
    public float Co2ProcessRate = 0.5f;

    [DataField]
    public float MaxPortPressure = 300f;

    [DataField]
    public float ConversionEfficiency = 0.65f;

    [DataField]
    public float HeatPerMoleCO2 = 1200f;
}

[Serializable, NetSerializable]
public enum OxygenRegeneratorVisuals : byte
{
    State,
    Draining
}

[Serializable, NetSerializable]
public enum OxygenRegeneratorState : byte
{
    OffNoCartridge, // oxygengen_off_no_filter
    OffCartridge,   // oxygengen_off_filter
    OnNoCartridge,  // oxygengen_on_no_filter
    Depleted,       // oxygengen_on_filter_bad
    Active          // oxygengen_on_filter_good
}
