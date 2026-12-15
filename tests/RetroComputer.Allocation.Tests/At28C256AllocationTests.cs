using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class At28C256AllocationTests
{
    /// <summary>The 28C256 read at every address, selected and then released: it allocates nothing.</summary>
    [Fact]
    public void The_EEPROM_read_at_every_address_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 5);
        var rom = bench.Place(At28C256.Data, new At28C256(), content: [.. Enumerable.Range(0, At28C256.Size).Select(address => (byte)address)]);
        var (ce, oe, we) = (bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Connect(rom, At28C256.Ce, ce);
        bench.Connect(rom, At28C256.Oe, oe);
        bench.Connect(rom, At28C256.We, we);
        var address = new BenchNet[15];
        for (var bit = 0; bit < address.Length; bit++)
        {
            address[bit] = bench.AddNet();
            bench.Connect(rom, At28C256.AddressPins[bit], address[bit]);
        }
        var data = new BenchNet[8];
        for (var bit = 0; bit < data.Length; bit++)
        {
            data[bit] = bench.AddNet();
            bench.Connect(rom, At28C256.DataPins[bit], data[bit]);
        }
        bench.Drive(we, NetValue.Strong1);
        bench.Drive(oe, NetValue.Strong0);
        bench.Drive(ce, NetValue.Strong0);
        ReadAll(bench, address, 256);

        var before = GC.GetAllocatedBytesForCurrentThread();
        ReadAll(bench, address, At28C256.Size);
        bench.Drive(ce, NetValue.Strong1);
        ReadAll(bench, address, 256);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.Equal(NetValue.Z, bench.Read(data[0]));
    }

    private static void ReadAll(PartTestBench bench, BenchNet[] address, int count)
    {
        for (var value = 0; value < count; value++)
        {
            for (var bit = 0; bit < address.Length; bit++)
                bench.Drive(address[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
        }
    }
}
