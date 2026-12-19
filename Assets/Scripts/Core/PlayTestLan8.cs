#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// LAN test with eight seats (stage 10): the host is Blue, seven guests take the other seats on the huge map.
    /// Each guest moves its rover; then every colony gets a full army, and host and guests measure the frame rate
    /// and the size of the snapshots. Usage: -lantest host FOLDER -lan8, then seven times -lantest guest FOLDER -lan8.
    /// </summary>
    public sealed partial class PlayTestLan
    {
        static void SeatEight()
        {
            Seat[] seats = MatchSettings.Seats;
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i].Kind = SeatKind.Human;
                seats[i].Team = i + 1;
            }
            seats[4].Team = 1;
        }

        // ---- Host ----

        IEnumerator Host8()
        {
            string note = NetSession.Current.AnnounceText ?? "";
            Check("The game is announced with eight seats", note.EndsWith("|8"), note);
            yield return Until(() => LanLobby.AllSeated, 300f);
            int filled = 0;
            for (int seat = 1; seat < 8; seat++) filled += LanLobby.Filled(seat) ? 1 : 0;
            Check("Seven players have taken the seven seats", filled == 7, $"{LanLobby.JoinedPlayers} of {LanLobby.HumanSeats}");
            Check("A full game is no longer announced", NetSession.Current.AnnounceText == null, NetSession.Current.AnnounceText);
            yield return new WaitForSecondsRealtime(4f);
            game.Hud.Setup.Tick();
            Check("Start is possible with all players", game.Hud.Root.Q<Button>("start-match").enabledSelf, LanLobby.Status);
            Shot("lan8_host_settings");
            yield return StartAfterCountdown();
            Check("Eight colonies on the huge map, no AI", game.Colonies.Count == 8 && game.Ais.Count == 0 && MapData.Huge, $"{game.Colonies.Count}, {game.Ais.Count}, {MapData.PlaySize}");
            yield return Until(() => !LanMatch.Current.WaitingForGuest, 240f);
            Check("All seven guests have loaded the map", !LanMatch.Current.WaitingForGuest && Time.timeScale > 0f, LanMatch.Current.Notice);

            // Every guest's order runs for its own colony
            var rovers = new Dictionary<Colony, (Unit rover, Vector3 start)>();
            foreach (Colony colony in game.Colonies)
            {
                if (colony.Seat == 0) continue;
                Unit rover = Find(colony, UnitKind.Rover);
                if (rover != null) rovers[colony] = (rover, rover.Position);
            }
            int Moved()
            {
                int count = 0;
                foreach (var pair in rovers.Values) count += Flat(pair.rover.Position - pair.start) > 8f ? 1 : 0;
                return count;
            }
            yield return Until(() => Moved() == 7, 150f);
            Check("All seven guests' rovers follow their orders", Moved() == 7, $"{Moved()} of 7");
            int sentBefore = LanMatch.Current.SnapshotsSent;
            float timeBefore = Time.realtimeSinceStartup;
            yield return MeasureHost(10f, "the opening");
            float rate = (LanMatch.Current.SnapshotsSent - sentBefore) / (Time.realtimeSinceStartup - timeBefore);
            Log($"Snapshots: {rate:0.0} per second, the largest so far {LanMatch.Current.LargestSnapshot / 1024f:0} KB");

            // The worst case: every colony at its unit limit
            UnitKind[] kinds = { UnitKind.Rifleman, UnitKind.RocketTrooper, UnitKind.CombatRover, UnitKind.Colonist };
            foreach (Colony colony in game.Colonies)
            {
                Vector3 home = game.Map.Starts[colony.Team];
                Vector3 toward = -home.normalized;
                Vector3 across = Vector3.Cross(toward, Vector3.up);
                for (int i = 0; i < Colony.MaxUnits; i++)
                {
                    Vector3 at = home + toward * (34f + i / 12 * 2.4f) + across * ((i % 12 - 5.5f) * 2.2f);
                    game.Units.Spawn(kinds[i % kinds.Length], game.Map.OnGround(at), 0f, colony);
                }
                for (int i = 0; i < Colony.MaxMachines; i++)
                {
                    Vector3 at = home + toward * (66f + i / 10 * 3f) + across * ((i % 10 - 4.5f) * 3f);
                    game.Units.Spawn(UnitKind.StrikeDrone, game.Map.OnGround(at), 0f, colony);
                }
            }
            int units = game.Units.Units.Count;
            yield return new WaitForSecondsRealtime(2f);
            long bytesBefore = LanMatch.Current.SnapshotBytes;
            float measureFrom = Time.realtimeSinceStartup;
            yield return MeasureHost(10f, $"eight full armies ({units} units)");
            float allSeven = (LanMatch.Current.SnapshotBytes - bytesBefore) / (Time.realtimeSinceStartup - measureFrom);
            int largest = LanMatch.Current.LargestSnapshot;
            Log($"Largest state message {largest / 1024f:0} KB (a whole state); with changes {allSeven / 7f / 1024f:0} KB/s per guest, {allSeven * 8f / 1e6f:0.0} Mbit/s for all seven");
            Check("The state of eight full armies fits a home network", allSeven * 8f / 1e6f < 80f, $"{allSeven * 8f / 1e6f:0.0} Mbit/s");
            Check("Changes keep the state small", LanMatch.Current.ChangeSets > LanMatch.Current.WholeStates, $"{LanMatch.Current.WholeStates} whole, {LanMatch.Current.ChangeSets} changes");
            int connected = 0;
            for (int seat = 1; seat < 8; seat++) connected += LanLobby.PeerAt(seat) != null ? 1 : 0;
            Check("All seven guests stay connected under load", connected == 7 && !LanMatch.Current.WaitingForGuest, $"{connected}");
            // The guests measure their side, then the host closes the match
            yield return new WaitForSecondsRealtime(20f);
            Shot("lan8_host_end");
        }

        IEnumerator MeasureHost(float seconds, string what)
        {
            int frames = 0;
            float worst = 0f, until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                yield return null;
            }
            Log($"Host with {what}: {frames / seconds:0} fps, longest frame {worst * 1000f:0} ms");
        }

        // ---- Guests ----

        IEnumerator Guest8()
        {
            game.Hud.ShowTitle();
            game.Hud.Title.ShowLan();
            for (int attempt = 0; attempt < 480 && LanLobby.GuestSeat < 0; attempt++)
            {
                if (attempt % 8 == 0 && (NetSession.Current == null || !NetSession.Current.Connected)) game.Hud.Title.JoinLan("127.0.0.1");
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return new WaitForSecondsRealtime(0.5f);
            int seat = LanLobby.GuestSeat;
            Log($"Seat {seat} ({(seat >= 0 ? MatchSettings.SeatName(seat) : "none")})");
            Check("The guest gets one of the seven seats", seat >= 1 && seat <= 7, $"{seat}");
            if (seat == 7) Shot("lan8_guest_lobby");
            yield return Until(() => Started() && LanMatch.Current.SnapshotsApplied > 5, 300f);
            Check("The host's start loads the eight-player match", Started() && game.Colonies.Count == 8 && MapData.Huge, $"{game?.Colonies.Count}, {MapData.PlaySize}");
            Check("The guest plays its own seat", game.Colony.Seat == seat && game.Colony.IsPlayer, $"{game.Colony.Seat}");
            Check("The camera starts over the guest's base", Flat(game.Camera.Focus - game.Map.Starts[game.Colony.Team]) < 40f, "");

            Unit rover = Find(game.Colony, UnitKind.Rover);
            Vector3 start = rover.Position;
            Vector3 goal = game.Map.OnGround(Vector3.MoveTowards(game.Map.Starts[game.Colony.Team], Vector3.zero, 45f));
            Orders.Issue(new Order { Kind = OrderKind.Move, Units = new[] { rover.NetId }, Point = goal });
            yield return Until(() => rover == null || Flat(rover.Position - start) > 8f, 90f);
            Check("The guest's rover drives on the guest's screen", rover != null && Flat(rover.Position - start) > 8f, "");

            // The host gives every colony a full army: it arrives here with the snapshots
            yield return Until(() => game.Units.Units.Count > 1000, 180f);
            Check("Eight full armies arrive on the guest", game.Units.Units.Count > 1000, $"{game.Units.Units.Count}");
            yield return new WaitForSecondsRealtime(2f);
            int frames = 0;
            float worst = 0f, until = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < until)
            {
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                yield return null;
            }
            Log($"Guest {MatchSettings.SeatName(seat)} with {game.Units.Units.Count} units: {frames / 8f:0} fps, longest frame {worst * 1000f:0} ms, {LanMatch.Current.SnapshotsApplied} snapshots applied");
            Check("The guest's copy of eight armies matches the host's", LanMatch.Current.StateMismatches == 0, $"{LanMatch.Current.StateMismatches} mismatches, {LanMatch.Current.WholeStates} whole, {LanMatch.Current.ChangeSets} changes");
            if (seat == 7)
            {
                game.Camera.SetZoom(110f);
                yield return new WaitForSecondsRealtime(1f);
                Shot("lan8_guest_white");
            }

            // The host leaves at the end of its test: the match ends here, too
            yield return Until(() => game == null || game.Match.State == MatchState.Ended || !NetSession.Online, 240f);
            Check("The match ends when the host leaves", game == null || game.Match.State == MatchState.Ended || !NetSession.Online, "");
        }
    }
}
#endif
