namespace RetroComputer.Modding.Testing;

/// <summary>A net of a <see cref="PartTestBench"/>, as <see cref="PartTestBench.AddNet"/> returned it.</summary>
public readonly record struct BenchNet(int Index);

/// <summary>A part placed on a <see cref="PartTestBench"/>, as <see cref="PartTestBench.Place"/> returned it.</summary>
public readonly record struct BenchPart(int Index);
