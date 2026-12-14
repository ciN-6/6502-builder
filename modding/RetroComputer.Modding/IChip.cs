namespace RetroComputer.Modding;

/// <summary>
/// The chip interface: the class of a part, which the simulation calls through its two entry points.
/// </summary>
/// <remarks>
/// A chip sees neither nets nor other chips, only its own pins through the <see cref="IChipContext"/> it
/// is handed. It takes simulated time and randomness from that context alone, never from the clock or
/// an unseeded source, so the same seed replays the same run. Both entry points are on the simulation
/// loop: they must not allocate.
/// </remarks>
public interface IChip
{
    /// <summary>
    /// Called during settling, at no simulated delay, when the value of a net wired to one of the chip's
    /// pins has changed; also once when the chip is placed, so it can drive its outputs.
    /// </summary>
    void OnInputsChanged(IChipContext context);

    /// <summary>
    /// Called when an event the chip scheduled with <see cref="IChipContext.Schedule"/> is due.
    /// </summary>
    /// <param name="context">The chip's view of its pins, time and randomness.</param>
    /// <param name="eventId">The id the chip gave when it scheduled the event.</param>
    void OnScheduledEvent(IChipContext context, int eventId);
}
