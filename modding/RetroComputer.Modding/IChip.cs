namespace RetroComputer.Modding;

/// <summary>
/// The chip interface: the class of a part, which the simulation calls through its entry points.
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
    /// Called when the chip is powered on: when it is placed with its supply pins at the right level
    /// (<see cref="PinKind.Power"/> pins at 1, <see cref="PinKind.Ground"/> pins at 0; a chip with no
    /// supply pin is powered as soon as it is placed), and each time they come back to it. Its pins are
    /// all released and its pending events dropped; draw its power-up state (registers, memory) from
    /// <see cref="IChipContext.Random"/> here. <see cref="OnInputsChanged"/> follows at once. Does
    /// nothing by default.
    /// </summary>
    /// <remarks>While its supply is not at the right level the chip is off: its pins are released and it is not called.</remarks>
    void OnPowerOn(IChipContext context) { }

    /// <summary>
    /// Called during settling, at no simulated delay, when the value of a net wired to one of the chip's
    /// pins has changed, or the voltage of one that takes it (<see cref="IChipContext.Voltage"/>); also once right after <see cref="OnPowerOn"/>, so it can drive its outputs.
    /// </summary>
    void OnInputsChanged(IChipContext context);

    /// <summary>
    /// Called when an event the chip scheduled with <see cref="IChipContext.Schedule"/> is due.
    /// </summary>
    /// <param name="context">The chip's view of its pins, time and randomness.</param>
    /// <param name="eventId">The id the chip gave when it scheduled the event.</param>
    void OnScheduledEvent(IChipContext context, int eventId);

    /// <summary>
    /// Called, while the chip is powered on, when the player operated one of its part's controls: its new value is
    /// in <see cref="IChipContext.Control"/>. Settling follows, at no simulated delay. Does nothing by default.
    /// </summary>
    /// <param name="context">The chip's view of its pins, controls, time and randomness.</param>
    /// <param name="control">The control's index, in the order the part's data declares them.</param>
    void OnControlChanged(IChipContext context, int control) { }

    /// <summary>
    /// Called, while the chip is powered on, after a settling that changed the voltage at the tip of one of its part's probes
    /// (<see cref="PartData.Probes"/>), with what the edge that got there looks like. Also called once after the build changes,
    /// with <see cref="SignalEdge.FromVolts"/> equal to <see cref="SignalEdge.ToVolts"/>, so the chip reads again the tip, the
    /// span (<see cref="IChipContext.ProbeSpanMils"/>) and the ground (<see cref="IChipContext.ProbeIsGrounded"/>). The chip
    /// only reads here: what it drives is followed at the next settling. Does nothing by default.
    /// </summary>
    /// <param name="context">The chip's view of its pins, controls, time and randomness.</param>
    /// <param name="probe">The probe's index, in the order the part's data declares them.</param>
    /// <param name="edge">The change of voltage at its tip.</param>
    void OnSignal(IChipContext context, int probe, in SignalEdge edge) { }

    /// <summary>
    /// Called, while the chip is powered on, when a pin that acts on an edge (<see cref="PinData.Edge"/>) took a pulse that no
    /// output asked for, such as the one ground bounce puts on an output held low (<see cref="GroundBounce"/>). The level of its
    /// net does not move: the chip does here what the pulse makes it do, and drives what follows. Does nothing by default.
    /// </summary>
    /// <param name="context">The chip's view of its pins, controls, time and randomness.</param>
    /// <param name="pin">The number of the pin that took the pulse.</param>
    void OnFalsePulse(IChipContext context, int pin) { }
}
