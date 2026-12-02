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
    public void TrailingNewlineEndsWithAnEmptyRow()
    {
        LiveBlock block = new();
        block.AppendText("first\n");

        Assert.Equal(["first", ""], Rendered(block));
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
