#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// LAN test with four seats (stage 9b): the host is Blue, two guests take Red and Green, Yellow is an AI.
    /// Blue and Green start as one team. The first guest to arrive (Red) picks a faction, drives, offers an alliance,
    /// pauses and at last pulls the cable for good; the second (Green) trains, sees Red's pause and alliance, and drops
    /// out and back in. The host checks seats, orders, the alliance, the waits and the AI taking over Red.
    /// Usage: -lantest host FOLDER -lan4, then twice -lantest guest FOLDER -lan4.
    /// </summary>
    public sealed partial class PlayTestLan
    {
        static void SeatFour()
        {
            Seat[] seats = MatchSettings.Seats;
            seats[0].Team = 1;
            seats[1].Kind = SeatKind.Human;
            seats[1].Team = 2;
            seats[2].Kind = SeatKind.Human;
            seats[2].Team = 1;
            seats[3].Kind = SeatKind.Ai;
            seats[3].Team = 3;
            seats[3].Difficulty = Difficulty.Easy;
        }

        Colony SeatColony(int seat)
        {
            foreach (Colony colony in game.Colonies) if (colony.Seat == seat) return colony;
            return null;
        }

        // ---- Host ----

        IEnumerator Host4()
        {
            string note = NetSession.Current.AnnounceText ?? "";
            Check("The game is announced with its seats", note.EndsWith("|3"), note);
            yield return Until(() => LanLobby.AllSeated, 120f);
            Check("Two players have taken Red and Green", LanLobby.Filled(1) && LanLobby.Filled(2), $"{LanLobby.JoinedPlayers} of {LanLobby.HumanSeats}");
            Check("A full game is no longer announced", NetSession.Current.AnnounceText == null, NetSession.Current.AnnounceText);
            yield return Until(() => MatchSettings.Seats[1].Faction == Faction.SolarUnion, 30f);
            Check("A guest picks their own faction", MatchSettings.Seats[1].Faction == Faction.SolarUnion, MatchSettings.Seats[1].Faction?.ToString());
            // The guests look at their lobby before the start
            yield return new WaitForSecondsRealtime(4f);
            game.Hud.Setup.Tick();
            Check("Start is possible with all players", game.Hud.Root.Q<Button>("start-match").enabledSelf, LanLobby.Status);
            yield return Until(() => LanLobby.GuestsReady, 60f);
            Check("Both guests are ready", LanLobby.GuestsReady, string.Join(", ", LanLobby.NotReady()));
            CheckNicknames();
            game.Hud.Setup.Tick();
            Shot("lan4_host_settings");

            // A change of the teams: everyone must look again
            if (game.Hud.Root.Q("seat-team-3") is Button team) team.SendEvent(new NavigationSubmitEvent { target = team });
            yield return new WaitForSecondsRealtime(0.3f);
            if (MatchSettings.Seats[3].Team == 3)
            {
                Log("Test note: the simulated press on Yellow's team did not arrive, changing it directly");
                MatchSettings.Seats[3].Team = 4;
                LanLobby.SettingsChanged();
            }
            Check("A change of the teams takes back every ready", MatchSettings.Seats[3].Team == 4 && !LanLobby.IsReady(1) && !LanLobby.IsReady(2),
                $"team {MatchSettings.Seats[3].Team}, {LanLobby.IsReady(1)}, {LanLobby.IsReady(2)}");
            yield return Until(() => LanLobby.GuestsReady, 60f);

            // Red takes back its ready during the countdown: it stops; once Red is ready again it runs to the start
            game.Hud.Setup.Confirm();
            Check("Start Match starts the countdown", LanLobby.HostReady && LanLobby.CountdownLeft > 0f, $"{LanLobby.CountdownLeft:0.0}");
            yield return Until(() => LanLobby.CountdownLeft <= 0f || LanMatch.Current != null, 30f);
            Check("Red taking back ready stops the countdown", LanMatch.Current == null && !LanLobby.IsReady(1) && LanLobby.HostReady, $"{LanLobby.IsReady(1)}");
            yield return Until(() => LanMatch.Current != null, 60f);
            Check("With everyone ready again the match starts", LanMatch.Current != null, LanLobby.Status);
            Check("Four colonies, one AI (Yellow)", game.Colonies.Count == 4 && game.Ais.Count == 1 && game.Ais[0].Colony.Seat == 3, $"{game.Colonies.Count}, {game.Ais.Count}");
            Check("Red plays Solar Union as chosen", SeatColony(1).Faction == Faction.SolarUnion, SeatColony(1).Faction.ToString());
            yield return Until(() => !LanMatch.Current.WaitingForGuest, 120f);
            Check("Both guests have loaded the map", !LanMatch.Current.WaitingForGuest && Time.timeScale > 0f, LanMatch.Current.Notice);

            // Each guest's orders run for their own colony
            Colony red = SeatColony(1), green = SeatColony(2);
            Unit rover = Find(red, UnitKind.Rover);
            Vector3 roverStart = rover.Position;
            int greenPeople = Count(green, UnitKind.Colonist);
            yield return Until(() => Flat(rover.Position - roverStart) > 8f && Count(green, UnitKind.Colonist) > greenPeople, 120f);
            Check("Red's rover follows Red's order", Flat(rover.Position - roverStart) > 8f, $"{Flat(rover.Position - roverStart):0.0} m");
            Check("Green's Command Center trains for Green", Count(green, UnitKind.Colonist) > greenPeople, $"{greenPeople} → {Count(green, UnitKind.Colonist)}");

            // Red offers an alliance; the host accepts in the Diplomacy window
            yield return Until(() => Diplomacy.Offered(red, game.Colony), 90f);
            Check("Red's offer arrives at the host", Diplomacy.Offered(red, game.Colony), "");
            Orders.Issue(new Order { Kind = OrderKind.Diplomacy, A = red.Team, B = (int)DiplomacyStep.Accept });
            Check("Blue and Red are allied", Diplomacy.Allied(game.Colony, red), "");

            // Red pauses for everyone
            yield return Until(() => game.Paused, 90f);
            Check("Red's pause stops the host", game.Paused && LanMatch.Current.Notice != null && LanMatch.Current.Notice.Contains("(Red) paused"), LanMatch.Current.Notice);
            yield return Until(() => !game.Paused, 60f);
            Check("Red ends the pause", !game.Paused, "");

            // Green drops and comes back
            yield return Until(() => LanMatch.Current.Notice != null && LanMatch.Current.Notice.Contains("(Green) lost"), 90f);
            Check("Green's drop holds the match with a notice", Time.timeScale == 0f && LanMatch.Current.Notice != null, LanMatch.Current.Notice);
            Shot("lan4_host_waiting");
            yield return Until(() => LanLobby.PeerAt(2) != null && !LanMatch.Current.WaitingForGuest && LanMatch.Current.Notice == null, 90f);
            Check("Green is back and the match goes on", LanLobby.PeerAt(2) != null && Time.timeScale > 0f, LanMatch.Current.Notice);

            // Red is gone for good: after the wait the AI plays Red
            yield return Until(() => LanLobby.PeerAt(1) == null, 120f);
            Check("Red's computer is gone", LanLobby.PeerAt(1) == null, "");
            yield return Until(() => LanMatch.Current.TookOver(1), LanMatch.WaitSeconds + 20f);
            Check("The AI takes over Red, Green stays a player", LanMatch.Current.TookOver(1) && !LanMatch.Current.TookOver(2) && game.Ais.Count == 2, $"{game.Ais.Count}");
            yield return new WaitForSecondsRealtime(6f);
            Check("The match runs on", game.Match.State == MatchState.Running && Time.timeScale > 0f && LanLobby.PeerAt(2) != null, $"{Time.timeScale}");

            // Stage 11: Green, Blue's ally, pings and writes to its allies, then surrenders and talks as a player who is out
            green = SeatColony(2);
            yield return Until(() => green.Defeated, 120f);
            Check("An ally's ping reaches the host", heard.Exists(line => line.From == green && line.Place.HasValue), "");
            Check("An ally's line to its allies reaches the host", heard.Exists(line => line.From == green && line.Text == "Green here" && !line.All), "");
            Check("Green surrenders: out, the match goes on", green.Defeated && game.Match.State == MatchState.Running, "");
            yield return new WaitForSecondsRealtime(8f);
            Check("A player who is out cannot tell the others", !heard.Exists(line => line.Text == "ghost info"), "");
            Log($"Snapshots sent: {LanMatch.Current.SnapshotsSent}");
            Shot("lan4_host_end");
        }

        // ---- Guests ----

        IEnumerator Guest4()
        {
            game.Hud.ShowTitle();
            game.Hud.Title.ShowLan();
            for (int attempt = 0; attempt < 240 && LanLobby.GuestSeat < 0; attempt++)
            {
                if (attempt % 8 == 0 && (NetSession.Current == null || !NetSession.Current.Connected)) game.Hud.Title.JoinLan("127.0.0.1");
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return new WaitForSecondsRealtime(0.5f);
            int seat = LanLobby.GuestSeat;
            Log($"Seat {seat} ({(seat >= 0 ? MatchSettings.SeatName(seat) : "none")})");
            Check("The guest gets a seat for players", seat == 1 || seat == 2, $"{seat}");
            Check("The lobby shows who sits where", LanLobby.Status.Contains("You are") && LanLobby.Status.Contains("AI Yellow") && LanLobby.Status.Contains("(Red)"), LanLobby.Status);
            Check("With four seats the guest picks a faction", LanLobby.GuestPicksFaction, "");
            if (seat == 1)
            {
                yield return new WaitForSecondsRealtime(0.6f);
                if (game.Hud.Root.Q("lan-faction-SolarUnion") is Button pick) pick.SendEvent(new NavigationSubmitEvent { target = pick });
                yield return new WaitForSecondsRealtime(0.4f);
                if (LanLobby.LobbyFactions[1] != (int)Faction.SolarUnion) LanLobby.Choose(Faction.SolarUnion);
            }
            yield return new WaitForSecondsRealtime(1f);
            Shot($"lan4_guest{seat}_lobby");
            if (seat == 1)
            {
                // Red takes back its ready once the host's countdown runs, and gives it again two seconds later
                yield return Until(() => LanLobby.CountdownLeft > 0f || Started(), 150f);
                if (!Started())
                {
                    keepReady = false;
                    LanLobby.SetReady(false);
                    yield return new WaitForSecondsRealtime(0.6f);
                    Check("Red sees the countdown stop", LanLobby.CountdownLeft <= 0f, LanLobby.Status);
                    yield return new WaitForSecondsRealtime(1.5f);
                    keepReady = true;
                }
            }
            yield return Until(() => Started() && LanMatch.Current.SnapshotsApplied > 5, 150f);
            Check("The host's start loads the four-player match", Started() && game.Colonies.Count == 4, $"{game?.Colonies.Count}");
            Check("The guest plays its own seat", game.Colony.Seat == seat && game.Colony.IsPlayer && game.Colonies[0].Seat == 0, $"{game.Colony.Seat}");
            Check("The camera starts over the guest's base", Flat(game.Camera.Focus - game.Map.Starts[game.Colony.Team]) < 40f, "");
            if (seat == 1) yield return Red();
            else yield return Green();
        }

        IEnumerator Red()
        {
            Check("Red plays the faction it picked", game.Colony.Faction == Faction.SolarUnion, game.Colony.Faction.ToString());
            Unit rover = Find(game.Colony, UnitKind.Rover);
            Vector3 goal = game.Map.OnGround(Vector3.MoveTowards(game.Map.Starts[game.Colony.Team], Vector3.zero, 45f));
            Orders.Issue(new Order { Kind = OrderKind.Move, Units = new[] { rover.NetId }, Point = goal });
            yield return new WaitForSecondsRealtime(4f);

            // Alliance with the host, through the Diplomacy window's order
            Colony blue = game.Colonies[0];
            Orders.Issue(new Order { Kind = OrderKind.Diplomacy, A = blue.Team, B = (int)DiplomacyStep.Offer });
            yield return Until(() => Diplomacy.Allied(game.Colony, blue), 90f);
            Check("The host accepts; the alliance shows on Red's computer", Diplomacy.Allied(game.Colony, blue), "");
            Shot("lan4_red_allied");

            game.SetPaused(true);
            yield return new WaitForSecondsRealtime(5f);
            game.SetPaused(false);
            Check("Red's pause ends", !game.Paused, "");

            // Wait for Green to drop out and come back, then leave for good
            yield return Until(() => LanMatch.Current.Notice != null && LanMatch.Current.Notice.Contains("(Green) lost"), 90f);
            Check("Red sees why the match holds: Green lost the connection", LanMatch.Current.Notice != null && LanMatch.Current.Notice.Contains("(Green) lost"), LanMatch.Current.Notice);
            yield return Until(() => LanMatch.Current.Notice == null && Time.timeScale > 0f, 90f);
            Check("Red's match goes on after Green is back", LanMatch.Current.Notice == null, LanMatch.Current.Notice);
            yield return new WaitForSecondsRealtime(2f);
        }

        IEnumerator Green()
        {
            Colony blue = game.Colonies[0];
            Check("Green and Blue start as one team", Diplomacy.Allied(game.Colony, blue), "");
            Building center = game.CommandCenter;
            int people = Count(game.Colony, UnitKind.Colonist);
            Orders.Issue(new Order { Kind = OrderKind.Train, Target = center.NetId, A = (int)UnitKind.Colonist });
            yield return Until(() => center.Queue.Count > 0 || Count(game.Colony, UnitKind.Colonist) > people, 15f);
            Check("Green's training shows on Green's computer", center.Queue.Count > 0 || Count(game.Colony, UnitKind.Colonist) > people, "");

            // Red pauses: Green stops too and reads who it was
            yield return Until(() => game.Paused, 120f);
            Check("Red's pause reaches Green", game.Paused && LanMatch.Current.Notice != null && LanMatch.Current.Notice.Contains("(Red) paused"), LanMatch.Current.Notice);
            Colony red = SeatColony(1);
            Check("Green sees the alliance of Blue and Red", Diplomacy.Allied(red, blue), "");
            Shot("lan4_green_pause");
            yield return Until(() => !game.Paused, 60f);
            yield return new WaitForSecondsRealtime(3f);

            // Pulled cable: back in with the same seat
            int ownUnits = CountAll(game.Colony);
            LanMatch before = LanMatch.Current;
            NetSession.Current.DropForTest();
            yield return Until(() => Started() && LanMatch.Current != before && LanMatch.Current.SnapshotsApplied > 3, 60f);
            Check("Green is back on its own seat", Started() && game.Colony.Seat == 2 && NetSession.Current.Connected, LanMatch.Current?.Notice);
            Check("Green's units are back", game != null && CountAll(game.Colony) >= ownUnits, $"{ownUnits} → {(game != null ? CountAll(game.Colony) : -1)}");
            Check("The alliance is still there after coming back", Diplomacy.Allied(game.Colony, game.Colonies[0]), "");

            // Stage 11: a ping and a line for the allies, then surrender and talk as a player who is out
            yield return new WaitForSecondsRealtime(2f);
            Check("With a human ally the line goes to the allies", OpenChat(false) == "To allies:", game.Hud.Chat.Addressee());
            game.Hud.Chat.Close();
            LanMatch.Current.Mark(game.Map.Starts[2]);
            game.Hud.Chat.SendForTest("Green here", false);
            yield return Until(() => heard.Exists(line => line.Text == "Green here"), 20f);
            Check("Green's own line comes back", heard.Exists(line => line.Text == "Green here"), "");
            yield return new WaitForSecondsRealtime(2f);
            game.Surrender();
            yield return Until(() => game.Colony.Defeated, 20f);
            Check("Green is out after surrendering and watches", game.Colony.Defeated && game.Match.Watching && game.Match.State == MatchState.Running, "");
            Check("A player who is out cannot ping", !LanMatch.Current.CanMark, "");
            Check("A player who is out talks only to others who are out", OpenChat(true) == "To others who are out:", game.Hud.Chat.Addressee());
            game.Hud.Chat.Close();
            game.Hud.Chat.SendForTest("ghost info", true);
            yield return Until(() => heard.Exists(line => line.Text == "ghost info"), 20f);
            Check("The line of a player who is out comes back to them", heard.Exists(line => line.Text == "ghost info"), "");
            Check("Green's copy of the world matches the host's all along", LanMatch.Current.StateMismatches == 0 && LanMatch.Current.ChangeSets > 20,
                $"{LanMatch.Current.StateMismatches} mismatches, {LanMatch.Current.WholeStates} whole, {LanMatch.Current.ChangeSets} changes");
            Shot("lan4_green_out");

            // The host leaves at the end of its test: the match ends here, too
            yield return Until(() => game == null || game.Match.State == MatchState.Ended || !NetSession.Online, 180f);
            Check("The match ends when the host leaves", game == null || game.Match.State == MatchState.Ended || !NetSession.Online, "");
        }
    }
}
#endif
