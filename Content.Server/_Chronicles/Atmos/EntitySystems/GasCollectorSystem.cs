// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: System handling GasCollector modes, power draw, verbs and gas generation.

using System.Diagnostics.CodeAnalysis;
using Content.Server._Chronicles.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Random;

namespace Content.Server._Chronicles.Atmos.EntitySystems;

public sealed class GasCollectorSystem : EntitySystem
{
    [Dependency] private readonly AtmosphereSystem _atmosphere = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly PowerReceiverSystem _power = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GasCollectorComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<GasCollectorComponent, AtmosDeviceUpdateEvent>(OnAtmosUpdate);
        SubscribeLocalEvent<GasCollectorComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<GasCollectorComponent, ExaminedEvent>(OnExamined);
    }

    private void OnStartup(Entity<GasCollectorComponent> ent, ref ComponentStartup args)
    {
        UpdatePowerLoad(ent);
    }

    private void OnExamined(Entity<GasCollectorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var modeName = GetModeName(ent.Comp.Mode);
        var timeLeft = Math.Max(0, (int)(ent.Comp.CycleInterval - ent.Comp.Accumulator));

        args.PushMarkup($"Режим работы: [color=cyan]{modeName}[/color].");
        args.PushMarkup($"До следующего сброса смеси: [color=yellow]{timeLeft} сек.[/color]");
    }

    private void OnGetVerbs(Entity<GasCollectorComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;

        args.Verbs.Add(new Verb
        {
            Text = "Режим: Умеренный",
            Category = VerbCategory.SelectType,
            Disabled = ent.Comp.Mode == GasCollectorMode.Moderate,
            Priority = 1,
            Act = () => SetMode(ent, GasCollectorMode.Moderate, user)
        });

        args.Verbs.Add(new Verb
        {
            Text = "Режим: Стандартный",
            Category = VerbCategory.SelectType,
            Disabled = ent.Comp.Mode == GasCollectorMode.Standard,
            Priority = 2,
            Act = () => SetMode(ent, GasCollectorMode.Standard, user)
        });

        args.Verbs.Add(new Verb
        {
            Text = "Режим: Повышенная производительность",
            Category = VerbCategory.SelectType,
            Disabled = ent.Comp.Mode == GasCollectorMode.HighPerformance,
            Priority = 3,
            Act = () => SetMode(ent, GasCollectorMode.HighPerformance, user)
        });
    }

    private void SetMode(Entity<GasCollectorComponent> ent, GasCollectorMode newMode, EntityUid user)
    {
        if (ent.Comp.Mode == newMode)
            return;

        ent.Comp.Mode = newMode;
        UpdatePowerLoad(ent);

        _popup.PopupEntity($"Режим коллектора: {GetModeName(newMode)}", ent, user);
    }

    private void UpdatePowerLoad(Entity<GasCollectorComponent> ent)
    {
        if (!TryComp<ApcPowerReceiverComponent>(ent, out var receiver))
            return;

        receiver.Load = ent.Comp.Mode switch
        {
            GasCollectorMode.Moderate => ent.Comp.ModeratePowerLoad,
            GasCollectorMode.Standard => ent.Comp.StandardPowerLoad,
            GasCollectorMode.HighPerformance => ent.Comp.HighPerfPowerLoad,
            _ => ent.Comp.StandardPowerLoad
        };
    }

    private void OnAtmosUpdate(Entity<GasCollectorComponent> ent, ref AtmosDeviceUpdateEvent args)
    {
        var comp = ent.Comp;

        if (!Transform(ent).Anchored || !_power.IsPowered(ent.Owner))
            return;

        if (!GetValidEnvironment(ent, out var environment))
            return;

        if (environment.Pressure >= comp.MaxExternalPressure)
            return;

        comp.Accumulator += args.dt;

        if (comp.Accumulator < comp.CycleInterval)
            return;

        comp.Accumulator -= comp.CycleInterval;

        var (minMoles, maxMoles) = comp.Mode switch
        {
            GasCollectorMode.Moderate => (comp.ModerateMinMoles, comp.ModerateMaxMoles),
            GasCollectorMode.Standard => (comp.StandardMinMoles, comp.StandardMaxMoles),
            GasCollectorMode.HighPerformance => (comp.HighPerfMinMoles, comp.HighPerfMaxMoles),
            _ => (comp.StandardMinMoles, comp.StandardMaxMoles)
        };

        var targetMoles = _random.NextFloat(minMoles, maxMoles);

        var allowableMoles = (comp.MaxExternalPressure - environment.Pressure) * environment.Volume /
                             (comp.SpawnTemperature * Atmospherics.R);
        var actualMoles = Math.Clamp(allowableMoles, 0f, targetMoles);

        if (actualMoles < Atmospherics.GasMinMoles)
            return;

        var mixture = GenerateGasMixture(actualMoles, comp.SpawnTemperature);
        _atmosphere.Merge(environment, mixture);

        _audio.PlayPvs(comp.ReleaseSound, ent);
    }

    private GasMixture GenerateGasMixture(float totalMoles, float temperature)
    {
        var mixture = new GasMixture(1) { Temperature = temperature };
        var weights = new Dictionary<Gas, float>
        {
            [Gas.Nitrogen] = _random.NextFloat(14f, 28f),
            [Gas.CarbonDioxide] = _random.NextFloat(14f, 28f),
            [Gas.WaterVapor] = _random.NextFloat(14f, 28f),
            [Gas.Oxygen] = _random.NextFloat(12f, 24f),
            [Gas.NitrousOxide] = _random.NextFloat(10f, 22f),
            [Gas.Ammonia] = _random.NextFloat(10f, 22f)
        };

        if (_random.Prob(0.20f))
            weights[Gas.Oxygen] += _random.NextFloat(25f, 45f);

        if (_random.Prob(0.15f))
            weights[Gas.Plasma] = _random.NextFloat(3f, 9f);

        if (_random.Prob(0.05f))
            weights[Gas.Tritium] = _random.NextFloat(0.5f, 2.5f);

        if (_random.Prob(0.05f))
            weights[Gas.Frezon] = _random.NextFloat(0.5f, 2.5f);

        var totalWeight = 0f;
        foreach (var w in weights.Values)
            totalWeight += w;

        if (totalWeight <= 0f)
            return mixture;

        foreach (var (gas, weight) in weights)
        {
            var moles = totalMoles * (weight / totalWeight);
            if (moles > 0f)
                mixture.SetMoles(gas, moles);
        }

        return mixture;
    }

    private bool GetValidEnvironment(Entity<GasCollectorComponent> ent, [NotNullWhen(true)] out GasMixture? environment)
    {
        var transform = Transform(ent);
        var position = _transform.GetGridOrMapTilePosition(ent, transform);

        if (_atmosphere.IsTileSpace(transform.GridUid, transform.MapUid, position))
        {
            environment = null;
            return false;
        }

        environment = _atmosphere.GetContainingMixture((ent.Owner, transform), true, true);
        return environment != null;
    }

    private static string GetModeName(GasCollectorMode mode) => mode switch
    {
        GasCollectorMode.Moderate => "Умеренный",
        GasCollectorMode.Standard => "Стандартный",
        GasCollectorMode.HighPerformance => "Повышенная производительность",
        _ => "Неизвестно"
    };
}
