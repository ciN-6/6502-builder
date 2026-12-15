using RetroComputer.Modding;

namespace RetroComputer.Simulation.Tests;

/// <summary>A chip's non-volatile memory: the bytes the build gives it, erased by default, kept while it stays in place.</summary>
public sealed class ContentTests
{
    /// <summary>A memory of two bytes, erased to <c>$0F</c>, that drives bit 0 of the byte its input selects.</summary>
    private static readonly PartData CellData = new(
        "test.cell", "test.part.cell",
        [new(1, "A", PinKind.Input), new(2, "OUT", PinKind.PushPull)],
        new ModulePackage(2), new Money(1),
        content: new ContentData(2, erased: 0x0F));

    [Fact]
    public void A_chip_reads_the_bytes_its_part_comes_with_or_an_erased_chip_s()
    {
        var (erased, written) = (new Cell(), new Cell());
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit(
            [new CircuitPart(1, CellData, erased), new CircuitPart(2, CellData, written, Content: new byte[] { 0x02, 0x04 })],
            []));

        // Whichever byte its floating input selects, the erased one has bit 0 set and the written one has not.
        Assert.Equal(NetValue.Strong1, engine.Read(CircuitPoint.AtPin(1, 2)));
        Assert.Equal(NetValue.Strong0, engine.Read(CircuitPoint.AtPin(2, 2)));
        Assert.Equal([0x0F, 0x0F], erased.Seen);
        Assert.Equal([0x02, 0x04], written.Seen);
    }

    [Fact]
    public void Bytes_of_another_size_than_the_part_s_content_or_for_a_part_with_none_are_refused()
    {
        var engine = new SimulationEngine(seed: 1);

        Assert.Throws<ArgumentException>(() => engine.Load(new Circuit([new CircuitPart(1, CellData, new Cell(), Content: new byte[3])], [])));
        Assert.Throws<ArgumentException>(() => engine.Load(new Circuit([new CircuitPart(1, TestParts.InverterData, null, Content: new byte[1])], [])));
    }

    [Fact]
    public void A_part_staying_in_place_keeps_the_bytes_it_came_with()
    {
        var cell = new Cell();
        var engine = new SimulationEngine(seed: 1);
        engine.Load(new Circuit([new CircuitPart(1, CellData, cell, Content: new byte[] { 0x12, 0x34 })], []));

        engine.Load(new Circuit([new CircuitPart(1, CellData, cell, Content: new byte[] { 0x56, 0x78 })], []));
        engine.Advance(1000);

        Assert.Equal([0x12, 0x34], cell.Seen);
    }

    private sealed class Cell : IChip
    {
        public byte[] Seen { get; private set; } = [];

        public void OnInputsChanged(IChipContext context)
        {
            Seen = context.Content.ToArray();
            var value = context.Content[context.Read(1).IsHigh() ? 1 : 0];
            context.Drive(2, (value & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
        }

        public void OnScheduledEvent(IChipContext context, int eventId) { }
    }
}
