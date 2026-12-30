using Godot;
using NewKOF.BattleCore;
using static NewKOF.Game.TrainingStripLayout;

namespace NewKOF.Game;

public sealed partial class TrainingFrameMeter
{
    private static readonly Color Track = new("#1D283A"), Grid = new("#37465A"),
        PauseFill = new("#525E74"), Neutral = new("#7287A3");
    private static readonly string Rate = $"{BattleCoreInfo.LogicFrameRate} Hz";
    private static readonly string[] Numbers = Enumerable.Range(0, 161).Select(i => i.ToString()).ToArray();
    private static string Number(int value) => value < Numbers.Length ? Numbers[value] : value.ToString();

    private readonly record struct LegendItem(string Label, int Width, MeterCell Sample);
    private LegendItem[]? _stripLegend;
    private int _legendGap;

    private void DrawStrips(int count)
    {
        // At most 96 actual columns. Unobserved cells have no baseline or ruler marks.
        bool inspecting = _inspectAge >= 0 && _inspectAge < count;
        int focus = inspecting ? _inspectAge : 0;
        var sample = count == 0 ? default : _history.FromEnd(focus);
        Text(Rate, 12, 18, 15, GameUi.Muted);
        if (count > 0)
            Text($"F{sample.Frame}", 64, 18, 16, inspecting ? GameUi.Gold : GameUi.Text, 100,
                HorizontalAlignment.Right);
        Text(L10n.T(inspecting ? "meter.flags" : "meter.advantage"), Right + 6, 18, 15,
            GameUi.Muted, 108, HorizontalAlignment.Center);
        DrawRect(new(Left, Top, Width, RowHeight + RowSpacing), new Color("#111927"));
        for (int seat = 0; seat < 2; seat++)
        {
            int y = Top + seat * RowSpacing;
            DrawRect(new(8, y, 40, RowHeight), seat == 0 ? new Color("#244C74") : new Color("#753C49"));
            Text(seat == 0 ? "P1" : "P2", 8, y + 18, 17, GameUi.Text, 40, HorizontalAlignment.Center);
            if (count == 0) continue;
            var cell = sample.Side(seat);
            Color tint = cell.Frozen ? GameUi.Text : cell.Phase == MeterPhase.Ready
                ? GameUi.Muted : Palette[(int)cell.Phase];
            string key = cell.Has(MeterMark.WorldPause) ? "meter.worldPause"
                : cell.Has(MeterMark.HitPause) ? "meter.hitStop" : Phases[(int)cell.Phase];
            Text(L10n.T(key), 54, y + 18, 16, tint, 76);
            Text(Number(cell.Run), 130, y + 18, 16, GameUi.Text, 34, HorizontalAlignment.Right);
            string detail = inspecting ? SelectedMark(cell) : Advantage(seat);
            Text(detail, Right + 6, y + 18, 17, detail.StartsWith('+') ? GameUi.Gold : GameUi.Text, 108,
                HorizontalAlignment.Center);
        }
        for (int age = 0; age < count; age++)
        {
            int x = _layout.CellX(age);
            MeterFrame frame = _history.FromEnd(age);
            bool major = frame.Frame % 10 == 0;
            if (frame.Frame % 5 == 0)
            {
                int center = x + _pitch / 2;
                DrawRect(new(center - 1, major ? 19 : 21, 2, major ? 5 : 3), major ? GameUi.Text : Neutral);
                if (major)
                {
                    int labelWidth = Math.Min(96, _pitch * 8);
                    int start = Math.Clamp(center - labelWidth / 2, Left, Right - labelWidth);
                    Text(Number(frame.Frame), start, 16, 14, GameUi.Muted, labelWidth, HorizontalAlignment.Center);
                }
            }
            DrawStripCell(x, Top, _pitch - 1, RowHeight, frame.P1, major);
            DrawStripCell(x, Top + RowSpacing, _pitch - 1, RowHeight, frame.P2, major);
        }
        if (count != 0)
        {
            int x = _layout.CellX(focus);
            Color cursor = inspecting ? GameUi.Gold : GameUi.Text;
            DrawRect(new(x - 1, Top - 1, _pitch + 1, RowSpacing + RowHeight + 2), cursor, false, 2);
            DrawRect(new(x, 80, _pitch - 1, 2), cursor);
        }
        DrawStripLegend();
    }

