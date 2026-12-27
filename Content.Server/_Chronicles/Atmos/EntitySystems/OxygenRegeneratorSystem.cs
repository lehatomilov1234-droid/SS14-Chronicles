// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: System handling OxygenRegenerator powered by LV/APC cable network.

using Content.Server.Atmos.EntitySystems;
using Content.Server.Atmos.Piping.Unary.EntitySystems;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.NodeGroups;
using Content.Server.NodeContainer.Nodes;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared._Chronicles.Atmos.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;

namespace Content.Server._Chronicles.Atmos.EntitySystems;

public sealed class OxygenRegeneratorSystem : EntitySystem
{
    [Dependency] private readonly AtmosphereSystem _atmosphere = default!;
    [Dependency] private readonly NodeContainerSystem _nodeContainer = default!;
    [Dependency] private readonly GasPortableSystem _gasPortable = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly PowerReceiverSystem _powerReceiver = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OxygenRegeneratorComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<OxygenRegeneratorComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<OxygenRegeneratorComponent, EntInsertedIntoContainerMessage>(OnSlotChanged);
        SubscribeLocalEvent<OxygenRegeneratorComponent, EntRemovedFromContainerMessage>(OnSlotChanged);
        SubscribeLocalEvent<OxygenRegeneratorComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        SubscribeLocalEvent<OxygenRegeneratorComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<OxygenRegeneratorComponent, AtmosDeviceUpdateEvent>(OnAtmosUpdate);
        SubscribeLocalEvent<OxygenRegeneratorComponent, ExaminedEvent>(OnRegeneratorExamined);
        SubscribeLocalEvent<OxygenRegeneratorComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<OxygenRegeneratorComponent, ActivateInWorldEvent>(OnActivate);

