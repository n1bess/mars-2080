using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MarsGame
{
    public enum OrderKind : byte
    {
        Move, AttackMove, Attack, Board, Gather, Work, Rally, Place, Train, CancelTraining, Research, CancelResearch,
        Stance, Shape, Demolish, StopDemolition, Remove, Deploy, PackUp, Unload, Trade, Destroy,

        /// <summary>A = the other colony, B = the step (DiplomacyStep).</summary>
        Diplomacy,

        /// <summary>The colony gives up (stage 11).</summary>
        Surrender
    }

    public enum DiplomacyStep { Offer, Accept, Decline, End }

    /// <summary>
    /// One command of a player: what, with which units, where. Offline and on the host it runs at once;
    /// the guest sends it to the host, which runs it for the guest's colony. Moves also run on the guest right away,
    /// so the controls feel immediate; the host's state corrects them a moment later.
    /// </summary>
    public sealed class Order
    {
        public OrderKind Kind;
        public int[] Units = System.Array.Empty<int>();
        public Vector3 Point;
        public Vector3 Facing;
        public bool Append;
        public int Target = -1;   // unit or building id
        public int Node = -1;     // deposit index
        public int A, B;          // kinds, indices
        public float Yaw;

        public static Order For(OrderKind kind, IEnumerable<Unit> units = null)
        {
            var ids = new List<int>();
            if (units != null) foreach (Unit unit in units) if (unit != null && unit.Alive) ids.Add(unit.NetId);
            return new Order { Kind = kind, Units = ids.ToArray() };
        }

        public void Write(BinaryWriter writer)
        {
            writer.Write((byte)Kind);
            writer.Write(Units.Length);
            foreach (int id in Units) writer.Write(id);
            writer.Write(Point.x); writer.Write(Point.y); writer.Write(Point.z);
            writer.Write(Facing.x); writer.Write(Facing.z);
            writer.Write(Append);
            writer.Write(Target);
            writer.Write(Node);
            writer.Write(A);
            writer.Write(B);
            writer.Write(Yaw);
        }

        public static Order Read(BinaryReader reader)
        {
            var order = new Order { Kind = (OrderKind)reader.ReadByte() };
            order.Units = new int[NetSession.ReadCount(reader, 4)];
            for (int i = 0; i < order.Units.Length; i++) order.Units[i] = reader.ReadInt32();
            order.Point = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            order.Facing = new Vector3(reader.ReadSingle(), 0f, reader.ReadSingle());
            order.Append = reader.ReadBoolean();
            order.Target = reader.ReadInt32();
            order.Node = reader.ReadInt32();
            order.A = reader.ReadInt32();
            order.B = reader.ReadInt32();
            order.Yaw = reader.ReadSingle();
            return order;
        }
    }

    public static class Orders
    {
        static GameBootstrap game;

        public static void Bind(GameBootstrap owner) => game = owner;

        /// <summary>Gives the order for the local player: runs it here, or sends it to the host.</summary>
        public static void Issue(Order order)
        {
            if (game == null) return;
            if (!NetSession.IsGuest)
            {
                Execute(order, game.Colony);
                return;
            }
            NetSession.Current?.Send(NetMessage.Order, order.Write);
            // Movement shows at once; everything that changes stock or creates things waits for the host
            if (order.Kind is OrderKind.Move or OrderKind.AttackMove or OrderKind.Attack or OrderKind.Gather or OrderKind.Work or OrderKind.Board)
            {
                NetSession.Applying = true;
                try { Execute(order, game.Colony); }
                finally { NetSession.Applying = false; }
            }
        }

        /// <summary>Runs an order for a colony; units and buildings of other colonies are ignored.</summary>
        public static void Execute(Order order, Colony actor)
        {
            var units = new List<Unit>();
            foreach (int id in order.Units)
            {
                Unit unit = NetIds.Unit(id);
                if (unit != null && unit.Alive && unit.Owner == actor) units.Add(unit);
            }
            Building building = NetIds.Building(order.Target);
            Unit targetUnit = NetIds.Unit(order.Target);
            ResourceNode node = order.Node >= 0 && order.Node < game.Buildings.Nodes.Count ? game.Buildings.Nodes[order.Node] : null;
            Building own = building != null && building.Colony == actor ? building : null;

            switch (order.Kind)
            {
                case OrderKind.Move:
                    if (units.Count > 0) Formation.Move(units, order.Point, order.Append, order.Facing.sqrMagnitude > 0.01f ? order.Facing : (Vector3?)null);
                    break;
                case OrderKind.AttackMove:
                    AttackMove(units, order.Point);
                    break;
                case OrderKind.Attack:
                    ITarget target = (ITarget)targetUnit ?? building;
                    // Allies are never attacked, not even on order
                    if (target != null && Diplomacy.Hostile(target.Owner, actor)) Attack(units, target);
                    break;
                case OrderKind.Board:
                    ITarget carrier = (ITarget)targetUnit ?? building;
                    if (carrier != null) Board(units, carrier, order.Append);
                    break;
                case OrderKind.Gather:
                    if (node != null) Gather(units, node, order.Append);
                    break;
                case OrderKind.Work:
                    if (own != null) Work(units, own, order.Append);
                    break;
                case OrderKind.Rally:
                    if (own != null && own.CanTrain) own.SetRally(order.Point, node);
                    break;
                case OrderKind.Place:
                    Place(units, actor, (BuildingKind)order.A, order.Point, order.Yaw, order.Append);
                    break;
                case OrderKind.Train:
                    own?.Enqueue((UnitKind)order.A);
                    break;
                case OrderKind.CancelTraining:
                    own?.CancelTraining(order.A);
                    break;
                case OrderKind.Research:
                    actor.Research.Order((ResearchKind)order.A);
                    break;
                case OrderKind.CancelResearch:
                    actor.Research.Cancel((ResearchKind)order.A);
                    break;
                case OrderKind.Stance:
                    foreach (Unit unit in units) if (unit.Fighter != null) unit.Fighter.Stance = (Stance)order.A;
                    break;
                case OrderKind.Shape:
                    foreach (Unit unit in units) unit.Shape = (FormationShape)order.A;
                    if (units.Count > 0) Formation.Move(units, order.Point, false, order.Facing);
                    break;
                case OrderKind.Demolish:
                    if (own != null) game.Buildings.Demolish(own);
                    break;
                case OrderKind.StopDemolition:
                    own?.StopDemolition();
                    break;
                case OrderKind.Remove:
                    if (own != null) game.Buildings.Remove(own);
                    break;
                case OrderKind.Deploy:
                    if (targetUnit != null && targetUnit.Owner == actor && game.Buildings.WhyNotDeploy(targetUnit) == null) game.Buildings.Deploy(targetUnit);
                    break;
                case OrderKind.PackUp:
                    if (own != null) game.Buildings.PackUp(own);
                    break;
                case OrderKind.Unload:
                    if (targetUnit != null && targetUnit.Owner == actor) Riding.Unload(game.Units, targetUnit);
                    else if (own != null) Riding.Unload(game.Units, own);
                    break;
                case OrderKind.Trade:
                    if (own != null) own.GetComponent<SupplyPadTrade>()?.Order((ResourceKind)order.A, (ResourceKind)order.B);
                    break;
                case OrderKind.Destroy:
                    foreach (Unit unit in units) unit.Hit(unit.MaxHealth * 100f, null, unit.Position);
                    break;
                case OrderKind.Diplomacy:
                    if (order.A < 0 || order.A >= game.Colonies.Count || actor.Defeated) break;
                    Colony other = game.Colonies[order.A];
                    switch ((DiplomacyStep)order.B)
                    {
                        case DiplomacyStep.Offer: MarsGame.Diplomacy.Offer(actor, other); break;
                        case DiplomacyStep.Accept: MarsGame.Diplomacy.Accept(actor, other); break;
                        case DiplomacyStep.Decline: MarsGame.Diplomacy.Decline(actor, other); break;
                        case DiplomacyStep.End: MarsGame.Diplomacy.End(actor, other); break;
                    }
                    break;
                case OrderKind.Surrender:
                    game.Match.Surrender(actor);
                    break;
            }
        }

        // ---- The commands themselves ----

        /// <summary>Everyone fires at any enemy on the way and roughly keeps formation.</summary>
        static void AttackMove(List<Unit> units, Vector3 target)
        {
            if (units.Count == 0) return;
            Vector3 middle = Vector3.zero;
            foreach (Unit unit in units) middle += unit.Position;
            middle /= units.Count;
            var others = new List<Unit>();
            foreach (Unit unit in units)
            {
                if (unit.Fighter == null)
                {
                    others.Add(unit);
                    continue;
                }
                Vector3 offset = Vector3.ClampMagnitude(unit.Position - middle, 6f);
                offset.y = 0f;
                unit.Fighter.AttackMove(target + offset);
            }
            if (others.Count > 0) Formation.Move(others, target, false);
        }

        static void Attack(List<Unit> units, ITarget target)
        {
            var others = new List<Unit>();
            foreach (Unit unit in units)
            {
                if (unit.Fighter != null) unit.Fighter.Attack(target);
                else others.Add(unit);
            }
            if (others.Count > 0) Formation.Move(others, target.Position, false);
        }

        /// <summary>People get into a Transport Rover or Shelter; everyone else moves next to it.</summary>
        static void Board(List<Unit> units, ITarget carrier, bool append)
        {
            var others = new List<Unit>();
            foreach (Unit unit in units)
            {
                if (Riding.CanCarry(carrier, unit)) unit.Board(carrier);
                else others.Add(unit);
            }
            if (others.Count > 0) Formation.Move(others, carrier.Position, append);
        }

        static void Gather(List<Unit> units, ResourceNode node, bool append)
        {
            var others = new List<Unit>();
            foreach (Unit unit in units)
            {
                if (unit.Worker != null && unit.Worker.CanGather) unit.Worker.Gather(node);
                else others.Add(unit);
            }
            if (others.Count > 0) Formation.Move(others, node.Position, append);
        }

        /// <summary>Builders help with a site, carriers deliver, the rest stands next to it.</summary>
        static void Work(List<Unit> units, Building building, bool append)
        {
            var others = new List<Unit>();
            foreach (Unit unit in units)
            {
                Worker worker = unit.Worker;
                if (worker != null && !building.IsFinished && worker.CanBuild) worker.Build(building, append);
                else if (worker != null && building.IsFinished && building.Type.DropOff && worker.Carrying) worker.DeliverTo(building);
                else others.Add(unit);
            }
            if (others.Count > 0) Formation.Move(others, building.OutsidePoint(others[0].Position, 3f), append);
        }

        static void Place(List<Unit> builders, Colony actor, BuildingKind kind, Vector3 point, float yaw, bool keepGoing)
        {
            BuildingType type = BuildingType.Get(kind);
            if (type == null || actor.WhyLocked(type) != null || !game.Buildings.CanPlace(type, point, yaw, out _, actor)) return;
            Building site = game.Buildings.Order(type, point, yaw, actor);
            if (site == null) return;
            foreach (Unit unit in builders) if (unit.Worker != null) unit.Worker.Build(site, keepGoing);
        }
    }
}
