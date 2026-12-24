using RetroComputer.Modding;

namespace RetroComputer.Mods.Core;

/// <summary>
/// One channel of the <see cref="Oscilloscope"/>: the level its probe reads, the edges that led to it, and what is drawn of
/// them in columns. Fast time bases keep the last edges and draw them when a capture ends; slow ones, whose column is far
/// longer than an edge, mark each edge into its column as it comes, peaks included, so no pulse is lost. Everything is made
/// once.
/// </summary>
internal sealed class OscilloscopeChannel
{
    /// <summary>How many edges are kept, and how many columns of a slow time base.</summary>
    private const int Edges = 1024, Columns = 1000;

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
        _edges[(_first + _count) % Edges] = new Edge(time, Level, volts, response);
        _count++;

        if (_columnNanoseconds > 0)
        {
            var column = (long)(time / _columnNanoseconds);
            FillTo(column);
            var swing = volts - Level;
            var index = (int)(column % Columns);
            Mark(index, volts);
            Mark(index, Level + swing * response.Peak);
            Mark(index, Level + swing * response.Trough);
        }
        Level = volts;
    }

    private void Mark(int index, double volts)
    {
        _low[index] = Math.Min(_low[index], volts);
        _high[index] = Math.Max(_high[index], volts);
    }

    /// <summary>The columns since the last one written held the level.</summary>
    private void FillTo(long column)
    {
        for (var c = Math.Max(_column + 1, column - Columns + 1); c <= column; c++)
            _low[c % Columns] = _high[c % Columns] = Level;
        _column = Math.Max(_column, column);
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

        var longest = 0.0;
        foreach (var each in _responses)
            longest = Math.Max(longest, each.DurationNanoseconds);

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

            // The instants an edge turns at, which the samples may step over.
            for (var i = settled; i < _count && At(i).Time < to; i++)
            {
                ref readonly var edge = ref At(i);
                TakeWithin(edge.Time, from, to, settled, ref least, ref most);
                TakeWithin(edge.Time + edge.Response.PeakAt, from, to, settled, ref least, ref most);
                TakeWithin(edge.Time + edge.Response.TroughAt, from, to, settled, ref least, ref most);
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
