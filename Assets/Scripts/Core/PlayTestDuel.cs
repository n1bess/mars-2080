#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Balance check (-duel "Faction0,Faction1,Personality0,Personality1,Difficulty,Seed"): two AIs play a whole match
    /// against each other at four times speed. Every three minutes of play the report gets both colonies' state; at the
    /// end who won, how and when.
    /// </summary>
    public sealed partial class PlayTest
    {
        static string[] duel;

        /// <summary>Reads the duel settings before the scene loads; false when this is no duel.</summary>
        static bool SetUpDuel(string[] arguments)
        {
            int index = Array.IndexOf(arguments, "-duel");
            if (index < 0 || index + 1 >= arguments.Length) return false;
            duel = arguments[index + 1].Split(',');
            Seat[] seats = MatchSettings.Seats;
            seats[0].Faction = (Faction)Enum.Parse(typeof(Faction), duel[0]);
            seats[1].Kind = SeatKind.Ai;
            seats[1].Faction = (Faction)Enum.Parse(typeof(Faction), duel[1]);
            seats[1].Personality = (Personality)Enum.Parse(typeof(Personality), duel[3]);
            seats[1].Difficulty = (Difficulty)Enum.Parse(typeof(Difficulty), duel[4]);
            for (int i = 2; i < seats.Length; i++) seats[i].Kind = SeatKind.Closed;
            GameBootstrap.RequestMap(int.Parse(duel[5]));
            return true;
        }

        IEnumerator Duel()
        {
            game.Hud.Setup.Confirm();
            yield return Seconds(1f);
            Colony blue = game.Colonies[0], red = game.Colonies[1];
            var personality = (Personality)Enum.Parse(typeof(Personality), duel[2]);
            var difficulty = (Difficulty)Enum.Parse(typeof(Difficulty), duel[4]);
            game.StartAiForTest(blue, AiProfile.Create(personality, difficulty));
            report.Add($"Duel on seed {duel[5]}: Blue {blue.Faction} {personality} vs Red {red.Faction} {duel[3]}, both {difficulty}");
            Check("Both colonies have an AI", game.Ais.Count == 2, game.Ais.Count);
            game.Camera.SetZoom(120f);
            float nextReport = 0f;
            Time.timeScale = 4f;
            while (game.Match.State == MatchState.Running && game.Match.Clock < Match.ScoreSeconds + 60f)
            {
                if (game.Match.Clock >= nextReport)
                {
                    report.Add($"-- minute {game.Match.Clock / 60f:0}");
                    report.Add("   " + Describe(blue));
                    report.Add("   " + Describe(red));
                    nextReport += 180f;
                }
                if (Time.timeScale < 1f) Time.timeScale = 4f;
                yield return null;
            }
            Time.timeScale = 1f;
            Colony winner = game.Match.Winner;
            report.Add("   " + Describe(blue));
            report.Add("   " + Describe(red));
            report.Add($"WINNER {(winner == null ? "none" : winner == blue ? $"Blue {blue.Faction} {personality}" : $"Red {red.Faction} {duel[3]}")} " +
                $"after {game.Match.Clock / 60f:0.0} min: {game.Match.Reason}");
            yield return Shot("duel_end");
            Check("The match has ended", game.Match.State == MatchState.Ended, game.Match.State);
        }

        AiPlayer AiOf(Colony colony)
        {
            foreach (AiPlayer ai in game.Ais) if (ai.Colony == colony) return ai;
            return null;
        }

        string Describe(Colony colony)
        {
            var kinds = new SortedDictionary<string, int>();
            int army = 0;
            var miners = new int[Cost.Kinds];
            foreach (Unit unit in game.Units.Units)
            {
                if (unit.Owner != colony || !unit.Alive) continue;
                if (unit.Worker != null && unit.Worker.Node != null) miners[(int)unit.Worker.MiningKind]++;
                string name = unit.Type.Kind.ToString();
                kinds[name] = kinds.TryGetValue(name, out int n) ? n + 1 : 1;
                army += unit.Fighter != null && !unit.Type.IsWorker ? 1 : 0;
            }
            int buildings = 0;
            foreach (Building building in colony.Buildings) buildings += building.Alive ? 1 : 0;
            var units = new StringBuilder();
            foreach (var pair in kinds) units.Append($"{pair.Key} {pair.Value}, ");
            return $"{colony.Name,-6} score {game.Match.Score(colony),5}  ice {colony.Stock(ResourceKind.Ice),5} iron {colony.Stock(ResourceKind.Iron),5} " +
                $"silicon {colony.Stock(ResourceKind.Silicon),4}  buildings {buildings,2} research {colony.Research.DoneCount,2} army {army,2} " +
                $"miners {miners[0]}/{miners[1]}/{miners[2]} | {units}| {AiOf(colony)?.Plan}";
        }
    }
}
#endif
