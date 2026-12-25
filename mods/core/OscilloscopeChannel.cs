using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// One channel of the <see cref="Oscilloscope"/>: the level its probe reads, the edges that led to it, and what is drawn of
/// them in columns. Fast time bases keep the last edges and draw them when a capture ends; slow ones, whose column is far
/// longer than an edge, mark each edge into its column once the next one comes or the capture ends, peaks included, so no
/// pulse is lost. Both read the same signal, the sum of the edges' responses, so a maximum is the same at every time base.
/// Everything is made once.
/// </summary>
internal sealed class OscilloscopeChannel
{
    /// <summary>
    /// How many edges are kept, and how many columns of a slow time base. A fast one draws from the edges alone: they must
    /// cover its longest screen, 500 µs, of a 1 MHz line that bounces, six edges a cycle.
    /// </summary>
    private const int Edges = 4096, Columns = 1000;

    /// <summary>How many instants after an edge the signal is looked at, an eighth of its rise apart.</summary>
    private const int Instants = 64;

    private readonly Edge[] _edges = new Edge[Edges];
    private int _first, _count;

    private readonly StepResponse[] _responses = [new(), new(), new(), new()];
    private int _nextResponse;

    private readonly double[] _low = new double[Columns], _high = new double[Columns];
    private double _columnNanoseconds;   // 0 while the time base is a fast one
    private long _column;

    /// <summary>The voltage it reads once settled.</summary>
    public double Level { get; private set; }

    /// <summary>The response of an edge of this shape, kept among the last four used.</summary>
    public StepResponse Response(in EdgeShape shape, double spanMils, double bandwidthMegahertz)
    {
        foreach (var each in _responses)
        {
            if (each.Is(shape, spanMils, bandwidthMegahertz)) return each;
        }
        var response = _responses[_nextResponse];
        _nextResponse = (_nextResponse + 1) % _responses.Length;
        response.Build(shape, spanMils, bandwidthMegahertz);
        return response;
    }

    /// <summary>Switched on: it reads nothing yet and remembers nothing.</summary>
    public void Clear()
    {
        (_first, _count, Level) = (0, 0, 0);
        _columnNanoseconds = 0;
    }

    /// <summary>A time base was chosen: the columns of a slow one start over from the level read; 0 for a fast one.</summary>
    public void UseColumns(double columnNanoseconds, long now)
    {
        _columnNanoseconds = columnNanoseconds;
        if (columnNanoseconds == 0) return;
        _column = (long)(now / columnNanoseconds);
        Array.Fill(_low, Level);
        Array.Fill(_high, Level);
    }

    /// <summary>The level changes, along the response given, from the instant the edge started.</summary>
    public void Change(long time, double volts, StepResponse response)
    {
        if (_count == Edges)
        {
            _first = (_first + 1) % Edges;
            _count--;
        }
        if (_columnNanoseconds > 0)
        {
            MarkLastEdge(time);
            FillTo((long)(time / _columnNanoseconds));
        }
        _edges[(_first + _count) % Edges] = new Edge(time, Level, volts, response);
        _count++;
        Level = volts;
    }

    /// <summary>Marks into the slow time base's columns what the last edge did, up to an instant.</summary>
    private void MarkLastEdge(double until)
    {
        if (_count == 0) return;
        ref readonly var edge = ref At(_count - 1);
        if (until <= edge.Time) return;

        var response = edge.Response;
        var over = edge.Time + response.DurationNanoseconds;
        var settled = SettledBefore(edge.Time);
        if (over <= until && AreOver(settled, _count - 1, edge.Time))
        {
            // Nothing else moves while it does: its response's own extremes are the signal's, at no cost.
            var swing = edge.To - edge.From;
            Mark(edge.Time, edge.From);
            Mark(edge.Time, edge.To);
            Mark(edge.Time, edge.From + swing * response.Peak);
            Mark(edge.Time, edge.From + swing * response.Trough);
            return;
        }

        for (var k = 0; k < Instants + 2; k++)
        {
            var time = edge.Time + Instant(response, k);
            if (time < until)
                Mark(time, Value(time, settled));
        }
        if (until < over)
            Mark(until, Value(until, settled));
    }

    /// <summary>Whether every edge of a range, whatever its response's length, is over at an instant.</summary>
    private bool AreOver(int from, int to, double time)
    {
        for (var i = from; i < to; i++)
        {
            if (At(i).Time + At(i).Response.DurationNanoseconds > time) return false;
        }
        return true;
    }

