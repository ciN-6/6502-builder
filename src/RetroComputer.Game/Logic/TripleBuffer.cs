namespace RetroComputer.Game.Logic;

/// <summary>
/// Three buffers between one writer and one reader, with no lock: the writer fills its own and publishes
/// it by swapping it with the middle one (<see cref="Interlocked.Exchange(ref int, int)"/>); the reader
/// takes the middle one, if fresh, by swapping it with its own. Neither ever sees the other's buffer, so a
/// buffer read is never torn, and the reader always gets the latest complete one.
/// </summary>
internal sealed class TripleBuffer<T> where T : class
{
    private const int Fresh = 4;
    private const int IndexMask = 3;

    private readonly T[] _buffers;
    private int _back;
    private int _middle = 1;
    private int _front = 2;

    public TripleBuffer(Func<T> create) => _buffers = [create(), create(), create()];

    /// <summary>The writer's buffer, to fill before <see cref="Publish"/>.</summary>
    public T WriteBuffer => _buffers[_back];

    /// <summary>Hands the writer's buffer to the reader and takes another to fill next.</summary>
    public void Publish() => _back = Interlocked.Exchange(ref _middle, _back | Fresh) & IndexMask;

    /// <summary>Takes the latest buffer published, if one was since the last call.</summary>
    public bool TryRead(out T value)
    {
        if ((Volatile.Read(ref _middle) & Fresh) == 0)
        {
            value = default!;
            return false;
        }

        _front = Interlocked.Exchange(ref _middle, _front) & IndexMask;
        value = _buffers[_front];
        return true;
    }
}
