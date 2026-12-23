using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class As6c62256AllocationTests
{
    /// <summary>
    /// The RAM powered on again, written at every address (doubtful bits included), read at every address and released: it
    /// allocates nothing.
    /// </summary>
    [Fact]
    public void The_RAM_powered_on_written_and_read_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 5, modelsSupplies: true);
        var ram = bench.Place(As6c62256.Data, new As6c62256());
        var (ce, oe, we, vcc, vss) = (bench.AddNet(), bench.AddNet(), bench.AddNet(), bench.AddNet(), bench.AddNet());
        bench.Connect(ram, As6c62256.Ce, ce);
        bench.Connect(ram, As6c62256.Oe, oe);
        bench.Connect(ram, As6c62256.We, we);
        bench.Connect(ram, As6c62256.Vcc, vcc);
        bench.Connect(ram, As6c62256.Vss, vss);
        var address = new BenchNet[15];
        for (var bit = 0; bit < address.Length; bit++)
        {
            address[bit] = bench.AddNet();
            bench.Connect(ram, As6c62256.AddressPins[bit], address[bit]);
        }
        var data = new BenchNet[8];
        for (var bit = 0; bit < data.Length; bit++)
        {
            data[bit] = bench.AddNet();
            bench.Connect(ram, As6c62256.DataPins[bit], data[bit]);
        }
        bench.Drive(vss, NetValue.Strong0);
        bench.Drive(vcc, NetValue.Strong1);
        bench.Drive(we, NetValue.Strong1);
        bench.Drive(oe, NetValue.Strong0);
        bench.Drive(ce, NetValue.Strong0);
        Pass(bench, (ce, oe, we, vcc), address, data);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Pass(bench, (ce, oe, we, vcc), address, data);
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
        Assert.True(bench.IsPowered(ram));
    }

    private static void Pass(PartTestBench bench, (BenchNet Ce, BenchNet Oe, BenchNet We, BenchNet Vcc) pins, BenchNet[] address, BenchNet[] data)
    {
        // Power off and back on through VCC alone: 32,768 bytes drawn from the Seed.
        bench.Drive(pins.Vcc, NetValue.Strong0);
        bench.Drive(pins.Vcc, NetValue.Strong1);

        // A write at a doubtful address with a doubtful byte, then at every address, the byte following the bus.
        bench.Drive(pins.Ce, NetValue.Strong1);
        bench.Drive(pins.Oe, NetValue.Strong1);
        bench.Drive(pins.We, NetValue.Strong1);
        Address(bench, address, 0);
        foreach (var net in data)
            bench.Drive(net, NetValue.Strong1);
        bench.Drive(address[3], NetValue.X);
        bench.Drive(data[2], NetValue.X);
        bench.Drive(pins.Ce, NetValue.Strong0);
        bench.Drive(pins.We, NetValue.Strong0);
        Address(bench, address, 0);
        bench.Drive(pins.We, NetValue.Strong1);
        bench.Drive(pins.Ce, NetValue.Strong1);
        for (var value = 0; value < As6c62256.Size; value++)
        {
            bench.Drive(pins.Ce, NetValue.Strong1);
            Address(bench, address, value);
            bench.Drive(data[value & 7], (value & 8) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            bench.Drive(pins.Ce, NetValue.Strong0);
            bench.Drive(pins.We, NetValue.Strong0);
            bench.Drive(pins.We, NetValue.Strong1);
        }

        // Then a read at every address, the outside letting go of the bus, then released and unselected.
        bench.Drive(pins.Ce, NetValue.Strong1);
        foreach (var net in data)
            bench.Drive(net, NetValue.Z);
        bench.Drive(pins.Oe, NetValue.Strong0);
        bench.Drive(pins.Ce, NetValue.Strong0);
        for (var value = 0; value < As6c62256.Size; value++)
            Address(bench, address, value);
        bench.Drive(pins.Ce, NetValue.Strong1);
        Address(bench, address, 0);
    }

    private static void Address(PartTestBench bench, BenchNet[] address, int value)
    {
        for (var bit = 0; bit < address.Length; bit++)
            bench.Drive(address[bit], (value >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
    }
}
