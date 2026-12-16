namespace RetroComputer.Modding;

/// <summary>
/// What a chip sees of the simulation during a call: its own pins, simulated time and the random source
/// drawn from the seed. Valid only during the call it is handed to. No member allocates.
/// </summary>
/// <remarks>Pins are numbered from 1, as in the part's data and its datasheet.</remarks>
public interface IChipContext
{
    /// <summary>The simulated time, in nanoseconds since the build was powered on.</summary>
    long Now { get; }

    /// <summary>The random source drawn from the seed. Draw from nothing else.</summary>
    SeededRandom Random { get; }

    /// <summary>
    /// The value of the net wired to the pin. A floating input, wired to nothing or on a net no one drives,
    /// reads what the simulation makes of it: the engine gives noise drawn from the seed, the part test
    /// bench gives <see cref="NetValue.Z"/>, so a test sees the pin float. A <see cref="PinKind.Passive"/>
    /// lead is no CMOS input: floating, it reads <see cref="NetValue.Z"/> in both, and draws nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    NetValue Read(int pin);

    /// <summary>
    /// Drives the pin: a strong or weak level, <see cref="NetValue.Z"/> to release it, or
    /// <see cref="NetValue.X"/> for no defined level. The drive holds until the chip drives the pin again.
    /// Net values follow once the call returns: reading the pin in the same call still gives the old value.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such pin.</exception>
    void Drive(int pin, NetValue value);

    /// <summary>
    /// Schedules a call to <see cref="IChip.OnScheduledEvent"/> at <see cref="Now"/> plus the delay.
    /// Events arrive in the order of simulated time; events due at the same time arrive in the order they
    /// were scheduled, whichever chips scheduled them. Settling follows each event.
    /// </summary>
    /// <param name="delayNanoseconds">At least 0; 0 means now, after the events already due now.</param>
    /// <param name="eventId">Any value; handed back to the chip with the event.</param>
    /// <exception cref="ArgumentOutOfRangeException">The delay is negative.</exception>
    void Schedule(long delayNanoseconds, int eventId);

    /// <summary>
    /// The value of one of the part's controls, by its index in the order the part's data declares them: for a
    /// selector the index of its position, for a switch or a push-button 1 for on and 0 for off. 0 until the
    /// player sets it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such control.</exception>
    int Control(int index) => throw new ArgumentOutOfRangeException(nameof(index), index, "This context has no controls.");

    /// <summary>The grade the part is placed at, or <see langword="null"/> for a part without grades.</summary>
    GradeData? Grade => null;

    /// <summary>
    /// The part's reading, for an instrument: its <see cref="PartData.Reading"/>'s values, field after field in the
    /// layout's order (<see cref="ReadingLayout.Offset"/>), which the chip writes as it measures and the view shows. All
    /// 0 when the part comes into the circuit; what the chip writes stays until it writes again. Empty for a part with
    /// no reading.
    /// </summary>
    Span<double> Reading => Span<double>.Empty;

    /// <summary>
    /// The chip's non-volatile memory, for a part whose data declares one (<see cref="PartData.Content"/>): the bytes
    /// the build gives it, as they were when the part came into the circuit. They are not the chip's to change while it
    /// runs: a programmer writes them, outside the circuit. Empty for a part with none.
    /// </summary>
    ReadOnlySpan<byte> Content => ReadOnlySpan<byte>.Empty;

    /// <summary>
    /// Sets the value of one of the part's visual channels (<see cref="PartData.VisualChannels"/>), by its index in the
    /// order the data declares them, from now on: an LED's brightness, 1 while it is lit and 0 while it is not. The
    /// simulation keeps it over simulated time, and the view shows its average since the frame before: a value that
    /// changes faster than the frames shows as the fraction of time it held. 0 when the part comes into the circuit;
    /// it stays until the chip sets it again.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such visual channel.</exception>
    void SetVisual(int channel, double value) =>
        throw new ArgumentOutOfRangeException(nameof(channel), channel, "This context has no visual channels.");
}
