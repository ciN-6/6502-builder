using static RetroComputer.Mods.Core.Tests.CpuCycles;

namespace RetroComputer.Mods.Core.Tests;

/// <summary>
/// What recognises a <c>jsr</c> and an <c>rts</c> in the cycles the Arduino Mega logs, alone, for the judges that count
/// subroutines: the whole run of cycles makes the pattern, internal cycles included, and nothing else does.
/// </summary>
public sealed class SubroutineRecognizerTests
{
    private readonly SubroutineRecognizer _recognizer = new();

    /// <summary>What the recognizer said after each cycle, leaving out the cycles it said nothing about.</summary>
    private List<(BusEvent Event, int Stack)> Feed(params IEnumerable<(int Address, int Data, int ReadWrite)>[] runs)
    {
        var said = new List<(BusEvent, int)>();
        foreach (var run in runs)
        {
            foreach (var (address, data, readWrite) in run)
            {
                var seen = _recognizer.Push(address, data, readWrite == Read);
                if (seen != BusEvent.None)
                    said.Add((seen, _recognizer.StackAddress));
            }
        }
        return said;
    }

    [Fact]
    public void A_jsr_is_known_when_its_sixth_cycle_has_gone_by_with_where_it_wrote_and_the_address_it_pushed()
    {
        var run = Jsr(at: 0x8000, s: 0xFF);
        for (var n = 0; n < run.Length - 1; n++)
            Assert.Equal(BusEvent.None, _recognizer.Push(run[n].Address, run[n].Data, run[n].ReadWrite == Read));

        var last = run[^1];

        Assert.Equal(BusEvent.Jsr, _recognizer.Push(last.Address, last.Data, last.ReadWrite == Read));
        Assert.Equal(0x01FF, _recognizer.StackAddress);
        Assert.Equal(0x8002, _recognizer.ReturnAddress);
    }

    [Theory]
    [InlineData(0xFF, 0x01FF)]
    [InlineData(0xFD, 0x01FD)]
    [InlineData(0x01, 0x0101)]
    // S goes round from $00 to $FF: the second byte is written in page 1 still.
    [InlineData(0x00, 0x0100)]
    public void A_jsr_writes_in_page_1_where_S_says_even_when_S_goes_round(int s, int written)
    {
        var seen = Feed(Jsr(at: 0xC123, s));

        Assert.Equal([(BusEvent.Jsr, written)], seen);
        Assert.Equal(0xC125, _recognizer.ReturnAddress);
    }

    [Fact]
    public void A_jsr_from_S_00_writes_0100_then_01FF()
    {
        var run = Jsr(at: 0x8000, s: 0x00);

        Assert.Equal([0x0100, 0x01FF], run.Where(cycle => cycle.ReadWrite == Write).Select(cycle => cycle.Address));
        Assert.Equal([(BusEvent.Jsr, 0x0100)], Feed(run));
    }

    [Fact]
    public void An_rts_is_known_when_its_fifth_cycle_has_gone_by_with_the_address_of_the_low_byte_it_pulled()
    {
        var run = Rts(at: 0x9000, s: 0xFD, landing: false);
        for (var n = 0; n < run.Length - 1; n++)
            Assert.Equal(BusEvent.None, _recognizer.Push(run[n].Address, run[n].Data, run[n].ReadWrite == Read));

        var last = run[^1];

        Assert.Equal(BusEvent.Rts, _recognizer.Push(last.Address, last.Data, last.ReadWrite == Read));
        Assert.Equal(0x01FE, _recognizer.StackAddress);
    }

    [Theory]
    [InlineData(0xFD, 0x01FE)]
    [InlineData(0xFB, 0x01FC)]
    // The two bytes above the stack read: from S = $FE they are $01FF and $0100, still in page 1.
    [InlineData(0xFE, 0x01FF)]
    [InlineData(0xFF, 0x0100)]
    public void An_rts_reads_in_page_1_where_S_says_even_when_S_goes_round(int s, int low)
    {
        var seen = Feed(Rts(at: 0x9000, s));

        Assert.Equal([(BusEvent.Rts, low)], seen);
    }

    [Fact]
    public void An_rts_is_known_whatever_it_reads_from_the_stack()
    {
        Assert.Equal([(BusEvent.Rts, 0x01FE)], Feed(Rts(at: 0x9000, s: 0xFD, low: 0xAB, high: 0xCD)));
    }

    [Fact]
    public void Several_calls_and_returns_in_a_row_are_each_known_once()
    {
        var seen = Feed(Jsr(0x8000, 0xFF), Jsr(0x9000, 0xFD), Rts(0x9100, 0xFB), Rts(0x9101, 0xFD));

        Assert.Equal([(BusEvent.Jsr, 0x01FF), (BusEvent.Jsr, 0x01FD), (BusEvent.Rts, 0x01FC), (BusEvent.Rts, 0x01FE)], seen);
    }

    [Fact]
    public void An_interrupt_a_brk_a_pha_and_a_pla_are_neither_a_jsr_nor_an_rts()
    {
        var seen = Feed(
            Irq(at: 0x8000, s: 0xFF), Brk(at: 0x8100, s: 0xFF), Pha(at: 0x8200, s: 0xFF), Pla(at: 0x8300, s: 0xFD),
            Pha(at: 0x8400, s: 0xFF), Pha(at: 0x8402, s: 0xFE), Pla(at: 0x8404, s: 0xFD), Pla(at: 0x8406, s: 0xFE));

        Assert.Empty(seen);
    }

