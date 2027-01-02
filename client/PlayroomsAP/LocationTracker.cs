namespace PlayroomsAP;

public static class LocationTracker
{
    static bool _waitingForBallie;
    static readonly System.Collections.Generic.HashSet<string> HotelSparrows = new()
        { "find:sparrow_01", "find:sparrow_05", "find:sparrow_09", "find:sparrow_20" };
    public static int FullPits;
    public static void Poll()
    {
        if (Christmas.On) { Christmas.Poll(); return; }

        foreach (var (roomId, collected, total) in GameBridge.RoomProgress())
        {
            if (total <= 0) continue;
            double pct = 100.0 * collected / total;
            foreach (var step in ApClient.RoomSteps)
                if (pct >= step) ApClient.Check($"room:{roomId}:{step}");
        }

        int fullPits = 0;
        foreach (var kv in GameBridge.StatToLocation)
        {
            if (!(kv.Value.StartsWith("pit:") || kv.Value.StartsWith("find:"))) continue;
            if (GameBridge.GetStatistic(kv.Key) <= 0) continue;
            if (kv.Value.StartsWith("pit:")) fullPits++;
            if (HotelLocks.Enabled && HotelSparrows.Contains(kv.Value) && !ApClient.Locations.ContainsKey(kv.Value))
            {
                if (SaveState.Current.NoCheckToasts.Add(kv.Value))
                {
                    SaveState.Save();
                    GameBridge.Notify("Hotel sparrows have no checks while Hotel Room Locks is on.");
                }
                continue;
            }
            ApClient.Check(kv.Value);
        }
        FullPits = fullPits;

        foreach (var gameRef in ApClient.Locations.Keys)
        {
            if (!gameRef.StartsWith("scare:")) continue;
            if (GameBridge.GetStatistic("horror_cue_" + gameRef.Substring(6)) > 0) ApClient.Check(gameRef);
        }

        ScarePacing.SendImpossible();

        RoboRave.Poll();

        var st = SaveState.Current;
        if (st.GoalSent || ApClient.Remote) return;
        bool done = ApClient.Goal switch
        {
            0 or 1 => fullPits >= 8,
            2 => fullPits >= ApClient.PitsRequired,
            RainbowHunt.GoalId => RainbowHunt.Found() >= RainbowHunt.Required,
            _ => GameBridge.BallsTakenFromRooms() >= ApClient.GoalBalls,
        };
        if (done && Ballie.InSeed && Ballie.RequiredForGoal && !Ballie.Received)
        {
            if (!_waitingForBallie) { _waitingForBallie = true; GameBridge.Notify("Goal reached, but Ballie hasn't arrived yet. The goal is sent once he does."); }
            return;
        }
        if (done)
        {
            st.GoalSent = true;
            SaveState.Save();
            ApClient.SendGoal();
            GameBridge.Notify("Goal complete!");
        }
    }
}
