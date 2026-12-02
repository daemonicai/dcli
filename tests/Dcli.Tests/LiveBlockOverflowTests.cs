using Dcli.Internal.RenderLoop;
using Dcli.Internal.Scrollback;
using Xunit;

namespace Dcli.Tests;

/// <summary>
/// Behavioural tests for fix-live-block-overflow (GitHub issue #14): an open
/// <see cref="LiveBlock"/> is never committed by overflow, the live window shows its newest rows,
/// later updates land, only the consumer commits an open block, and an oversized collapsible
/// reprint never lands in scrollback above an open block.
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

    // ─── 5.1: no safety valves — only the consumer commits ───────────────────

    [Fact]
    public void UncommittedBlockHoldsBackLaterOutputUntilItCommits()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();
        List<string> emitted = [];

        void Frame()
        {
            sm.PrePaint(model);
            emitted.AddRange(Texts(model.NewlyCommittedRows));
            sm.ClearCommitted(model);
        }

        LiveBlock block = sm.BeginLive(model);
        block.AppendText("open");
        for (int i = 1; i <= 5; i++)
            sm.Append(new TextBlock(PlainLine($"L{i}")), model);
        Frame();

        Assert.False(block.IsCommitted);
        Assert.Empty(emitted);
        Assert.Equal(["L3", "L4", "L5"], Texts(model.LiveWindowRows));

        block.AppendText(" still");
        sm.CommitLiveBlock(block, model);
        Frame();

        Assert.Equal(["open still", "L1", "L2"], emitted);
        Assert.Equal(["L3", "L4", "L5"], Texts(model.LiveWindowRows));
    }

    [Fact]
    public void BeginLiveLeavesEarlierOpenBlocksOpen()
    {
        RenderModel model = MakeModel(cols: 80, rows: 10);
        ScrollbackModel sm = new();

        LiveBlock parent = sm.BeginLive(model);
        parent.AppendText("parent");
        LiveBlock child = sm.BeginLive(model);
        child.AppendText("child");
        parent.AppendText(" more");
        sm.PrePaint(model);

        Assert.False(parent.IsCommitted);
        Assert.False(child.IsCommitted);
        Assert.Empty(model.NewlyCommittedRows);
        Assert.Equal(["parent more", "child"], Texts(model.LiveWindowRows));
    }

    [Fact]
    public void ConcurrentBlocksBothKeepUpdatesWhenBehindContentOverflows()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();
        List<string> emitted = [];

        void Frame()
        {
            sm.PrePaint(model);
            emitted.AddRange(Texts(model.NewlyCommittedRows));
            sm.ClearCommitted(model);
        }

        LiveBlock parent = sm.BeginLive(model);
        parent.AppendText("p1");
        LiveBlock child = sm.BeginLive(model);
        child.SetContent([PlainLine("c1"), PlainLine("c2"), PlainLine("c3"), PlainLine("c4")]);
        Frame();

        parent.AppendText(" p2");
        sm.CommitLiveBlock(child, model);
        Frame();
        Assert.Empty(emitted);

        sm.CommitLiveBlock(parent, model);
        Frame();

        Assert.Equal(["p1 p2", "c1", "c2", "c3", "c4"], emitted);
    }

    // ─── 6.3: oversized collapsible reprint behind an open block ─────────────

    [Fact]
    public void OversizedReprintBehindOpenBlockWaitsForItAndKeepsOrder()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();
        List<string> emitted = [];

        void Frame()
        {
            sm.PrePaint(model);
            emitted.AddRange(Texts(model.NewlyCommittedRows));
            sm.ClearCommitted(model);
        }

        LiveBlock reply = sm.BeginLive(model);
        reply.AppendText("reply");
        Collapsible tool = sm.BeginCollapsible(
            PlainLine("tool"), [PlainLine("h1"), PlainLine("h2"), PlainLine("h3")], model);
        Frame();

        sm.ExpandCollapsible(tool, model);
        Frame();
        Assert.Empty(emitted);
        Assert.Equal(ReprintState.Pending, tool.Reprint);

        reply.AppendText(" more");
        sm.CommitLiveBlock(reply, model);
        Frame();

        Assert.Equal(["reply more", "h1", "h2", "h3"], emitted);
        Assert.Equal(ReprintState.Done, tool.Reprint);
        Assert.Equal(["tool"], Texts(model.LiveWindowRows));
    }

    [Fact]
    public void DeferredReprintIgnoresFurtherExpandAndAppend()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();
        List<string> emitted = [];

        LiveBlock reply = sm.BeginLive(model);
        reply.AppendText("reply");
        Collapsible tool = sm.BeginCollapsible(
            PlainLine("tool"), [PlainLine("h1"), PlainLine("h2"), PlainLine("h3")], model);

        sm.ExpandCollapsible(tool, model);
        sm.ExpandCollapsible(tool, model);
        sm.AppendToCollapsible(tool, PlainLine("late"), model);
        sm.CommitLiveBlock(reply, model);
        sm.PrePaint(model);
        emitted.AddRange(Texts(model.NewlyCommittedRows));

        Assert.Equal(["reply", "h1", "h2", "h3"], emitted);
    }

    [Fact]
    public void SecondExpandAfterOversizedReprintDoesNotReprint()
    {
        RenderModel model = MakeModel(cols: 80, rows: 3);
        ScrollbackModel sm = new();

        Collapsible tool = sm.BeginCollapsible(
            PlainLine("tool"), [PlainLine("h1"), PlainLine("h2"), PlainLine("h3")], model);
        sm.ExpandCollapsible(tool, model);
        sm.PrePaint(model);
        Assert.Equal(["h1", "h2", "h3"], Texts(model.NewlyCommittedRows));
        sm.ClearCommitted(model);

        sm.ExpandCollapsible(tool, model);
        sm.PrePaint(model);

        Assert.Empty(model.NewlyCommittedRows);
    }

    [Fact]
    public void DeferredCollapsibleCommittedByOverflowStillReprintsAfterItsSummary()
    {
        RenderModel model = MakeModel(cols: 80, rows: 2);
        ScrollbackModel sm = new();
        List<string> emitted = [];

        LiveBlock reply = sm.BeginLive(model);
        reply.AppendText("reply");
        Collapsible tool = sm.BeginCollapsible(
            PlainLine("tool"), [PlainLine("h1"), PlainLine("h2"), PlainLine("h3")], model);
        sm.ExpandCollapsible(tool, model);
        sm.Append(new TextBlock(PlainLine("A")), model);
        sm.Append(new TextBlock(PlainLine("B")), model);

        sm.CommitLiveBlock(reply, model);
        sm.PrePaint(model);
        emitted.AddRange(Texts(model.NewlyCommittedRows));

        Assert.Equal(["reply", "tool", "h1", "h2", "h3"], emitted);
        Assert.Equal(["A", "B"], Texts(model.LiveWindowRows));
    }
}
