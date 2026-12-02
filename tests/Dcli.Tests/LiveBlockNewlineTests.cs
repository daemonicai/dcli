using Dcli.Internal.Scrollback;
using Xunit;

namespace Dcli.Tests;

/// <summary>
/// fix-live-block-overflow §3: <see cref="LiveBlock.AppendText"/> treats <c>\n</c> and
/// <c>\r\n</c> as line breaks; every other control character stays sanitized.
/// </summary>
public sealed class LiveBlockNewlineTests
{
    private static List<string> Rendered(LiveBlock block, int width = 80) =>
        [.. block.Render(width).Select(r => string.Concat(r.Segments.Select(s => s.Text)))];

    [Fact]
    public void NewlineStartsANewRow()
    {
        LiveBlock block = new();
        block.AppendText("first\nsecond");

        Assert.Equal(["first", "second"], Rendered(block));
    }

    [Fact]
    public void BreakSplitAcrossAppendsMatchesSingleAppend()
    {
        LiveBlock split = new();
        split.AppendText("first");
        split.AppendText("\n");
        split.AppendText("second");

        LiveBlock whole = new();
        whole.AppendText("first\nsecond");

        Assert.Equal(Rendered(whole), Rendered(split));
    }

    [Fact]
    public void CrlfIsOneBreak()
    {
        LiveBlock block = new();
        block.AppendText("first\r\nsecond");

        Assert.Equal(["first", "second"], Rendered(block));
    }

    [Fact]
    public void CrlfSplitAcrossAppendsIsOneBreak()
    {
        LiveBlock block = new();
        block.AppendText("first\r");
        block.AppendText("\nsecond");

        Assert.Equal(["first", "second"], Rendered(block));
    }

    [Fact]
    public void TrailingNewlineAddsNoBlankRow()
    {
        LiveBlock block = new();
        block.AppendText("first\n");

        Assert.Equal(["first"], Rendered(block));

        block.AppendText("second\r\n");
        Assert.Equal(["first", "second"], Rendered(block));
    }

    [Fact]
    public void DoubleTrailingNewlineKeepsOneBlankRow()
    {
        LiveBlock block = new();
        block.AppendText("first\n\n");

        Assert.Equal(["first", ""], Rendered(block));
    }

    [Fact]
    public void EveryTrailingCarriageReturnIsTrimmed()
    {
        LiveBlock block = new();
        block.AppendText("done\r\r\nnext");

        Assert.Equal(["done", "next"], Rendered(block));
    }

    // ─── 6.1: render cache ───────────────────────────────────────────────────

    [Fact]
    public void IncrementalRenderMatchesFreshRender()
    {
        string[] chunks = ["alpha be", "ta\ngam", "ma delta\r", "\n", "\nepsilon ", "zeta eta theta\nio", "ta"];
        LiveBlock incremental = new();
        LiveBlock fresh = new();

        foreach (string chunk in chunks)
        {
            incremental.AppendText(chunk);
            _ = incremental.Render(6);
        }

        fresh.AppendText(string.Concat(chunks));

        Assert.Equal(Rendered(fresh, width: 6), Rendered(incremental, width: 6));
    }

    [Fact]
    public void WidthChangeRewrapsCachedLines()
    {
        LiveBlock block = new();
        block.AppendText("0123456789\nab");
        _ = block.Render(5);

        Assert.Equal(["0123", "4567", "89", "ab"], Rendered(block, width: 4));
        Assert.Equal(["01234", "56789", "ab"], Rendered(block, width: 5));
    }

    [Fact]
    public void SetContentAfterCachedRenderShowsReplacement()
    {
        LiveBlock block = new();
        block.AppendText("cached\nlines\n");
        _ = block.Render(80);

        block.SetContent([new Line([new Segment("replacement")])]);

        Assert.Equal(["replacement"], Rendered(block));
    }

    [Fact]
    public void BlankLineBetweenParagraphsIsKept()
    {
        LiveBlock block = new();
        block.AppendText("one\n\ntwo");

        Assert.Equal(["one", "", "two"], Rendered(block));
    }

    [Fact]
    public void EachLineWrapsIndependently()
    {
        LiveBlock block = new();
        block.AppendText("0123456789\nab");

        Assert.Equal(["01234", "56789", "ab"], Rendered(block, width: 5));
    }

    [Fact]
    public void OtherControlCharactersAreStillSanitized()
    {
        LiveBlock block = new();
        block.AppendText("red\u001B[31m\tok\nnext\u0007line");

        List<string> rows = Rendered(block);

        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.DoesNotContain(row, c => char.IsControl(c)));
        Assert.Contains("ok", rows[0], StringComparison.Ordinal);
        Assert.StartsWith("next", rows[1], StringComparison.Ordinal);
    }
}