    /// <summary>The instants after an edge to look at, the signal turning there: evenly, then where its own response does.</summary>
    private static double Instant(StepResponse response, int index)
    {
        if (index >= Instants)
            return index == Instants ? response.PeakAt : response.TroughAt;
        var apart = response.RiseNanoseconds > 0 ? response.RiseNanoseconds / 8 : response.DurationNanoseconds / Instants;
        return index * apart;
    }

    private void Mark(double time, double volts)
    {
        var column = (long)(time / _columnNanoseconds);
        FillTo(column);
        if (column <= _column - Columns) return;
        var index = (int)(column % Columns);
        _low[index] = Math.Min(_low[index], volts);
        _high[index] = Math.Max(_high[index], volts);
    }

    /// <summary>The columns since the last one written start from what the signal was as each began.</summary>
    private void FillTo(long column)
    {
        if (column <= _column) return;
        var over = _count == 0 ? double.MinValue : At(_count - 1).Time + Longest();
        for (var c = Math.Max(_column + 1, column - Columns + 1); c <= column; c++)
        {
            var start = c * _columnNanoseconds;
            _low[c % Columns] = _high[c % Columns] = start >= over ? Level : Value(start, SettledBefore(start));
        }
        _column = column;
    }

    private double Longest()
    {
        var longest = 0.0;
        foreach (var each in _responses)
            longest = Math.Max(longest, each.DurationNanoseconds);
        return longest;
    }

    /// <summary>How many of the oldest edges are surely over at an instant, looking back from the newest.</summary>
    private int SettledBefore(double time)
    {
        var longest = Longest();
        var settled = _count;
        while (settled > 0 && At(settled - 1).Time + longest > time)
            settled--;
        return settled;
    }

    /// <summary>
    /// The lowest and highest voltage in each of the columns from <paramref name="start"/>, each
    /// <paramref name="columnNanoseconds"/> long.
    /// </summary>
    public void Render(double start, double columnNanoseconds, Span<double> low, Span<double> high)
    {
        if (_columnNanoseconds > 0)
        {
            var first = (long)Math.Floor(start / columnNanoseconds);
            MarkLastEdge(start + low.Length * columnNanoseconds);
            FillTo(first + low.Length - 1);
            for (var k = 0; k < low.Length; k++)
            {
                var column = first + k;
                var kept = column >= 0 && column > _column - Columns;
                low[k] = kept ? _low[column % Columns] : 0;
                high[k] = kept ? _high[column % Columns] : 0;
            }
            return;
        }

        var longest = Longest();
        var settled = 0;   // the edges before this one are over, whatever their response
        for (var k = 0; k < low.Length; k++)
        {
            var from = start + k * columnNanoseconds;
            var to = from + columnNanoseconds;
            while (settled < _count && At(settled).Time + longest <= from)
                settled++;

            var (least, most) = (double.MaxValue, double.MinValue);
            const int Samples = 4;
            for (var s = 0; s <= Samples; s++)
                Take(Value(from + s * columnNanoseconds / Samples, settled), ref least, ref most);

            // The instants after each edge, where the signal turns, which the samples may step over.
            for (var i = settled; i < _count && At(i).Time < to; i++)
            {
                ref readonly var edge = ref At(i);
                for (var j = 0; j < Instants + 2; j++)
                    TakeWithin(edge.Time + Instant(edge.Response, j), from, to, settled, ref least, ref most);
            }
            low[k] = least;
            high[k] = most;
        }
    }

    private void TakeWithin(double time, double from, double to, int settled, ref double least, ref double most)
    {
        if (time >= from && time < to)
            Take(Value(time, settled), ref least, ref most);
    }

    private static void Take(double value, ref double least, ref double most)
    {
        least = Math.Min(least, value);
        most = Math.Max(most, value);
    }

    private double Value(double time, int settled)
    {
        var value = settled < _count ? At(settled).From : Level;
        for (var i = settled; i < _count && At(i).Time <= time; i++)
        {
            ref readonly var edge = ref At(i);
            value += (edge.To - edge.From) * edge.Response.At(time - edge.Time);
        }
        return value;
    }

    private ref readonly Edge At(int index) => ref _edges[(_first + index) % Edges];

    private readonly record struct Edge(long Time, double From, double To, StepResponse Response);
}
