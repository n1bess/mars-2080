using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>Translates right clicks and keys into orders for the selected units.</summary>
    public sealed class CommandController
    {
        readonly MapData map;
        readonly RtsCamera camera;
        readonly SelectionController selection;
        readonly BuildingManager buildings;
        readonly MoveMarkers markers;

        public CommandController(MapData mapData, RtsCamera rtsCamera, SelectionController selectionController, BuildingManager manager, MoveMarkers moveMarkers)
        {
            map = mapData;
            camera = rtsCamera;
            selection = selectionController;
            buildings = manager;
            markers = moveMarkers;
        }

        public void Tick(bool pointerOverUi)
        {
            Keyboard keyboard = ChatPanel.Typing ? null : Keyboard.current;
            if (keyboard != null && keyboard.xKey.wasPressedThisFrame)
            {
                foreach (Unit unit in selection.Selected) unit.Stop();
            }
            if (keyboard != null && keyboard.fKey.wasPressedThisFrame && !keyboard.ctrlKey.isPressed) BeginAim();

            Mouse mouse = Mouse.current;
            if (mouse == null || pointerOverUi || !mouse.rightButton.wasPressedThisFrame) return;
            Ray ray = camera.View.ScreenPointToRay(mouse.position.ReadValue());
            bool append = keyboard != null && keyboard.shiftKey.isPressed;
            Unit enemy = selection.EnemyAt(mouse.position.ReadValue());
            if (enemy != null)
            {
                Attack(enemy);
                return;
            }
            Unit carrier = selection.CarrierAt(mouse.position.ReadValue());
            if (carrier != null && HasPeople())
            {
                Board(carrier, append);
                return;
            }
            buildings.Pick(ray, out Building building, out ResourceNode node);

            if (building != null && Diplomacy.HostileToPlayer(building.Colony)) Attack(building);
            // An ally's building is no place to work or shelter: the units just go there
            else if (building != null && !building.Colony.IsPlayer && map.Raycast(ray, out Vector3 near)) CommandTo(near, append);
            else if (building != null) CommandAt(building, append);
            else if (node != null) CommandAt(node, append);
            else if (map.Raycast(ray, out Vector3 target)) CommandTo(target, append);
        }

        /// <summary>Move order to a place, also from the minimap.</summary>
        public void CommandTo(Vector3 target, bool append)
        {
            target = map.OnGround(MapData.ClampToPlayArea(target, 4f));
            if (selection.Selected.Count > 0) Orders.Issue(new Order { Kind = OrderKind.Move, Units = Ids(), Point = target, Append = append });
            else if (!SetRally(target, null)) return;
            markers.Show(target, map.NormalAt(target.x, target.z));
            Sound.Radio();
        }

        // ---- Combat ----

        /// <summary>After F, waits for the click that sets where the attack-move goes.</summary>
        public bool Aiming { get; private set; }

        bool HasFighters()
        {
            foreach (Unit unit in selection.Selected)
            {
                if (unit.Fighter != null) return true;
            }
            return false;
        }

        public void BeginAim() => Aiming = HasFighters();

        public void CancelAim() => Aiming = false;

        public void TickAim(bool pointerOverUi)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !HasFighters())
            {
                Aiming = false;
                return;
            }
            if (mouse.rightButton.wasPressedThisFrame)
            {
                Aiming = false;
                return;
            }
            if (pointerOverUi || !mouse.leftButton.wasPressedThisFrame) return;
            Aiming = false;
            if (map.Raycast(camera.View.ScreenPointToRay(mouse.position.ReadValue()), out Vector3 target)) AttackMove(target);
        }

        /// <summary>Everyone fires at any enemy on the way and roughly keeps formation.</summary>
        public void AttackMove(Vector3 target)
        {
            target = map.OnGround(MapData.ClampToPlayArea(target, 4f));
            Orders.Issue(new Order { Kind = OrderKind.AttackMove, Units = Ids(), Point = target });
            markers.Show(target, map.NormalAt(target.x, target.z));
            Sound.Radio();
        }

        public void Attack(ITarget target)
        {
            Orders.Issue(new Order { Kind = OrderKind.Attack, Units = Ids(), Target = IdOf(target) });
            if (selection.Selected.Count > 0) markers.Show(target.Position, Vector3.up, 1.6f);
            Sound.Radio();
        }

        bool HasPeople()
        {
            foreach (Unit unit in selection.Selected)
            {
                if (unit.Type.IsPerson) return true;
            }
            return false;
        }

        /// <summary>People get into a Transport Rover or Shelter; everyone else moves next to it.</summary>
        void Board(ITarget carrier, bool append)
        {
            Orders.Issue(new Order { Kind = OrderKind.Board, Units = Ids(), Target = IdOf(carrier), Append = append });
            markers.Show(carrier.Position, Vector3.up, 1.6f);
            Sound.Radio();
        }

        void CommandAt(ResourceNode node, bool append)
        {
            if (selection.Selected.Count > 0)
            {
                Orders.Issue(new Order { Kind = OrderKind.Gather, Units = Ids(), Node = buildings.IndexOf(node), Append = append });
            }
            if (selection.Selected.Count == 0 && !SetRally(node.Position, node)) return;
            markers.Show(node.Position, Vector3.up, ResourceNode.Radius);
            Sound.Radio();
        }

        void CommandAt(Building building, bool append)
        {
            if (building.IsFinished && building.Type.Garrison > 0 && HasPeople() && !HasBuilders(building))
            {
                Board(building, append);
                return;
            }
            Orders.Issue(new Order { Kind = OrderKind.Work, Units = Ids(), Target = building.NetId, Append = append });
            if (selection.Selected.Count > 0) markers.Show(building.Position, Vector3.up, building.Type.OuterRadius);
            Sound.Radio();
        }

        bool HasBuilders(Building building)
        {
            foreach (Unit unit in selection.Selected)
            {
                if (unit.Worker != null && unit.Worker.Carrying && building.Type.DropOff) return true;
            }
            return false;
        }

        bool SetRally(Vector3 target, ResourceNode node)
        {
            Building selected = selection.SelectedBuilding;
            if (selected == null || !selected.CanTrain) return false;
            Orders.Issue(new Order { Kind = OrderKind.Rally, Target = selected.NetId, Point = target, Node = node != null ? buildings.IndexOf(node) : -1 });
            return true;
        }

        int[] Ids() => Order.For(OrderKind.Move, selection.Selected).Units;

        static int IdOf(ITarget target) => target is Unit unit ? unit.NetId : target is Building building ? building.NetId : -1;
    }
}
