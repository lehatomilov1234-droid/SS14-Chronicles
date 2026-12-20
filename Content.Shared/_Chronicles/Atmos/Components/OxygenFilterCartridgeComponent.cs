// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: AutoGenerateComponentState.

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Chronicles.Atmos.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OxygenFilterCartridgeComponent : Component
{
    [DataField, AutoNetworkedField]
    public float CurrentCharge = 200f;

    [DataField]
    public float MaxCharge = 200f;
}

[Serializable, NetSerializable]
public enum OxygenCartridgeVisuals : byte
{
    Depleted
}
