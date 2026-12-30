using System.Text.Json;
using NewKOF.BattleCore.Input;
using Xunit;

namespace NewKOF.AiPolicies.Tests;

public class ButtonAuditTests
{
    private const InputBits LP = InputBits.LightPunch, HP = InputBits.HeavyPunch;
    private const InputBits LK = InputBits.LightKick, HK = InputBits.HeavyKick;

    private static JsonElement Report(ButtonAudit audit) => JsonSerializer.SerializeToElement(audit.Report());

    [Fact]
    public void RisingExcludesDirectionsHeldAndReleasedButtons()
    {
        Assert.Equal(InputBits.None, ButtonAudit.Rising(InputBits.Left | LP, InputBits.Right | LP));
        Assert.Equal(InputBits.None, ButtonAudit.Rising(LP | HP, HP));
        Assert.Equal(LK | HK, ButtonAudit.Rising(LP | HP, InputBits.Down | LP | LK | HK));
    }

    [Fact]
    public void ChordsCountOncePerFrameAndOncePerNewButton()
    {
        var audit = new ButtonAudit();
        InputBits[] inputs = [InputBits.Left | LP, InputBits.Right | LP, LP | HP | LK,
                              HP | LK, HK, InputBits.None, InputBits.Down];
        for (int i = 0; i < inputs.Length; i++) audit.Add(i, inputs[i]);
        var row = Report(audit);
        Assert.Equal(7, row.GetProperty("frames").GetInt32());
        Assert.Equal(5, row.GetProperty("attackFrames").GetInt32());
        Assert.Equal(3, row.GetProperty("risingFrames").GetInt32());
        Assert.Equal(2, row.GetProperty("heldFrames").GetInt32());
        Assert.Equal(2, row.GetProperty("shortGapFrames").GetInt32());
        Assert.Equal(2, row.GetProperty("multiButtonFrames").GetInt32());
        foreach (string key in new[] { "LP", "HP", "LK", "HK" })
            Assert.Equal(1, row.GetProperty("risingByButton").GetProperty(key).GetInt32());
    }

    [Fact]
    public void GapIsMeasuredBetweenPressFramesAndExcludesSix()
    {
        var audit = new ButtonAudit();
        for (int frame = 0; frame <= 11; frame++)
            audit.Add(frame, frame is 0 or 5 or 11 ? LP : InputBits.None);
        var row = Report(audit);
        Assert.Equal(3, row.GetProperty("risingFrames").GetInt32());
        Assert.Equal(3, row.GetProperty("risingByButton").GetProperty("LP").GetInt32());
        Assert.Equal(1, row.GetProperty("shortGapFrames").GetInt32());
    }

    [Fact]
    public void FrameZeroClearsButtonAndGapHistoryButKeepsTotals()
    {
        var audit = new ButtonAudit();
        audit.Add(0, LP);
        audit.Add(1, LP);
        audit.Add(0, LP);
        audit.Add(1, HP);
        var row = Report(audit);
        Assert.Equal(4, row.GetProperty("frames").GetInt32());
        Assert.Equal(3, row.GetProperty("risingFrames").GetInt32());
        Assert.Equal(1, row.GetProperty("heldFrames").GetInt32());
        Assert.Equal(1, row.GetProperty("shortGapFrames").GetInt32());
        Assert.Equal(2, row.GetProperty("risingByButton").GetProperty("LP").GetInt32());
    }

    [Fact]
    public void RejectedInputDoesNotAdvanceOrResetHistory()
    {
        var audit = new ButtonAudit();
        Assert.Throws<InvalidDataException>(() => audit.Add(-1, LP));
        Assert.Throws<InvalidDataException>(() => audit.Add(1, LP));
        audit.Add(0, LK);
        audit.Add(1, LK);
        string before = Report(audit).GetRawText();
        Assert.Throws<InvalidDataException>(() => audit.Add(1, HP));
        Assert.Throws<InvalidDataException>(() => audit.Add(3, HP));
        Assert.Throws<InvalidDataException>(() => audit.Add(2, InputBits.Up | InputBits.Down));
        Assert.Throws<InvalidDataException>(() => audit.Add(2, InputBits.Left | InputBits.Right));
        Assert.Throws<InvalidDataException>(() => audit.Add(2, (InputBits)0x8000));
        Assert.Throws<InvalidDataException>(() => audit.Add(0, InputBits.Taunt));
        Assert.Equal(before, Report(audit).GetRawText());
        audit.Add(2, LK);
        audit.Add(3, HK);
        var row = Report(audit);
        Assert.Equal(2, row.GetProperty("heldFrames").GetInt32());
        Assert.Equal(1, row.GetProperty("shortGapFrames").GetInt32());
    }
}
