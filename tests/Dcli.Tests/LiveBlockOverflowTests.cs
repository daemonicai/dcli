using Dcli.Internal.RenderLoop;
using Dcli.Internal.Scrollback;
using Xunit;

namespace Dcli.Tests;

/// <summary>
/// Behavioural tests for fix-live-block-overflow (GitHub issue #14): an open
/// <see cref="LiveBlock"/> is never committed by overflow, the live window shows its newest rows,
/// later updates land, and the two safety valves release an abandoned block.
/// </summary>
/// <remarks>
/// Widths are chosen so plain text wraps into predictable fixed-width rows: at 5 columns,
/// <c>"0123456789ABCDEFGHIJ"</c> renders as <c>01234 / 56789 / ABCDE / FGHIJ</c>.
/// </remarks>
public sealed class LiveBlockOverflowTests
{
    private const string _fourRows = "0123456789ABCDEFGHIJ";

    private static RenderModel MakeModel(int cols, int rows) =>
        new(new FixedSizeSource(cols, rows));

    private static Line PlainLine(string text) => new([new Segment(text)]);

    private static List<string> Texts(IEnumerable<Line> rows) =>
        [.. rows.Select(r => string.Concat(r.Segments.Select(s => s.Text)))];

    private sealed class FixedSizeSource(int cols, int rows) : ITerminalSizeSource
    {
        public (int Columns, int Rows) GetSize() => (cols, rows);
    }

    // ─── 2.1: open block taller than the window ──────────────────────────────

    [Fact]
    public void OpenBlockTallerThanWindowStaysLiveAndShowsNewestRows()
    {
        RenderModel model = MakeModel(cols: 5, rows: 3);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText(_fourRows);
        sm.PrePaint(model);

        Assert.Empty(model.NewlyCommittedRows);
        Assert.Equal(["56789", "ABCDE", "FGHIJ"], Texts(model.LiveWindowRows));
        Assert.False(block.IsCommitted);
    }

    // ─── 2.2: neighbours of an open block ────────────────────────────────────

    [Fact]
    public void ObjectsInFrontOfOpenBlockStillCommitOnOverflow()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();

        sm.Append(new TextBlock(PlainLine("A")), model);
        sm.Append(new TextBlock(PlainLine("B")), model);
        LiveBlock block = sm.BeginLive(model);
        block.SetContent([PlainLine("x"), PlainLine("y")]);
        sm.PrePaint(model);

