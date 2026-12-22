using RetroComputer.Modding;
using RetroComputer.Modding.Testing;
using RetroComputer.Mods.Core;

namespace RetroComputer.Allocation.Tests;

public sealed class Lcd8x1AllocationTests
{
    /// <summary>
    /// The LCD taking instructions and characters in both modes, scrolling, being read, with noise on its lines and its
    /// supply cut and restored: its controller allocates nothing.
    /// </summary>
    [Fact]
    public void The_LCD_taking_writes_and_reads_does_not_allocate()
    {
        var bench = new PartTestBench(seed: 5, modelsSupplies: true);
        var lcd = bench.Place(Lcd8x1.Data, new Lcd8x1());
        var nets = new BenchNet[14];
        for (var pin = 1; pin <= 14; pin++)
        {
            nets[pin - 1] = bench.AddNet();
            bench.Connect(lcd, pin, nets[pin - 1]);
        }
        bench.Drive(nets[0], NetValue.Strong0);
        bench.Drive(nets[1], NetValue.Strong1);
        bench.Drive(nets[5], NetValue.Strong0);
        bench.Advance(41_000_000);

        void Pulse(bool rs, bool read, int bits)
        {
            bench.Drive(nets[3], rs ? NetValue.Strong1 : NetValue.Strong0);
            bench.Drive(nets[4], read ? NetValue.Strong1 : NetValue.Strong0);
            for (var bit = 0; bit < 8; bit++)
                bench.Drive(nets[6 + bit], read ? NetValue.Z : (bits >> bit & 1) != 0 ? NetValue.Strong1 : NetValue.Strong0);
            bench.Drive(nets[5], NetValue.Strong1);
            bench.Advance(1000);
            bench.Drive(nets[5], NetValue.Strong0);
            bench.Advance(2_000_000);
        }

        void Session()
        {
            Pulse(false, false, 0x30);
            Pulse(false, false, 0x0F);
            Pulse(false, false, 0x07);
            for (var c = 0; c < 100; c++)
                Pulse(true, false, 'A' + c % 26);
            Pulse(false, false, 0x18);
            Pulse(false, false, 0x40);
            Pulse(true, false, 0x1F);
            Pulse(false, true, 0);
            Pulse(true, true, 0);
            Pulse(false, false, 0x20);
            Pulse(false, false, 0x80);
            Pulse(true, false, 0xA0);
            Pulse(true, false, 0xA0);
            Pulse(false, false, 0x01);
        }

        Session();
        var before = GC.GetAllocatedBytesForCurrentThread();
        Session();
        bench.Drive(nets[3], NetValue.X);
        bench.Drive(nets[5], NetValue.X);
        bench.Advance(1000);
        bench.Drive(nets[5], NetValue.Strong0);
        bench.Drive(nets[1], NetValue.Strong0);
        bench.Advance(1_000_000);
        bench.Drive(nets[1], NetValue.Strong1);
        bench.Advance(41_000_000);
        Session();
        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }
}
