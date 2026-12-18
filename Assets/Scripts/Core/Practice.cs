using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// The practice map, started from the setup screen: no opponent, no weather, no victory conditions. A panel
    /// leads step by step through mining, power by day and night, room and air, the army and research; each step ticks itself off.
    /// </summary>
    public sealed class Practice : MonoBehaviour
    {
        public const int Seed = 2080;

        sealed class Step
        {
            public string Text;
            public Func<bool> Done;
            public Action Begin;
        }

        GameBootstrap game;
        VisualElement panel;
        Label counter, text;
        readonly List<Step> steps = new List<Step>();
        readonly List<Unit> patrol = new List<Unit>();
        int current = -1;
        int startIce, mark;
        float check;

        /// <summary>Tests: the step the player is on, counted from 0.</summary>
        public int Current => current;
        public int StepCount => steps.Count;

        public void Initialize(GameBootstrap owner, VisualElement root)
        {
            game = owner;
            game.Colony.Add(ResourceKind.Iron, 1300);
            game.Colony.Add(ResourceKind.Silicon, 400);
            game.Colony.Add(ResourceKind.Ice, 300);
            startIce = game.Colony.Stock(ResourceKind.Ice);

            panel = Ui.Add(root, "practice", true);
            Ui.AddLabel(panel, "Practice", "practice-title");
            counter = Ui.AddLabel(panel, "", "practice-counter");
            text = Ui.AddLabel(panel, "", "practice-text");

            // Getting around and mining
            Add("Select your colonists: hold the left mouse button and drag a box around them. Move the view with W A S D or the screen edge, zoom with the mouse wheel.",
                () => Selected(UnitKind.Colonist));
            Add("Mine ice: with the colonists selected, right click the pale blue ice field nearby. They carry it to the Command Center. "
                + "Ice becomes oxygen and water. Idle colonists next to a deposit start mining on their own.",
                () => game.Colony.Stock(ResourceKind.Ice) >= startIce + 20);
            Add("Mine iron: select two or three colonists and right click the rust-brown iron field. Iron pays for almost every building and unit.",
                () => game.Colony.Stock(ResourceKind.Iron) >= mark + 20, () => mark = game.Colony.Stock(ResourceKind.Iron));

            // Power
            Add("Power: the bar at the top shows supply and use. Every building except walls, gates and the Sensor Mast needs power, "
                + "and only works inside the blue power range. Build a Power Pylon (Energy tab, P) at the edge of the range to reach further.",
                () => Finished(BuildingKind.PowerPylon) >= 1);
            Add("Build one more Solar Array (Energy tab, O) inside the power range. Solar Arrays only make power while the sun is up.",
                () => Finished(BuildingKind.SolarArray) >= 3);
            Add("At night the Solar Arrays make nothing. Build a Battery Bank (Energy tab, B): it stores spare power by day and gives it back at night.",
                () => Finished(BuildingKind.BatteryBank) >= 1);
            Add("Night falls (the clock top right counts down to sunset). Select the Battery Bank and watch its charge carry the colony. "
                + "If use is higher than supply, buildings slow down: then add batteries, a Reactor or a Geothermal Plant.",
                () => DayCycle.IsNight && SelectedBuilding(BuildingKind.BatteryBank), () => DayCycle.SetForTest(DayCycle.SunsetAt - 6f));

            // Room and air
            Add("Room: the Units counter at the top shows used and available places. The Command Center houses 12 people, every Habitat 8 more. "
                + "Drones and the Security Mech need no place. Build a Habitat (Infrastructure tab, H).",
                () => Finished(BuildingKind.Habitat) >= 1);
            Add("Air: people need oxygen, machines do not. The Oxygen bar shows how many people the air carries; the Command Center supplies 14. "
                + "Build an Electrolyzer (Infrastructure tab, L): air for 16 more, but it burns ice all the time, so keep mining.",
                () => Finished(BuildingKind.Electrolyzer) >= 1);

            // Army
            Add("Build Barracks (Military tab, I). They train the infantry.",
                () => Finished(BuildingKind.Barracks) >= 1);
            Add("Select the Barracks and train three Riflemen (R). New units gather in front of the door.",
                () => Count(UnitKind.Rifleman) >= 3);
            Add("An enemy patrol has landed (see the note on the left; a click jumps there). Select your Riflemen and right click an enemy to attack.",
                () => patrol.Count > 0 && patrol.TrueForAll(unit => unit == null || !unit.Alive), SpawnPatrol);

            // Research
            Add("Research: open the tree with F2 or the button at the top and order Drill Bits. The Command Center researches one entry at a time.",
                () => game.Colony.Research.StateOf(ResearchKind.DrillBits) != ResearchState.Available);
            Add("Well done! You know the basics. Press Esc and start a real match with New Map.",
                () => false);
            Next();
        }

        void Add(string line, Func<bool> done, Action begin = null) => steps.Add(new Step { Text = line, Done = done, Begin = begin });

        void Next()
        {
            current++;
            if (current >= steps.Count) return;
            steps[current].Begin?.Invoke();
            Ui.SetText(counter, current < steps.Count - 1 ? $"Step {current + 1} of {steps.Count - 1}" : "Finished");
            Ui.SetText(text, steps[current].Text);
            if (current > 0) game.Colony.Say(current < steps.Count - 1 ? "Practice: next step" : "Practice complete", AlertKind.Info, null, 0.5f);
        }

        void Update()
        {
            if (current >= steps.Count || game.Paused) return;
            check -= Time.unscaledDeltaTime;
            if (check > 0f) return;
            check = 0.4f;
            if (steps[current].Done()) Next();
        }

        bool Selected(UnitKind kind)
        {
            foreach (Unit unit in game.Selection.Selected) if (unit.Type.Kind == kind) return true;
            return false;
        }

        bool SelectedBuilding(BuildingKind kind) => game.Selection.SelectedBuilding is Building building && building.Type.Kind == kind;

        int Finished(BuildingKind kind)
        {
            int count = 0;
            foreach (Building building in game.Colony.Buildings) count += building.Alive && building.IsFinished && building.Type.Kind == kind ? 1 : 0;
            return count;
        }

        int Count(UnitKind kind)
        {
            int count = 0;
            foreach (Unit unit in game.Units.Units) count += unit.Alive && unit.Owner == game.Colony && unit.Type.Kind == kind ? 1 : 0;
            return count;
        }

        /// <summary>Two enemy riflemen holding a spot between the base and the map centre.</summary>
        void SpawnPatrol()
        {
            Vector3 home = game.Map.Starts[0];
            Vector3 spot = game.Map.OnGround(Vector3.Lerp(home, Vector3.zero, 0.3f));
            if (NavigationMap.TryFindGround(spot, 12f, out Vector3 ground)) spot = ground;
            for (int i = 0; i < 2; i++)
            {
                Unit unit = game.Units.Spawn(UnitKind.Rifleman, spot + new Vector3(i * 2f - 1f, 0f, 0f), 0f, game.Enemy);
                if (unit.Fighter != null) unit.Fighter.Stance = Stance.HoldPosition;
                patrol.Add(unit);
            }
            game.Colony.Say("Enemy patrol sighted", AlertKind.Warning, spot, 1f);
        }
    }
}
