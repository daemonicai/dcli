using Dcli.Internal.RenderLoop;

namespace Dcli.Testing.Internal;

/// <summary>
/// An in-memory <see cref="IOutputSink"/> for headless tests.
/// Captures the most-recently painted <see cref="RenderModel"/> and counts paint calls.
/// </summary>
internal sealed class InMemoryOutputSink : IOutputSink
{
    private volatile RenderModel? _lastModel;
    private int _paintCount;
    private readonly Lock _committedLock = new();
    private readonly List<Line> _committedRows = [];

    /// <summary>The most-recently painted model, or <see langword="null"/> before the first paint.</summary>
    internal RenderModel? LastModel => _lastModel;

    /// <summary>Total number of <see cref="Paint"/> calls received.</summary>
    internal int PaintCount => Volatile.Read(ref _paintCount);

    /// <summary>
    /// Every row committed to scrollback since start, in emission order — what a real terminal's
    /// native scrollback would hold. <see cref="RenderModel.NewlyCommittedRows"/> is cleared after
    /// each paint, so this is the only place multi-frame commits can be asserted.
    /// </summary>
    /// <remarks>
    /// Grows for the life of the harness and is never trimmed, and each read copies the whole
    /// list. Fine for tests; avoid reading it in a loop over a long-running headless session.
    /// </remarks>
    internal IReadOnlyList<Line> CommittedRows
    {
        get
        {
            lock (_committedLock)
                return [.. _committedRows];
        }
    }

    /// <inheritdoc/>
    public void Paint(RenderModel model)
    {
        lock (_committedLock)
            _committedRows.AddRange(model.NewlyCommittedRows);

        _lastModel = model;
        Interlocked.Increment(ref _paintCount);
    }

    /// <inheritdoc/>
    /// <remarks>No-op: headless tests do not write to a real terminal.</remarks>
    public void EmitRestoreSequence() { }
}
