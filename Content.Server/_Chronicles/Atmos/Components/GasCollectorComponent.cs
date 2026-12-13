// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: Orbital Gas Collector component with 3 switchable intake modes.

using Content.Shared.Atmos;
using Robust.Shared.Audio;

namespace Content.Server._Chronicles.Atmos.Components;

[RegisterComponent]
public sealed partial class GasCollectorComponent : Component
{
    /// <summary>
    /// Текущий режим работы коллектора.
    /// </summary>
    [DataField]
    public GasCollectorMode Mode = GasCollectorMode.Standard;

    /// <summary>
    /// Накопленное время с последнего выброса газа (в секундах).
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float Accumulator = 0f;

    /// <summary>
    /// Интервал выброса газа в секундах
    /// </summary>
    [DataField]
    public float CycleInterval = 60f;

    /// <summary>
    /// Максимальное внешнее давление (кПа), при котором коллектор прекращает работу.
    /// </summary>
    [DataField]
    public float MaxExternalPressure = 300f;

    /// <summary>
    /// Температура выдаваемого газа.
    /// </summary>
    [DataField]
    public float SpawnTemperature = Atmospherics.T20C;

    // --- Настройки Умеренного режима ---
    [DataField]
    public float ModerateMinMoles = 5f;

    [DataField]
    public float ModerateMaxMoles = 13f;

    [DataField]
    public float ModeratePowerLoad = 1500f;

    // --- Настройки Стандартного режима ---
    [DataField]
    public float StandardMinMoles = 10f;

    [DataField]
    public float StandardMaxMoles = 25f;

    [DataField]
    public float StandardPowerLoad = 3000f;

    // --- Настройки Режима повышенной производительности ---
    [DataField]
    public float HighPerfMinMoles = 18f;

    [DataField]
    public float HighPerfMaxMoles = 42f;

    [DataField]
    public float HighPerfPowerLoad = 10000f;

    /// <summary>
    /// Звук стравливания порции газа в помещение.
    /// </summary>
    [DataField]
    public SoundSpecifier ReleaseSound = new SoundPathSpecifier("/Audio/Effects/spray.ogg");
}

public enum GasCollectorMode : byte
{
    Moderate,
    Standard,
    HighPerformance
}
