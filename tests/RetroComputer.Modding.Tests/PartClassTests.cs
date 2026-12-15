namespace RetroComputer.Modding.Tests;

public sealed class PartClassTests
{
    [Fact]
    public void A_part_class_adds_nothing_by_default()
    {
        IPartClass partClass = new Nothing();

        Assert.Null(partClass.CreateChip());
        Assert.Null(partClass.Drawing);
        Assert.Null(partClass.Opcodes);
        Assert.Null(partClass.Assembler);
        Assert.Empty(partClass.Holes);
        Assert.Empty(partClass.HoleGroups);
    }

    private sealed class Nothing : IPartClass;
}
