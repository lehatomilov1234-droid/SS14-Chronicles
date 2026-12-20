// Project: SS14 Chronicles
// Author: Chronicles Dev Team
// Description: System handling OxygenRegeneratorSystem modes.

using Content.Server.Atmos.EntitySystems;
using Content.Server.NodeContainer;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared._Chronicles.Atmos.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Server._Chronicles.Atmos.EntitySystems;

public sealed class OxygenRegeneratorSystem : EntitySystem
{
    [Dependency] private readonly AtmosphereSystem _atmosphere = default!;
    [Dependency] private readonly NodeContainerSystem _nodeContainer = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OxygenRegeneratorComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<OxygenRegeneratorComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<OxygenRegeneratorComponent, EntInsertedIntoContainerMessage>(OnSlotChanged);
        SubscribeLocalEvent<OxygenRegeneratorComponent, EntRemovedFromContainerMessage>(OnSlotChanged);
        SubscribeLocalEvent<OxygenRegeneratorComponent, AtmosDeviceUpdateEvent>(OnAtmosUpdate);
        SubscribeLocalEvent<OxygenRegeneratorComponent, ExaminedEvent>(OnRegeneratorExamined);
        SubscribeLocalEvent<OxygenRegeneratorComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<OxygenRegeneratorComponent, ActivateInWorldEvent>(OnActivate);

        SubscribeLocalEvent<OxygenFilterCartridgeComponent, ExaminedEvent>(OnCartridgeExamined);
    }

    private void OnInit(Entity<OxygenRegeneratorComponent> ent, ref ComponentInit args)
    {
        _itemSlots.AddItemSlot(ent.Owner, OxygenRegeneratorComponent.CartridgeSlotId, ent.Comp.CartridgeSlot);
        UpdateVisuals(ent);
    }

    private void OnRemove(Entity<OxygenRegeneratorComponent> ent, ref ComponentRemove args)
    {
        _itemSlots.RemoveItemSlot(ent.Owner, ent.Comp.CartridgeSlot);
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
            Text = ent.Comp.Enabled ? "Отключить регенератор" : "Включить регенератор",
            Act = () => TogglePower(ent, user)
        });
    }

    private void TogglePower(Entity<OxygenRegeneratorComponent> ent, EntityUid user)
    {
        ent.Comp.Enabled = !ent.Comp.Enabled;
        Dirty(ent);
        UpdateVisuals(ent);

        var status = ent.Comp.Enabled ? "включен" : "выключен";
        _popup.PopupEntity($"Регенератор кислорода {status}.", ent, user);
    }

    private void OnRegeneratorExamined(Entity<OxygenRegeneratorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var stateText = ent.Comp.Enabled ? "[color=green]Включен[/color]" : "[color=red]Выключен[/color]";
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
            args.PushMarkup($"Ресурс картриджа: [color=cyan]{percent}%[/color] (осталось ~{remainingMoles} моль CO2).");
        }
    }

    private void OnAtmosUpdate(Entity<OxygenRegeneratorComponent> ent, ref AtmosDeviceUpdateEvent args)
    {
        var comp = ent.Comp;

        if (!comp.Enabled || !Transform(ent).Anchored)
            return;

        var cartridgeUid = comp.CartridgeSlot.Item;
        if (cartridgeUid == null || !TryComp<OxygenFilterCartridgeComponent>(cartridgeUid, out var cartridge))
            return;

        if (cartridge.CurrentCharge <= 0f)
            return;

        if (!_nodeContainer.TryGetNodes(ent.Owner, comp.InletName, comp.OutletName, out PipeNode? inlet, out PipeNode? outlet))
            return;

        var inletAir = inlet.Air;
        var outletAir = outlet.Air;

        if (inletAir.TotalMoles < Atmospherics.GasMinMoles || outletAir.Pressure >= comp.MaxOutletPressure)
            return;

        var transferVolume = Math.Min(inletAir.Volume, comp.TransferRate * args.dt);
        if (transferVolume <= 0f)
            return;

        var ratio = transferVolume / inletAir.Volume;
        var sample = inletAir.RemoveRatio(ratio);

        if (sample.TotalMoles < Atmospherics.GasMinMoles)
            return;

        var co2Moles = sample.GetMoles(Gas.CarbonDioxide);
        var otherMoles = sample.TotalMoles - co2Moles;

        var wear = co2Moles + otherMoles * comp.ImpurityWearMultiplier;

        if (wear > cartridge.CurrentCharge && wear > 0f)
        {
            var affordableRatio = cartridge.CurrentCharge / wear;
            var unprocessed = sample.RemoveRatio(1f - affordableRatio);
            _atmosphere.Merge(inletAir, unprocessed);

            co2Moles = sample.GetMoles(Gas.CarbonDioxide);
            otherMoles = sample.TotalMoles - co2Moles;
            wear = cartridge.CurrentCharge;
        }

        if (co2Moles > 0f)
        {
            sample.SetMoles(Gas.CarbonDioxide, 0f);
            var producedO2 = co2Moles * comp.ConversionEfficiency;
            sample.AdjustMoles(Gas.Oxygen, producedO2);

            var heatCapacity = _atmosphere.GetHeatCapacity(sample, true);
            if (heatCapacity > 0f)
            {
                sample.Temperature += (co2Moles * comp.HeatPerMoleCO2) / heatCapacity;
            }
        }

        cartridge.CurrentCharge = Math.Max(0f, cartridge.CurrentCharge - wear);
        Dirty(cartridgeUid.Value, cartridge);

        if (cartridge.CurrentCharge <= 0f)
        {
            _appearance.SetData(cartridgeUid.Value, OxygenCartridgeVisuals.Depleted, true);
            UpdateVisuals(ent);
        }

        _atmosphere.Merge(outletAir, sample);
    }

    private void UpdateVisuals(Entity<OxygenRegeneratorComponent> ent)
    {
        if (!ent.Comp.Enabled)
        {
            _appearance.SetData(ent, OxygenRegeneratorVisuals.State, OxygenRegeneratorState.Off);
            return;
        }

        var cartridgeUid = ent.Comp.CartridgeSlot.Item;
        if (cartridgeUid == null || !TryComp<OxygenFilterCartridgeComponent>(cartridgeUid, out var cartridge))
        {
            _appearance.SetData(ent, OxygenRegeneratorVisuals.State, OxygenRegeneratorState.NoCartridge);
            return;
        }

        var state = cartridge.CurrentCharge > 0f
            ? OxygenRegeneratorState.Active
            : OxygenRegeneratorState.Depleted;

        _appearance.SetData(ent, OxygenRegeneratorVisuals.State, state);
    }
}