    private string Advantage(int seat)
    {
        if (_history.AdvantageP1 is not { } diff) return _history.Measuring ? "…" : "—";
        return (seat == 0 ? diff : -diff).ToString("+0;-0;0") + "F";
    }

    // Show the underlying action during a freeze. All simultaneous marks remain in the tracks.
    internal static string SelectedMark(MeterCell cell)
    {
        if (cell.Frozen) return L10n.T(Phases[(int)cell.Phase]);
        var strike = cell.Strike;
        switch (strike.Status)
        {
            case StrikeStatus.HitOnlyReady: return string.Format(L10n.T("meter.segmentReady"), strike.Segment);
            case StrikeStatus.SegmentSpent: return string.Format(L10n.T("meter.segmentSpent"), strike.Segment);
            case StrikeStatus.HitLocked: return string.Format(L10n.T("meter.hitLocked"), strike.Group);
            case StrikeStatus.HitOrBlockReady: return string.Format(L10n.T("meter.groupReady"), strike.Group);
            case StrikeStatus.ContactLocked: return string.Format(L10n.T("meter.contactLocked"), strike.Group);
            case StrikeStatus.SourceLatched: return L10n.T("meter.sourceLatched");
            case StrikeStatus.AirRestricted: return L10n.T("meter.airRestricted");
            case StrikeStatus.MissingHistory: return L10n.T("meter.missingHistory");
        }
        foreach (var marker in Markers)
            if (cell.Has(marker.Flag)) return L10n.T(marker.Label);
        return "—";
    }

    private void DrawStripCell(int x, int y, int width, int height, MeterCell cell, bool major)
    {
        // Distinct heights keep the three attacking phases readable without relying on hue.
        int inset = cell.Phase switch
        {
            MeterPhase.Startup => 3, MeterPhase.Recovery => 6,
            MeterPhase.Movement => 7, MeterPhase.Ready => height / 2 - 1, _ => 0
        };
        if (cell.Frozen) DrawRect(new(x, y, width, height), PauseFill);
        else
        {
            if (inset > 0) DrawRect(new(x, y, width, height), major ? Grid : Track);
            Color fill = cell.Phase == MeterPhase.Ready ? Neutral : Palette[(int)cell.Phase];
            DrawRect(new(x, y + inset, width, height - 2 * inset), fill);
            if (cell.Phase == MeterPhase.Block)
                DrawRect(new(x, y + height - 6, width, 2), GameUi.Ink);
        }
        DrawMarks(x, y, width, cell.Marks, height);
    }

    private void DrawStripLegend()
    {
        // Fonts and language are fixed for a training scene. Measure once, not on every step.
        const int size = 15;
        if (_stripLegend is null)
        {
            _stripLegend = new LegendItem[Phases.Length + Markers.Length];
            int occupied = 0;
            for (int i = 0; i < _stripLegend.Length; i++)
            {
                bool phase = i < Phases.Length;
                string key = phase ? Phases[i] : Markers[i - Phases.Length].Label;
                if (key == "meter.ready") key = "meter.neutral";
                if (key == "meter.hitPause") key = "meter.hitStop";
                var cell = phase ? new MeterCell((MeterPhase)i, MeterMark.None, 1)
                    : new MeterCell(MeterPhase.Ready, Markers[i - Phases.Length].Flag, 1);
                string name = L10n.T(key);
                int width = (int)Math.Ceiling(_font.GetStringSize(name, HorizontalAlignment.Left, -1, size).X);
                occupied += width + 21;
                _stripLegend[i] = new(name, width, cell);
            }
            _legendGap = (1232 - occupied) / (_stripLegend.Length - 1);
        }
        int x = 12;
        foreach (var item in _stripLegend)
        {
            DrawStripCell(x, 90, 15, 18, item.Sample, false);
            Text(item.Label, x + 21, 104, size, GameUi.Text);
            x += 21 + item.Width + _legendGap;
        }
    }
}
