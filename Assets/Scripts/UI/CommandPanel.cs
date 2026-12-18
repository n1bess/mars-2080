using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>Panel at the bottom left: what is selected and what can be done with it.</summary>
    public sealed class CommandPanel
    {
        sealed class ActionButton
        {
            public Button Button;
            public Key Key;
            public Cost Cost;
            public System.Action Run;
            public System.Func<bool> Available;
            public System.Func<bool> Active;
            public System.Func<string> Blocked;
            public string Description;
        }

        // Buildings in four categories, so the keys stay free of the camera (WASD, Q, E) and the orders (F, X)
        static readonly (string name, string description, (BuildingKind kind, Key key)[] entries)[] Categories =
        {
            ("Energy", "Power plants, storage and pylons", new[]
            {
                (BuildingKind.PowerPylon, Key.P), (BuildingKind.SolarArray, Key.O), (BuildingKind.BatteryBank, Key.B),
                (BuildingKind.Reactor, Key.R), (BuildingKind.GeothermalPlant, Key.G)
            }),
            ("Infrastructure", "Housing, oxygen, mining and supply", new[]
            {
                (BuildingKind.Depot, Key.T), (BuildingKind.Habitat, Key.H), (BuildingKind.Electrolyzer, Key.L),
                (BuildingKind.AutoDrill, Key.K), (BuildingKind.SupplyPad, Key.U),
                (BuildingKind.TerraformingTower, Key.Y)
            }),
            ("Military", "Training and care of the troops", new[]
            {
                (BuildingKind.Barracks, Key.I), (BuildingKind.VehicleFactory, Key.V), (BuildingKind.DroneHangar, Key.O),
                (BuildingKind.RepairBay, Key.R), (BuildingKind.MedBay, Key.H)
            }),
            ("Defense", "Walls, turrets, sensors and shelter", new[]
            {
                (BuildingKind.Wall, Key.N), (BuildingKind.Gate, Key.M), (BuildingKind.GunTurret, Key.U),
                (BuildingKind.MissileTurret, Key.K), (BuildingKind.SensorMast, Key.J), (BuildingKind.Shelter, Key.L),
                (BuildingKind.Minefield, Key.B)
            })
        };

        /// <summary>Switches to the next building category.</summary>
        // The picture on each category tab
        static readonly BuildingKind[] CategoryIcons = { BuildingKind.SolarArray, BuildingKind.Habitat, BuildingKind.Barracks, BuildingKind.GunTurret };

        /// <summary>Number of building categories, shown as tabs above the build buttons.</summary>
        public static int CategoryCount => Categories.Length;

        static readonly (ResourceKind give, ResourceKind get, Key key)[] Trades =
        {
            (ResourceKind.Iron, ResourceKind.Ice, Key.I), (ResourceKind.Iron, ResourceKind.Silicon, Key.L),
            (ResourceKind.Ice, ResourceKind.Iron, Key.N), (ResourceKind.Ice, ResourceKind.Silicon, Key.M),
            (ResourceKind.Silicon, ResourceKind.Ice, Key.J), (ResourceKind.Silicon, ResourceKind.Iron, Key.K)
        };

        static readonly Dictionary<UnitKind, Key> TrainKeys = new Dictionary<UnitKind, Key>
        {
            { UnitKind.Colonist, Key.C }, { UnitKind.Rifleman, Key.R }, { UnitKind.RocketTrooper, Key.T }, 
            { UnitKind.Sniper, Key.N }, { UnitKind.Rover, Key.V }, { UnitKind.CombatRover, Key.B }, { UnitKind.TransportRover, Key.T },
            { UnitKind.ArtilleryRover, Key.R }, { UnitKind.SecurityMech, Key.M }, { UnitKind.SiegeTank, Key.M }, { UnitKind.MobileOutpost, Key.O },
            { UnitKind.ReconDrone, Key.R }, { UnitKind.StrikeDrone, Key.T }, { UnitKind.CargoDrone, Key.C },
            { UnitKind.DroneSwarm, Key.B }
        };

        static readonly (Stance stance, string name, string description, Key key)[] Stances =
        {
            (Stance.Aggressive, "Aggressive", "Chases every enemy it sees", Key.G),
            (Stance.Defensive, "Defensive", "Fights near its post and then returns", Key.J),
            (Stance.HoldPosition, "Hold", "Never moves on its own, only shoots what is in range", Key.K)
        };

        readonly GameBootstrap game;
        readonly VisualElement panel, portrait, cards, gauge, gaugeFill, queue, tabs, actions;
        readonly Label title, info, hint;
        readonly List<ActionButton> buttons = new List<ActionButton>();
        string hovered;
        ActionButton hoveredButton;
        int category;
        bool wasFinished;
        bool wasDemolishing;
        int queueSignature;
        bool dirty = true;

        public CommandPanel(VisualElement root, GameBootstrap owner)
        {
            game = owner;
            panel = Ui.Add(root, "selection", true);
            VisualElement top = Ui.Add(panel, "selection-top");
            portrait = Ui.Add(top, "portrait");
            VisualElement text = Ui.Add(top, "selection-text");
            title = Ui.AddLabel(text, "", "selection-title");
            info = Ui.AddLabel(text, "", "selection-info");
            gauge = Ui.Add(text, "gauge");
            gaugeFill = Ui.Add(gauge, "gauge-fill");
            queue = Ui.Add(text, "queue");
            cards = Ui.Add(top, "cards");
            tabs = Ui.Add(panel, "build-tabs");
            actions = Ui.Add(panel, "actions");
            hint = Ui.AddLabel(panel, "", "hint");
            game.Selection.Changed += () =>
            {
                dirty = true;
                category = 0;
            };
        }

        // ---- Layout ----

        void Rebuild()
        {
            dirty = false;
            hovered = null;
            hoveredButton = null;
            buttons.Clear();
            actions.Clear();
            tabs.Clear();
            Ui.Show(tabs, false);
            cards.Clear();
            queue.Clear();
            queueSignature = -1;

            IReadOnlyList<Unit> selected = game.Selection.Selected;
            Building building = game.Selection.SelectedBuilding;
            ResourceNode node = game.Selection.SelectedNode;
            Ui.Show(panel, selected.Count > 0 || building != null || node != null);
            Texture2D picture = null;
            if (selected.Count > 0)
            {
                picture = game.Assets.IconOf(selected[0].Type.Kind);
                ShowUnits(selected);
            }
            else if (building != null)
            {
                wasFinished = building.IsFinished;
                wasDemolishing = building.Demolishing;
                picture = game.Assets.IconOf(building.Type.Kind);
                ShowBuilding(building);
            }
            else if (node != null) Ui.SetText(title, node.Name);
            portrait.style.backgroundImage = picture;
            Ui.Show(portrait, picture != null);
            Ui.Show(actions, buttons.Count > 0);
            actions.EnableInClassList("actions-compact", buttons.Count > 5);
        }

        void ShowUnits(IReadOnlyList<Unit> selected)
        {
            var counts = new SortedDictionary<UnitKind, int>();
            foreach (Unit unit in selected)
            {
                counts.TryGetValue(unit.Type.Kind, out int count);
                counts[unit.Type.Kind] = count + 1;
            }
            UnitType first = selected[0].Type;
            title.text = selected.Count == 1 ? first.Name : counts.Count == 1 ? $"{selected.Count} {first.Plural}" : $"{selected.Count} Units";
            cardKinds.Clear();
            if (selected.Count > 1)
            {
                // One card per kind: a left click keeps only this kind, a right click takes one out, Shift + right click all of them
                foreach (KeyValuePair<UnitKind, int> entry in counts)
                {
                    UnitType type = UnitType.Get(entry.Key);
                    UnitKind kind = entry.Key;
                    VisualElement card = Ui.Add(cards, "card", true);
                    card.name = $"card-{kind}";
                    card.tooltip = "Click: only these · Right click: one less · Shift + right click: none of these";
                    Ui.Add(card, "card-icon").style.backgroundImage = game.Assets.IconOf(kind);
                    Ui.AddLabel(card, entry.Value.ToString(), "card-count");
                    Ui.AddLabel(card, entry.Value == 1 ? type.Name : type.Plural, "card-name");
                    card.RegisterCallback<ClickEvent>(_ => KeepOnly(kind));
                    cardKinds[card] = kind;
                }
            }
            if (counts.ContainsKey(UnitKind.Colonist))
            {
                Ui.Show(tabs, true);
                for (int i = 0; i < Categories.Length; i++)
                {
                    int index = i;
                    Button tab = Ui.AddButton(tabs, $"build-tab-{Categories[i].name}", "", "build-tab", () =>
                    {
                        category = index;
                        dirty = true;
                    });
                    Ui.Add(tab, "build-tab-icon").style.backgroundImage = game.Assets.IconOf(CategoryIcons[i]);
                    Ui.AddLabel(tab, Categories[i].name, "build-tab-name");
                    tab.tooltip = Categories[i].description;
                    tab.EnableInClassList("build-tab-on", i == category);
                }
                foreach ((BuildingKind kind, Key key) in Categories[category].entries)
                {
                    BuildingType choice = BuildingType.Get(kind);
                    AddAction($"build-{kind}", choice.Name, choice.Description, game.Assets.IconOf(kind), key, choice.Cost,
                        () => game.Placer.Begin(choice), null);
                    buttons[buttons.Count - 1].Blocked = () => game.Colony.WhyLocked(choice);
                }
                AddSelfDestruct();
                // Colonists defend themselves anyway, so no stances
                return;
            }
            if (selected.Count == 1 && first.Kind == UnitKind.MobileOutpost)
            {
                Unit outpost = selected[0];
                AddAction("deploy", "Unfold", "Turns into a Forward Base right here: power, supply and a drop-off point", null, Key.Y, default,
                    () => Orders.Issue(new Order { Kind = OrderKind.Deploy, Target = outpost.NetId }), null);
                buttons[buttons.Count - 1].Blocked = () => game.Buildings.WhyNotDeploy(outpost);
            }
            if (first.Seats > 0 && counts.Count == 1)
            {
                AddAction("unload", "Unload", "Everyone inside climbs out", null, Key.U, default, () =>
                {
                    foreach (Unit carrier in game.Selection.Selected) Orders.Issue(new Order { Kind = OrderKind.Unload, Target = carrier.NetId });
                }, () => AnyRiders(game.Selection.Selected));
            }
            foreach ((Stance stance, string name, string description, Key key) in Stances)
            {
                Stance choice = stance;
                AddAction($"stance-{stance}", name, description, null, key, default, () => SetStance(choice), null);
                buttons[buttons.Count - 1].Active = () => AllHold(choice);
            }
            if (selected.Count > 1)
            {
                foreach ((FormationShape shape, string name, string description, Key key) in Shapes)
                {
                    FormationShape choice = shape;
                    AddAction($"formation-{shape}", name, description, null, key, default, () => SetShape(choice), null);
                    buttons[buttons.Count - 1].Active = () => AllIn(choice);
                }
            }
            AddSelfDestruct();
        }

        static readonly (FormationShape shape, string name, string description, Key key)[] Shapes =
        {
            (FormationShape.Line, "Line", "A wide row, good for holding a front and for ranged units. Heavy units in front", Key.L),
            (FormationShape.Block, "Block", "A compact block for marching. Heavy units in front", Key.B),
            (FormationShape.Wedge, "Wedge", "An arrowhead that breaks through. Heavy units at the tip", Key.V),
        };

        readonly Dictionary<VisualElement, UnitKind> cardKinds = new Dictionary<VisualElement, UnitKind>();

        /// <summary>The group takes the shape at once, where it stands and facing the way it looks.</summary>
        void SetShape(FormationShape shape)
        {
            List<Unit> group = new List<Unit>();
            Vector3 middle = Vector3.zero, facing = Vector3.zero;
            foreach (Unit unit in game.Selection.Selected)
            {
                if (unit.Owner != game.Colony) continue;
                unit.Shape = shape;
                group.Add(unit);
                middle += unit.Position;
                facing += unit.transform.forward;
            }
            if (group.Count == 0) return;
            Orders.Issue(new Order { Kind = OrderKind.Shape, Units = Order.For(OrderKind.Shape, group).Units, A = (int)shape, Point = middle / group.Count, Facing = facing });
        }

        bool AllIn(FormationShape shape)
        {
            foreach (Unit unit in game.Selection.Selected) if (unit.Shape != shape) return false;
            return true;
        }

        void KeepOnly(UnitKind kind) => game.Selection.Select(game.Selection.Selected.Where(unit => unit.Type.Kind == kind).ToList());

        /// <summary>A right click on a card takes one unit of that kind out of the selection, with Shift all of them.</summary>
        void DropOnRightClick()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.wasPressedThisFrame || cardKinds.Count == 0 || cards.panel == null) return;
            Vector2 screen = mouse.position.ReadValue();
            VisualElement picked = cards.panel.Pick(RuntimePanelUtils.ScreenToPanel(cards.panel, new Vector2(screen.x, Screen.height - screen.y)));
            foreach (KeyValuePair<VisualElement, UnitKind> card in cardKinds)
            {
                if (picked == null || (picked != card.Key && !card.Key.Contains(picked))) continue;
                bool all = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
                DropFromSelection(card.Value, all);
                return;
            }
        }

        /// <summary>Takes the last selected unit of a kind out of the selection, or every one of that kind.</summary>
        public void DropFromSelection(UnitKind kind, bool all)
        {
            var kept = new List<Unit>(game.Selection.Selected);
            int index = kept.FindLastIndex(unit => unit.Type.Kind == kind);
            if (index < 0) return;
            if (all) kept.RemoveAll(unit => unit.Type.Kind == kind);
            else kept.RemoveAt(index);
            game.Selection.Select(kept);
        }

        /// <summary>Own units can be destroyed at once, for example to free room or a stuck unit.</summary>
        void AddSelfDestruct()
        {
            AddAction("self-destruct", "Destroy", "Destroys the selected units at once. Nothing comes back", null, Key.Delete, default, () =>
            {
                Orders.Issue(Order.For(OrderKind.Destroy, game.Selection.Selected));
                dirty = true;
            }, () => game.Selection.Selected.Count > 0 && game.Selection.Selected[0].Owner == game.Colony);
        }

        bool AnyRiders(IReadOnlyList<Unit> carriers)
        {
            foreach (Unit carrier in carriers)
            {
                if (Riding.Riders(game.Units, carrier) > 0) return true;
            }
            return false;
        }

        void SetStance(Stance stance)
        {
            // Shown at once, decided by the host
            foreach (Unit unit in game.Selection.Selected) if (unit.Fighter != null && unit.Owner == game.Colony) unit.Fighter.Stance = stance;
            Orders.Issue(new Order { Kind = OrderKind.Stance, Units = Order.For(OrderKind.Stance, game.Selection.Selected).Units, A = (int)stance });
        }

        bool AllHold(Stance stance)
        {
            foreach (Unit unit in game.Selection.Selected)
            {
                if (unit.Fighter != null && unit.Fighter.Stance != stance) return false;
            }
            return true;
        }

        void ShowBuilding(Building building)
        {
            title.text = building.Type.Name;
            if (building.CanTrain)
            {
                foreach (UnitKind kind in building.Type.Trains)
                {
                    UnitType type = UnitType.Get(kind);
                    // The other faction's speciality does not show at all
                    if (type.Faction.HasValue && type.Faction.Value != building.Colony.Faction) continue;
                    UnitKind choice = kind;
                    AddAction($"train-{kind}", type.Name, type.Description, game.Assets.IconOf(kind), TrainKeys[kind], type.Cost,
                        () => Orders.Issue(new Order { Kind = OrderKind.Train, Target = building.NetId, A = (int)choice }), () => building.Queue.Count < Building.MaxQueue);
                    buttons[buttons.Count - 1].Blocked = () => building.Colony.WhyLocked(type) ?? building.WhyNotTrainSpeciality(type);
                }
            }
            AddSpecialActions(building);
            // Without the Command Center the game would be lost, so it stays
            if (building.Type.Kind == BuildingKind.CommandCenter) return;
            if (building.Demolishing)
            {
                AddAction("remove", "Keep", "Stops the demolition. Colonists rebuild what is missing", null, Key.Delete, default, () => Orders.Issue(new Order { Kind = OrderKind.StopDemolition, Target = building.NetId }), null);
            }
            else if (building.WasFinished)
            {
                AddAction("remove", "Demolish", "Colonists take it apart and bring back half its cost", null, Key.Delete, default, () => Orders.Issue(new Order { Kind = OrderKind.Demolish, Target = building.NetId }), null);
            }
            else
            {
                AddAction("remove", "Cancel", "Stops construction and refunds the full cost", null, Key.Delete, default, () =>
                {
                    game.Selection.Clear();
                    Orders.Issue(new Order { Kind = OrderKind.Remove, Target = building.NetId });
                }, null);
            }
        }

        void AddSpecialActions(Building building)
        {
            if (!building.IsFinished) return;
            switch (building.Type.Kind)
            {
                case BuildingKind.CommandCenter:
                    AddAction("open-research", "Research", "Opens the research tree", null, Key.F2, default, game.Hud.ToggleResearch, null);
                    break;
                case BuildingKind.SupplyPad:
                    SupplyPadTrade pad = building.GetComponent<SupplyPadTrade>();
                    bool better = building.Colony.Research.BetterTrade;
                    foreach ((ResourceKind give, ResourceKind get, Key key) in Trades)
                    {
                        int amount = SupplyPadTrade.Yield(give, get, better);
                        AddAction($"trade-{give}-{get}", $"{give} → {get}", $"Sends {SupplyPadTrade.Lot} {give} away; a capsule brings {amount} {get} after about 20 seconds", null, key,
                            SupplyPadTrade.Price(give), () => Orders.Issue(new Order { Kind = OrderKind.Trade, Target = building.NetId, A = (int)give, B = (int)get }),
                            () => pad.WhyNot(give) == null);
                    }
                    break;
                case BuildingKind.ForwardBase:
                    AddAction("pack-up", "Pack up", "Folds up into a Mobile Outpost that can drive on", null, Key.Y, default, () =>
                    {
                        game.Selection.Clear();
                        Orders.Issue(new Order { Kind = OrderKind.PackUp, Target = building.NetId });
                    }, null);
                    break;
            }
            if (building.Type.Seats > 0)
            {
                AddAction("unload", "Unload", "Everyone inside comes out", null, Key.U, default, () => Orders.Issue(new Order { Kind = OrderKind.Unload, Target = building.NetId }),
                    () => Riding.Riders(game.Units, building) > 0);
            }
        }

        void AddAction(string id, string name, string description, Texture2D picture, Key key, Cost cost, System.Action run, System.Func<bool> available)
        {
            Button button = Ui.AddButton(actions, id, "", "action", run);
            if (picture != null) Ui.Add(button, "action-icon").style.backgroundImage = picture;
            else if (id.StartsWith("trade-")) Ui.AddLabel(button, "⇄", "action-cross");
            else if (id.StartsWith("stance-")) Ui.AddLabel(button, id == "stance-Aggressive" ? "»" : id == "stance-Defensive" ? "◆" : "■", "action-cross");
            else if (id.StartsWith("formation-")) Ui.AddLabel(button, id == "formation-Line" ? "▬" : id == "formation-Block" ? "▦" : "▲", "action-cross");
            else Ui.AddLabel(button, "×", "action-cross");
            Ui.AddLabel(button, name, "action-name");
            Ui.AddLabel(button, key == Key.Delete ? "Del" : key.ToString(), "action-key");
            var action = new ActionButton { Button = button, Key = key, Cost = cost, Run = run, Available = available, Description = description };
            VisualElement price = Ui.Add(button, "price");
            for (int i = 0; i < Cost.Kinds; i++)
            {
                var kind = (ResourceKind)i;
                if (cost[kind] == 0) continue;
                price.Add(new Glyph(Glyph.Of(kind)));
                Ui.AddLabel(price, cost[kind].ToString(), "price-text");
            }
            button.RegisterCallback<PointerEnterEvent>(_ =>
            {
                hovered = description;
                hoveredButton = action;
            });
            button.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                hovered = null;
                hoveredButton = null;
            });
            buttons.Add(action);
        }

        // ---- Tick ----

        public void TickKeys(Keyboard keyboard)
        {
            if (keyboard == null || keyboard.ctrlKey.isPressed) return;
            foreach (ActionButton action in buttons)
            {
                // F2 opens the research tree everywhere, not only here
                if (action.Key == Key.F2 || !keyboard[action.Key].wasPressedThisFrame) continue;
                // A locked entry explains itself instead of doing nothing
                string blocked = action.Blocked?.Invoke();
                if (blocked != null) game.Colony.Notify(blocked, AlertKind.Warning, null, 1f);
                else action.Run();
                return;
            }
        }

        public void Tick()
        {
            DropOnRightClick();
            Building building = game.Selection.SelectedBuilding;
            // Demolished buildings disappear from the selection
            if (!ReferenceEquals(building, null) && building == null)
            {
                game.Selection.Clear();
                building = null;
            }
            if (dirty || (building != null && (building.IsFinished != wasFinished || building.Demolishing != wasDemolishing))) Rebuild();

            IReadOnlyList<Unit> selected = game.Selection.Selected;
            float share = -1f;
            if (selected.Count > 0) Ui.SetText(info, Describe(selected, ref share));
            else if (building != null) Ui.SetText(info, Describe(building, ref share));
            else if (game.Selection.SelectedNode != null)
            {
                ResourceNode node = game.Selection.SelectedNode;
                share = node.Fullness;
                Ui.SetText(info, node.Exhausted ? "Depleted" : $"{node.Amount} of {node.Capacity} units left");
            }
            Ui.Show(gauge, share >= 0f);
            if (share >= 0f) gaugeFill.style.width = Length.Percent(Mathf.Round(share * 200f) * 0.5f);
            if (building != null) RefreshQueue(building);

            foreach (ActionButton action in buttons)
            {
                bool locked = action.Blocked?.Invoke() != null;
                bool usable = !locked && game.Colony.CanAfford(action.Cost) && (action.Available == null || action.Available());
                action.Button.EnableInClassList("action-off", !usable);
                action.Button.EnableInClassList("action-locked", locked);
                if (action.Active != null) action.Button.EnableInClassList("action-on", action.Active());
            }
            RefreshHint();
        }

        string Describe(IReadOnlyList<Unit> selected, ref float share)
        {
            if (selected.Count == 1)
            {
                Unit unit = selected[0];
                share = (float)unit.Health / unit.Type.MaxHealth;
                string activity = unit.Worker != null ? unit.Worker.Activity : unit.Type.Description;
                string seats = unit.Type.Seats > 0 ? $"\n{Riding.Riders(game.Units, unit)} / {unit.Type.Seats} seats taken" : "";
                string load = unit.Worker != null && unit.Worker.CanGather
                    ? unit.Worker.Carrying ? $"\nCarrying {unit.Worker.Load} {unit.Worker.LoadKind}" : "\nCarrying nothing" : "";
                return $"{activity}{load}\nHealth {unit.Health} / {unit.Type.MaxHealth}{seats}";
            }
            int idle = 0;
            var carried = new int[Cost.Kinds];
            foreach (Unit unit in selected)
            {
                if (unit.Worker == null) continue;
                idle += unit.Worker.IsIdle ? 1 : 0;
                if (unit.Worker.Carrying) carried[(int)unit.Worker.LoadKind] += unit.Worker.Load;
            }
            var text = new System.Text.StringBuilder(idle > 0 ? $"{idle} waiting for work" : selected[0].Type.Description);
            string loads = "";
            for (int i = 0; i < Cost.Kinds; i++) if (carried[i] > 0) loads += (loads.Length > 0 ? ", " : "") + $"{carried[i]} {(ResourceKind)i}";
            if (loads.Length > 0) text.Append($"\nCarrying {loads}");
            return text.ToString();
        }

        string Describe(Building building, ref float share)
        {
            BuildingType type = building.Type;
            if (!building.IsFinished)
            {
                share = building.Progress;
                string crew = building.BuilderCount == 0 ? "waiting for a Colonist" : building.BuilderCount == 1 ? "1 colonist at work" : $"{building.BuilderCount} colonists at work";
                if (building.Demolishing) return $"Demolishing, {building.Progress * 100f:0} % left\n{crew}";
                return $"Under construction {building.Progress * 100f:0} %, {crew}";
            }
            var text = new StringBuilder();
            if (type.Power > 0f) text.Append($"Generates {type.Power:0} power");
            if (type.PowerUse > 0f)
            {
                text.Append($"Uses {type.PowerUse:0} power");
                if (building.Net == null) text.Append(", not connected");
                else if (building.Efficiency < 0.999f) text.Append($", running at {building.Efficiency * 100f:0} %");
            }
            if (type.Storage > 0f)
            {
                share = building.Charge / building.Storage;
                text.Append($"Charge {building.Charge:0} / {building.Storage:0}");
            }
            switch (type.Kind)
            {
                case BuildingKind.CommandCenter:
                    ResearchKind? work = building.Colony.Research.WorkOf(building);
                    if (work.HasValue)
                    {
                        share = building.Colony.Research.Progress(work.Value);
                        text.Append($"\nResearching {ResearchType.Get(work.Value).NameFor(building.Colony.Faction)}");
                    }
                    else text.Append("\nIdle. Press F2 to choose research");
                    break;
                case BuildingKind.AutoDrill:
                    AutoDrillWork drill = building.GetComponent<AutoDrillWork>();
                    if (drill != null && drill.Node != null && !drill.Node.Exhausted)
                    {
                        share = drill.Cycle;
                        text.Append($"\nDrilling {drill.Node.Kind}, {drill.Node.Amount} left; then the next deposit within {BuildingManager.DrillRange:0} m");
                        game.Markers.Show(drill.Node.Position, Vector3.up, ResourceNode.Radius);
                    }
                    else text.Append("\nNo deposit left in reach");
                    break;
                case BuildingKind.SupplyPad:
                    SupplyPadTrade pad = building.GetComponent<SupplyPadTrade>();
                    if (pad != null && pad.Ordered.HasValue)
                    {
                        share = pad.Flight;
                        text.Append($"\n{pad.Ordered.Value} capsule on its way");
                    }
                    break;
            }
            if (type.Seats > 0) text.Append($"\n{Riding.Riders(game.Units, building)} / {type.Seats} inside");
            if (type.Kind == BuildingKind.PowerPylon) text.Append(building.Net != null && building.Net.Satisfaction < 0.999f ? "Grid overloaded" : "Grid stable");
            if (type.UnitSlots > 0) text.Append($"\nRoom for {type.UnitSlots} units");
            if (type.Oxygen > 0) text.Append($"\nOxygen for {type.Oxygen} people");
            text.Append($"\nHealth {building.Health:0} / {building.MaxHealth:0}");
            if (building.CanTrain && building.Queue.Count > 0)
            {
                share = building.TrainingProgress;
                string waiting = building.TrainingProgress >= 1f ? building.Waiting : null;
                text.Append($"\n{waiting ?? "Training " + UnitType.Get(building.Queue[0]).Name}");
            }
            return text.ToString();
        }

        void RefreshQueue(Building building)
        {
            int signature = building.Queue.Count;
            foreach (UnitKind kind in building.Queue) signature = signature * 7 + (int)kind + 1;
            if (signature == queueSignature) return;
            queueSignature = signature;
            queue.Clear();
            for (int i = 0; i < building.Queue.Count; i++)
            {
                int index = i;
                Button button = Ui.AddButton(queue, $"queue-{i}", "", "queue-item", () => Orders.Issue(new Order { Kind = OrderKind.CancelTraining, Target = building.NetId, A = index }));
                button.style.backgroundImage = game.Assets.IconOf(building.Queue[i]);
                button.RegisterCallback<PointerEnterEvent>(_ => hovered = "Click to cancel, full refund");
                button.RegisterCallback<PointerLeaveEvent>(_ => hovered = null);
            }
        }

        void RefreshHint()
        {
            string text = hovered;
            bool problem = false;
            if (game.Placer.IsActive)
            {
                problem = game.Placer.Problem != null;
                text = game.Placer.Problem ?? game.Placer.Hint ?? $"Place the {game.Placer.Type.Name}. Drag, mouse wheel or R rotates, Shift places several, right click cancels";
            }
            else if (hoveredButton?.Blocked?.Invoke() is string blocked)
            {
                problem = true;
                text = $"{hoveredButton.Description}. {blocked}";
            }
            else if (text == null && game.Selection.SelectedBuilding != null && game.Selection.SelectedBuilding.CanTrain)
            {
                text = "Right click on the map sets the rally point";
            }
            // The line keeps its room even when empty, so the buttons above never jump (and lose the hover)
            hint.style.visibility = text != null ? Visibility.Visible : Visibility.Hidden;
            Ui.SetText(hint, text ?? "");
            hint.EnableInClassList("hint-problem", problem);
        }
    }
}
