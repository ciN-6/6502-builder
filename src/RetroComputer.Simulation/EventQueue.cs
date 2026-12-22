namespace RetroComputer.Simulation;

/// <summary>
/// Scheduled events, earliest first and, at equal time, in the order they were scheduled. A binary heap
/// of structs: it allocates only when it grows past the capacity reserved at compilation.
/// </summary>
internal sealed class EventQueue
{
    private ScheduledEvent[] _heap = new ScheduledEvent[256];
    private int _count;
    private long _nextSequence;

    public int Count => _count;

    /// <summary>Makes room for at least <paramref name="capacity"/> pending events.</summary>
    public void EnsureCapacity(int capacity)
    {
        if (capacity > _heap.Length)
            Array.Resize(ref _heap, capacity);
    }

    public void Enqueue(long time, PartSlot part, int generation, int eventId)
    {
        if (_count == _heap.Length)
            Array.Resize(ref _heap, _heap.Length * 2);

        var item = new ScheduledEvent(time, _nextSequence++, part, generation, eventId);
        var index = _count++;
        while (index > 0)
        {
            var parent = (index - 1) / 2;
            if (!Before(item, _heap[parent])) break;
            _heap[index] = _heap[parent];
            index = parent;
        }
        _heap[index] = item;
    }

    /// <summary>Whether an event is due before <paramref name="time"/>, not at it.</summary>
    public bool HasDueBefore(long time) => _count > 0 && _heap[0].Time < time;

    /// <summary>Takes out the earliest event if it is due at or before <paramref name="time"/>.</summary>
    public bool TryDequeueDue(long time, out ScheduledEvent due)
    {
        if (_count == 0 || _heap[0].Time > time)
        {
            due = default;
            return false;
        }

        due = _heap[0];
        var last = _heap[--_count];
        _heap[_count] = default;
        var index = 0;
        while (true)
        {
            var child = 2 * index + 1;
            if (child >= _count) break;
            if (child + 1 < _count && Before(_heap[child + 1], _heap[child])) child++;
            if (!Before(_heap[child], last)) break;
            _heap[index] = _heap[child];
            index = child;
        }
        if (_count > 0)
            _heap[index] = last;
        return true;
    }

    private static bool Before(in ScheduledEvent a, in ScheduledEvent b) =>
        a.Time < b.Time || (a.Time == b.Time && a.Sequence < b.Sequence);
}

/// <summary>
/// An event a part scheduled. <see cref="Generation"/> is the part's generation when it scheduled it:
/// an event of a part since removed or switched off and on again is not delivered.
/// </summary>
internal readonly record struct ScheduledEvent(long Time, long Sequence, PartSlot Part, int Generation, int EventId);
