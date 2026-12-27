// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: Component for OxygenFilterCartridge with 5 visual wear stages.

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Chronicles.Atmos.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OxygenFilterCartridgeComponent : Component
{
    [DataField, AutoNetworkedField]
    public float CurrentCharge = 100f;

    [DataField]
    public float MaxCharge = 100f;
}

[Serializable, NetSerializable]
public enum OxygenCartridgeVisuals : byte
{
    State
}

[Serializable, NetSerializable]
public enum OxygenCartridgeState : byte
{
    Full,       // 100% - 76% (oxygen_filter_ok)
    Damaged75,  // 75% - 51%  (oxygen_filter_75_bad)
    Damaged50,  // 50% - 26%  (oxygen_filter_50_bad)
    Damaged25,  // 25% - 1%   (oxygen_filter_25_bad)
    Depleted    // 0%         (oxygen_filter_bad)
}
