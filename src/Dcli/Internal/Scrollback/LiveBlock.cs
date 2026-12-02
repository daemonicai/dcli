using System.Text;

namespace Dcli.Internal.Scrollback;

/// <summary>
/// A mutable line-object whose content grows via <see cref="AppendText"/> or is replaced
/// wholesale by <see cref="SetContent"/>, and is frozen by <see cref="Commit"/>.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Thread discipline:</strong> all methods are called exclusively on the render loop
/// thread (via <see cref="RenderLoop.ILoopCommand"/> apply). No synchronization is required.
/// </para>
/// <para>
/// While live the block renders its current accumulated text. While it is open (not committed)
/// it is never committed by overflow: a block taller than the live window is clipped to its
/// newest rows instead. After <see cref="Commit"/> the object drains from the live list like any
/// other content, emitting its full final rows once, and may then be dropped.
/// </para>
/// <para>
/// A committed block that has not been replaced still renders its accumulated text; a block
/// on which <see cref="SetContent"/> was called renders the replacement lines.
/// </para>
/// </remarks>
internal sealed class LiveBlock : ILineObject
{
    // When _replacedLines is non-null, Render() uses those instead of _text.
    private readonly StringBuilder _text = new();
    private IReadOnlyList<Line>? _replacedLines;

    // Render cache for appended text. Lines ended by a '\n' never change, so their wrapped rows
    // are kept for the width they were wrapped at; each frame only re-wraps the growing last
    // line. Without this, a long open block re-wrapped its whole text every frame.
    private readonly List<Line> _finishedRows = [];
    private int _finishedLength;
    private int _finishedLineCount;
    private int _cachedWidth = -1;

    /// <summary>Whether <see cref="Commit"/> has been called.</summary>
    internal bool IsCommitted { get; private set; }

    /// <summary>
    /// Appends <paramref name="text"/> to the live tail.
    /// Ignored after commit (no-op; guards against out-of-order commands).
    /// </summary>
    internal void AppendText(string text)
    {
        if (IsCommitted || text.Length == 0)
            return;

        // SetContent replaces wholesale; subsequent AppendText is not meaningful.
        // Honour the contract: once replaced, appends are discarded.
        if (_replacedLines is not null)
            return;

        _text.Append(text);
    }

    /// <summary>
    /// Replaces the entire content with <paramref name="lines"/>.
    /// After this call <see cref="AppendText"/> is a no-op.
    /// Ignored after commit.
    /// </summary>
    internal void SetContent(IReadOnlyList<Line> lines)
    {
        if (IsCommitted)
            return;

        ArgumentNullException.ThrowIfNull(lines);
        _replacedLines = lines;
        ResetCache(-1);
    }

    /// <summary>
    /// Marks the block as committed. The caller (<see cref="ScrollbackModel"/>) is
    /// responsible for removing it from the live list and emitting its rendered rows.
    /// </summary>
    internal void Commit() => IsCommitted = true;

    /// <inheritdoc/>
    public IReadOnlyList<Line> Render(int width)
    {
        if (_replacedLines is not null)
        {
            if (_replacedLines.Count == 0)
                return [new Line(Array.Empty<Segment>())];

            List<Line> result = [];
            foreach (Line logicalLine in _replacedLines)
                result.AddRange(LineWrapper.Wrap(logicalLine, width));
            return result;
        }

        // Lines are split at render time, not append time, so a "\r\n" or "\n" that arrives
        // across two appends breaks exactly as it would in one. Any other control characters are
        // still neutralised by the Segment constructor.
        if (width != _cachedWidth)
            ResetCache(width);

        // Move newly finished lines (those now ended by a '\n') into the cache.
        string pending = _text.ToString(_finishedLength, _text.Length - _finishedLength);
        int start = 0;
        int newline;
        while ((newline = pending.IndexOf('\n', start)) >= 0)
        {
            _finishedRows.AddRange(WrapPiece(pending[start..newline], width));
            _finishedLineCount++;
            start = newline + 1;
        }

        _finishedLength += start;
        string tail = pending[start..];

        // A trailing '\n' ends the last line; it does not start an empty one.
        if (tail.TrimEnd('\r').Length == 0 && _finishedLineCount > 0)
            return [.. _finishedRows];

        return [.. _finishedRows, .. WrapPiece(tail, width)];
    }

    private void ResetCache(int width)
    {
        _finishedRows.Clear();
        _finishedLength = 0;
        _finishedLineCount = 0;
        _cachedWidth = width;
    }

    private static IReadOnlyList<Line> WrapPiece(string piece, int width)
    {
        string text = piece.TrimEnd('\r');
        Line line = text.Length == 0
            ? new Line(Array.Empty<Segment>())
            : new Line([new Segment(text)]);
        return LineWrapper.Wrap(line, width);
    }
}