        SubscribeLocalEvent<OxygenFilterCartridgeComponent, ComponentInit>(OnCartridgeInit);
        SubscribeLocalEvent<OxygenFilterCartridgeComponent, ExaminedEvent>(OnCartridgeExamined);
    }

    private void OnInit(Entity<OxygenRegeneratorComponent> ent, ref ComponentInit args)
    {
        _itemSlots.AddItemSlot(ent.Owner, OxygenRegeneratorComponent.CartridgeSlotId, ent.Comp.CartridgeSlot);
        _powerReceiver.SetPowerDisabled(ent.Owner, !ent.Comp.Enabled);
        UpdateVisuals(ent);
    }

    private void OnRemove(Entity<OxygenRegeneratorComponent> ent, ref ComponentRemove args)
    {
        _itemSlots.RemoveItemSlot(ent.Owner, ent.Comp.CartridgeSlot);
    }

    private void OnCartridgeInit(Entity<OxygenFilterCartridgeComponent> ent, ref ComponentInit args)
    {
        UpdateCartridgeVisuals(ent);
    }

    private void OnSlotChanged(Entity<OxygenRegeneratorComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == OxygenRegeneratorComponent.CartridgeSlotId)
            UpdateVisuals(ent);
    }

    private void OnSlotChanged(Entity<OxygenRegeneratorComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == OxygenRegeneratorComponent.CartridgeSlotId)
            UpdateVisuals(ent);
    }

    private void OnPowerChanged(Entity<OxygenRegeneratorComponent> ent, ref PowerChangedEvent args)
    {
        UpdateVisuals(ent);
    }

    private void OnAnchorChanged(Entity<OxygenRegeneratorComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (_nodeContainer.TryGetNode(ent.Owner, ent.Comp.PortName, out PipeNode? portableNode))
        {
            var xform = Transform(ent);
            portableNode.ConnectionsEnabled = args.Anchored && _gasPortable.FindGasPortIn(xform.GridUid, xform.Coordinates, out _);
            _appearance.SetData(ent, OxygenRegeneratorVisuals.Draining, portableNode.ConnectionsEnabled);
        }

        UpdateVisuals(ent);
    }

    private void OnActivate(Entity<OxygenRegeneratorComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        TogglePower(ent, args.User);
        args.Handled = true;
    }

    private void OnGetVerbs(Entity<OxygenRegeneratorComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = ent.Comp.Enabled ? "Выключить регенератор" : "Включить регенератор",
            Act = () => TogglePower(ent, user)
        });
    }

    private void TogglePower(Entity<OxygenRegeneratorComponent> ent, EntityUid user)
    {
        ent.Comp.Enabled = !ent.Comp.Enabled;
        Dirty(ent);

        _powerReceiver.SetPowerDisabled(ent.Owner, !ent.Comp.Enabled);
        UpdateVisuals(ent);

        var status = ent.Comp.Enabled ? "включен" : "выключен";
        _popup.PopupEntity($"Регенератор кислорода {status}.", ent, user);
    }

    private void OnRegeneratorExamined(Entity<OxygenRegeneratorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var isAnchored = Transform(ent).Anchored;
        var isPowered = _powerReceiver.IsPowered(ent.Owner);

        var stateText = !ent.Comp.Enabled
            ? "[color=red]Выключен[/color]"
            : (!isAnchored ? "[color=orange]Не прикручен к полу[/color]" : (isPowered ? "[color=green]Работает[/color]" : "[color=red]Нет электропитания[/color]"));

        args.PushMarkup($"Состояние: {stateText}.");

        var cartridgeUid = ent.Comp.CartridgeSlot.Item;
        if (cartridgeUid == null || !TryComp<OxygenFilterCartridgeComponent>(cartridgeUid, out var cartridge))
        {
            args.PushMarkup("[color=yellow]Картридж-фильтр не установлен.[/color]");
            return;
        }

        var percent = (int)Math.Round(cartridge.CurrentCharge / cartridge.MaxCharge * 100f);
        var color = percent > 25 ? "cyan" : (percent > 0 ? "orange" : "red");
        args.PushMarkup($"Ресурс установленного картриджа: [color={color}]{percent}%[/color].");
    }

    private void OnCartridgeExamined(Entity<OxygenFilterCartridgeComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var percent = (int)Math.Round(ent.Comp.CurrentCharge / ent.Comp.MaxCharge * 100f);
        var remainingMoles = (int)Math.Floor(ent.Comp.CurrentCharge);

        if (ent.Comp.CurrentCharge <= 0f)
        {
            args.PushMarkup("[color=red]Картридж полностью забит и не пригоден к работе.[/color]");
        }
        else
        {
            args.PushMarkup($"Ресурс поглотителя: [color=cyan]{percent}%[/color] (осталось ~{remainingMoles} моль CO2).");
        }
    }

    private void OnAtmosUpdate(Entity<OxygenRegeneratorComponent> ent, ref AtmosDeviceUpdateEvent args)
    {
        var comp = ent.Comp;

        if (!comp.Enabled || !Transform(ent).Anchored || !_powerReceiver.IsPowered(ent.Owner))
            return;

        var cartridgeUid = comp.CartridgeSlot.Item;
        if (cartridgeUid == null || !TryComp<OxygenFilterCartridgeComponent>(cartridgeUid, out var cartridge))
            return;

        if (cartridge.CurrentCharge <= 0f)
            return;

        if (args.Grid is not { } grid)
            return;

        GasMixture? portMixture = null;
        if (_nodeContainer.TryGetNode(ent.Owner, comp.PortName, out PortablePipeNode? portableNode) &&
            portableNode.ConnectionsEnabled &&
            portableNode.NodeGroup is PipeNet { NodeCount: > 1 } net)
        {
            if (net.Air.Pressure >= comp.MaxPortPressure)
                return;

            portMixture = net.Air;
        }

        var position = _transform.GetGridTilePositionOrDefault(ent.Owner);
        var environment = _atmosphere.GetTileMixture(grid, args.Map, position, true);
        if (environment == null)
            return;

        var availableCo2 = environment.GetMoles(Gas.CarbonDioxide);
        if (availableCo2 <= Atmospherics.GasMinMoles)
            return;

        var maxProcessable = comp.Co2ProcessRate * args.dt;
        var co2ToProcess = Math.Min(availableCo2, Math.Min(maxProcessable, cartridge.CurrentCharge));

        if (co2ToProcess <= 0f)
            return;

        var sourceTemp = environment.Temperature;
        environment.AdjustMoles(Gas.CarbonDioxide, -co2ToProcess);

        var producedO2 = co2ToProcess * comp.ConversionEfficiency;
        var outputO2Mix = new GasMixture(1f) { Temperature = sourceTemp };
        outputO2Mix.SetMoles(Gas.Oxygen, producedO2);

        var heatCapacity = _atmosphere.GetHeatCapacity(outputO2Mix, true);
        if (heatCapacity > 0f)
        {
            outputO2Mix.Temperature += (co2ToProcess * comp.HeatPerMoleCO2) / heatCapacity;
        }

        var cartridgeEnt = new Entity<OxygenFilterCartridgeComponent>(cartridgeUid.Value, cartridge);
        var oldState = GetCartridgeState(cartridge);

        cartridge.CurrentCharge = Math.Max(0f, cartridge.CurrentCharge - co2ToProcess);
        Dirty(cartridgeEnt);

        var newState = GetCartridgeState(cartridge);
        if (oldState != newState)
        {
            UpdateCartridgeVisuals(cartridgeEnt);
            if (newState == OxygenCartridgeState.Depleted)
                UpdateVisuals(ent);
        }

        if (portMixture != null)
            _atmosphere.Merge(portMixture, outputO2Mix);
        else
            _atmosphere.Merge(environment, outputO2Mix);
    }

    private OxygenCartridgeState GetCartridgeState(OxygenFilterCartridgeComponent cartridge)
    {
        if (cartridge.CurrentCharge <= 0f)
            return OxygenCartridgeState.Depleted;

        var ratio = cartridge.MaxCharge > 0f ? cartridge.CurrentCharge / cartridge.MaxCharge : 0f;

        return ratio switch
        {
            > 0.75f => OxygenCartridgeState.Full,
            > 0.50f => OxygenCartridgeState.Damaged75,
            > 0.25f => OxygenCartridgeState.Damaged50,
            _ => OxygenCartridgeState.Damaged25
        };
    }

    private void UpdateCartridgeVisuals(Entity<OxygenFilterCartridgeComponent> ent)
    {
        var state = GetCartridgeState(ent.Comp);
        _appearance.SetData(ent, OxygenCartridgeVisuals.State, state);
    }

    private void UpdateVisuals(Entity<OxygenRegeneratorComponent> ent)
    {
        var cartridgeUid = ent.Comp.CartridgeSlot.Item;
        OxygenFilterCartridgeComponent? cartridge = null;
        var hasCartridge = cartridgeUid != null && TryComp(cartridgeUid.Value, out cartridge);

        var isPoweredAndOn = ent.Comp.Enabled && Transform(ent).Anchored && _powerReceiver.IsPowered(ent.Owner);

        if (!isPoweredAndOn)
        {
            var offState = hasCartridge
                ? OxygenRegeneratorState.OffCartridge
                : OxygenRegeneratorState.OffNoCartridge;
            _appearance.SetData(ent, OxygenRegeneratorVisuals.State, offState);
            return;
        }

        if (!hasCartridge || cartridge == null)
        {
            _appearance.SetData(ent, OxygenRegeneratorVisuals.State, OxygenRegeneratorState.OnNoCartridge);
            return;
        }

        var state = cartridge.CurrentCharge > 0f
            ? OxygenRegeneratorState.Active
            : OxygenRegeneratorState.Depleted;

        _appearance.SetData(ent, OxygenRegeneratorVisuals.State, state);
    }
}