    [Theory]
    // The opcode is not $20, the operand's address is not the next one, the stack is not read in page 1, ...
    [InlineData(0, 0x21)]
    [InlineData(1, 0x8002)]
    [InlineData(2, 0x8002)]
    [InlineData(2, 0x0200)]
    public void A_run_of_cycles_that_is_not_the_whole_pattern_is_no_jsr(int index, int address)
    {
        var run = Jsr(at: 0x8000, s: 0xFF);
        run[index] = index == 0 ? (run[0].Address, address, Read) : (address, run[index].Data, run[index].ReadWrite);

        Assert.Empty(Feed(run));
    }

    [Fact]
    public void A_jsr_whose_bytes_written_are_not_the_address_it_pushes_is_no_jsr()
    {
        var wrongHigh = Jsr(0x8000, 0xFF);
        wrongHigh[3] = (wrongHigh[3].Address, 0x12, Write);
        var wrongLow = Jsr(0x8000, 0xFF);
        wrongLow[4] = (wrongLow[4].Address, 0x12, Write);
        var swapped = Jsr(0x8000, 0xFF);
        (swapped[3], swapped[4]) = ((swapped[3].Address, swapped[4].Data, Write), (swapped[4].Address, swapped[3].Data, Write));

        Assert.Empty(Feed(wrongHigh));
        _recognizer.Clear();
        Assert.Empty(Feed(wrongLow));
        _recognizer.Clear();
        Assert.Empty(Feed(swapped));
    }

    [Fact]
    public void A_jsr_that_writes_somewhere_else_than_one_address_below_the_first_is_no_jsr()
    {
        var run = Jsr(0x8000, 0xFF);
        run[4] = (0x01FA, run[4].Data, Write);

        Assert.Empty(Feed(run));
    }

    [Fact]
    public void A_jsr_with_a_write_where_the_stack_read_goes_or_a_read_in_place_of_a_write_is_no_jsr()
    {
        var noInternalRead = Jsr(0x8000, 0xFF).Where((_, index) => index != 2);
        var readInsteadOfWrite = Jsr(0x8000, 0xFF).Select((cycle, index) => index == 4 ? (cycle.Address, cycle.Data, Read) : cycle);

        Assert.Empty(Feed(noInternalRead));
        _recognizer.Clear();
        Assert.Empty(Feed(readInsteadOfWrite));
    }

    [Fact]
    public void An_rts_that_does_not_read_the_two_addresses_above_the_one_it_read_is_no_rts()
    {
        var gap = Rts(0x9000, 0xFD);
        gap[4] = (0x01F0, gap[4].Data, Read);
        var oneRead = Rts(0x9000, 0xFD).Where((_, index) => index != 4);
        var backwards = Rts(0x9000, 0xFD);
        (backwards[3], backwards[4]) = ((backwards[4].Address, backwards[3].Data, Read), (backwards[3].Address, backwards[4].Data, Read));

        Assert.Empty(Feed(gap));
        _recognizer.Clear();
        Assert.Empty(Feed(oneRead));
        _recognizer.Clear();
        Assert.Empty(Feed(backwards));
    }

    [Fact]
    public void An_rts_whose_opcode_is_not_60_or_whose_second_cycle_is_not_the_next_address_is_no_rts()
    {
        var other = Rts(0x9000, 0xFD);
        other[0] = (0x9000, 0x68, Read);
        var elsewhere = Rts(0x9000, 0xFD);
        elsewhere[1] = (0x9000, Held, Read);

        Assert.Empty(Feed(other));
        _recognizer.Clear();
        Assert.Empty(Feed(elsewhere));
    }

    [Fact]
    public void A_read_of_FFFC_then_FFFD_is_a_reset_which_forgets_the_cycles_before_it()
    {
        var jsr = Jsr(0x8000, 0xFF);
        var seen = Feed(jsr[..5], Reset(0xFF));

        Assert.Equal([BusEvent.Reset], seen.Select(each => each.Event));
        // What came before a reset is no part of a pattern after it: the last cycle of the jsr alone is nothing.
        Assert.Empty(Feed(jsr[5..]));
    }

    [Fact]
    public void FFFC_and_FFFD_read_in_another_order_or_apart_or_written_are_no_reset()
    {
        var seen = Feed(
            [(0xFFFD, 0x00, Read), (0xFFFC, 0x00, Read)],
            [(0xFFFC, 0x00, Read), (0x1234, 0x00, Read), (0xFFFD, 0x00, Read)],
            [(0xFFFC, 0x00, Write), (0xFFFD, 0x00, Read)],
            [(0xFFFC, 0x00, Read), (0xFFFD, 0x00, Write)]);

        Assert.Empty(seen);
    }

    [Fact]
    public void Clearing_forgets_what_came_before()
    {
        var jsr = Jsr(0x8000, 0xFF);
        Feed(jsr[..5]);
        _recognizer.Clear();

        Assert.Empty(Feed(jsr[5..]));
    }
}
