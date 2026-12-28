using NewKOF.BattleCore.State;

internal static class ProjectileCheck
{
    internal static void Check(string path)
    {
        var lines = File.ReadAllLines(path);
        var rows = lines.Where(line => line.StartsWith("Q105 P ", StringComparison.Ordinal)).ToArray();
        if (rows.Length != 72 || lines[^1] != "PASS")
            throw new InvalidDataException($"Incomplete native projectile test in {path} ({rows.Length}/72).");

        static string Flag(bool value) => value ? "true" : "false";
        int index = 0;
        foreach (int allowance in new[] { 0, 1, -1, -2 })
        foreach (int hit in new[] { 0, 1, 2 })
        {
            var pause = new SourceGlobalPause().Schedule(0, 0, 2);
            var clock = new SourceProjectileClock(0, 20, 8, allowance, hit);
            int x = 0;
            for (int step = 0; step < 6; step++)
            {
                pause = pause.Prepare();
                bool frozen = clock.Frozen(pause);
                // The independent native fixture moves one unit per eligible update.
                if (clock.CanMove(pause)) x++;
                clock = clock.Step(pause);
                string core = FormattableString.Invariant(
                    $"Q105 P {allowance} {hit} {step} {pause.Remaining} {Flag(frozen)} {clock.Time} {clock.RemoveTime} {clock.MissTime} {clock.PauseMoveTime} {clock.HitPause} {x} {Flag(clock.FreezeFlag)}");
                if (rows[index] != core)
                    throw new InvalidDataException(
                        $"Projectile allowance={allowance} hitpause={hit} step={step}. Native '{rows[index]}', Core '{core}'.");
                index++;
            }
        }
    }
}