        Assert.Equal(["A"], Texts(model.NewlyCommittedRows));
        Assert.Equal(["B", "x", "y"], Texts(model.LiveWindowRows));
    }

    [Fact]
    public void ObjectsAfterOpenBlockStayBehindIt()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.SetContent([PlainLine("w"), PlainLine("x"), PlainLine("y"), PlainLine("z")]);
        sm.Append(new TextBlock(PlainLine("after")), model);
        sm.PrePaint(model);

        Assert.Empty(model.NewlyCommittedRows);
        Assert.Equal(["y", "z", "after"], Texts(model.LiveWindowRows));
        Assert.False(block.IsCommitted);
    }

    [Fact]
    public void ZeroHeightWindowKeepsOpenBlockAndShowsNoRows()
    {
        RenderModel model = MakeModel(cols: 80, rows: 0);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText("kept");
        sm.PrePaint(model);

        Assert.Empty(model.LiveWindowRows);
        Assert.Empty(model.NewlyCommittedRows);
        Assert.False(block.IsCommitted);

        sm.ClearCommitted(model);
        sm.CommitLiveBlock(block, model);
        sm.PrePaint(model);

        Assert.Equal(["kept"], Texts(model.NewlyCommittedRows));
    }

    // ─── 2.3: updates after overflow ─────────────────────────────────────────

    [Fact]
    public void AppendAfterOverflowAppearsAtBottomOfWindow()
    {
        RenderModel model = MakeModel(cols: 5, rows: 3);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText(_fourRows);
        sm.PrePaint(model);
        sm.ClearCommitted(model);

        block.AppendText("KLMNO");
        sm.PrePaint(model);

        Assert.Empty(model.NewlyCommittedRows);
        Assert.Equal(["ABCDE", "FGHIJ", "KLMNO"], Texts(model.LiveWindowRows));
    }

    [Fact]
    public void SetContentAfterOverflowShowsReplacementNewestRows()
    {
        RenderModel model = MakeModel(cols: 5, rows: 3);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText(_fourRows);
        sm.PrePaint(model);
        sm.ClearCommitted(model);

        block.SetContent([PlainLine("r1"), PlainLine("r2"), PlainLine("r3"), PlainLine("r4"), PlainLine("r5")]);
        sm.PrePaint(model);

        Assert.Empty(model.NewlyCommittedRows);
        Assert.Equal(["r3", "r4", "r5"], Texts(model.LiveWindowRows));
    }

    [Fact]
    public void CommitAfterOverflowEmitsEveryRowExactlyOnceInOrder()
    {
        RenderModel model = MakeModel(cols: 5, rows: 3);
        ScrollbackModel sm = new();
        List<string> emitted = [];

        void Frame()
        {
            sm.PrePaint(model);
            emitted.AddRange(Texts(model.NewlyCommittedRows));
            sm.ClearCommitted(model);
        }

        sm.Append(new TextBlock(PlainLine("pre")), model);
        LiveBlock block = sm.BeginLive(model);
        block.AppendText(_fourRows);
        Frame();
        block.AppendText("KLMNO");
        Frame();
        sm.CommitLiveBlock(block, model);
        Frame();
        Frame();

        Assert.Equal(["pre", "01234", "56789", "ABCDE", "FGHIJ", "KLMNO"], emitted);
        Assert.Empty(model.LiveWindowRows);
    }

    [Fact]
    public void CommitAfterOverflowEmitsReplacementNotAppendedText()
    {
        RenderModel model = MakeModel(cols: 5, rows: 3);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText(_fourRows);
        sm.PrePaint(model);
        sm.ClearCommitted(model);

        block.SetContent([PlainLine("r1"), PlainLine("r2"), PlainLine("r3"), PlainLine("r4")]);
        sm.CommitLiveBlock(block, model);
        sm.PrePaint(model);

        Assert.Equal(["r1", "r2", "r3", "r4"], Texts(model.NewlyCommittedRows));
    }

    // ─── 2.4: pressure valve ─────────────────────────────────────────────────

    [Fact]
    public void AbandonedBlockIsCommittedWhenContentBehindFillsWindow()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText("abandoned");
        sm.Append(new TextBlock(PlainLine("L1")), model);
        sm.Append(new TextBlock(PlainLine("L2")), model);
        sm.Append(new TextBlock(PlainLine("L3")), model);
        sm.PrePaint(model);

        Assert.True(block.IsCommitted);
        Assert.Equal(["abandoned"], Texts(model.NewlyCommittedRows));
        Assert.Equal(["L1", "L2", "L3"], Texts(model.LiveWindowRows));

        sm.ClearCommitted(model);
        sm.Append(new TextBlock(PlainLine("L4")), model);
        sm.PrePaint(model);

        Assert.Equal(["L1"], Texts(model.NewlyCommittedRows));
        Assert.Equal(["L2", "L3", "L4"], Texts(model.LiveWindowRows));
    }

    [Fact]
    public void HandleIsInertAfterPressureValveCommit()
    {
        RenderModel model = MakeModel(cols: 80, rows: 2);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText("abandoned");
        sm.Append(new TextBlock(PlainLine("L1")), model);
        sm.Append(new TextBlock(PlainLine("L2")), model);
        sm.PrePaint(model);
        Assert.True(block.IsCommitted);

        block.AppendText(" more");
        block.SetContent([PlainLine("replaced")]);

        Assert.Equal(["abandoned"], Texts(block.Render(80)));
    }

    [Fact]
    public void FewerRowsBehindThanWindowLeavesBlockOpen()
    {
        RenderModel model = MakeModel(cols: 5, rows: 3);
        ScrollbackModel sm = new();

        LiveBlock block = sm.BeginLive(model);
        block.AppendText(_fourRows);
        sm.Append(new TextBlock(PlainLine("L1")), model);
        sm.Append(new TextBlock(PlainLine("L2")), model);
        sm.PrePaint(model);

        Assert.False(block.IsCommitted);
        Assert.Empty(model.NewlyCommittedRows);
        Assert.Equal(["FGHIJ", "L1", "L2"], Texts(model.LiveWindowRows));
    }

    // ─── 2.5: a new live block commits earlier open ones ─────────────────────

    [Fact]
    public void BeginLiveCommitsEarlierOpenBlock()
    {
        RenderModel model = MakeModel(cols: 80, rows: 10);
        ScrollbackModel sm = new();

        LiveBlock first = sm.BeginLive(model);
        first.AppendText("first");
        LiveBlock second = sm.BeginLive(model);
        second.AppendText("second");
        sm.PrePaint(model);

        Assert.True(first.IsCommitted);
        Assert.False(second.IsCommitted);
        Assert.Equal(["first"], Texts(model.NewlyCommittedRows));
        Assert.Equal(["second"], Texts(model.LiveWindowRows));

        first.AppendText(" late");
        Assert.Equal(["first"], Texts(first.Render(80)));
    }

    [Fact]
    public void InsertLiveBlockCommitsEveryEarlierOpenBlockInOrder()
    {
        RenderModel model = MakeModel(cols: 80, rows: 10);
        ScrollbackModel sm = new();

        LiveBlock a = new();
        LiveBlock b = new();
        LiveBlock c = new();
        sm.InsertLiveBlock(a, model);
        a.AppendText("a");
        sm.Append(new TextBlock(PlainLine("between")), model);
        sm.InsertLiveBlock(b, model);
        b.AppendText("b");
        sm.InsertLiveBlock(c, model);
        c.AppendText("c");
        sm.PrePaint(model);

        Assert.True(a.IsCommitted);
        Assert.True(b.IsCommitted);
        Assert.False(c.IsCommitted);
        // Only the front committed block sweeps immediately; the rest keep their order.
        Assert.Equal(["a"], Texts(model.NewlyCommittedRows));
        Assert.Equal(["between", "b", "c"], Texts(model.LiveWindowRows));
    }
}
