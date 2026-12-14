namespace RetroComputer.Modding;

/// <summary>
/// The version of the contract, in semver (major.minor.patch). A mod built against another major version
/// is refused; one built against an older minor version is accepted.
/// </summary>
/// <remarks>Set once, as <c>Version</c> in the contract's project file; the assembly carries it.</remarks>
public static class ContractVersion
{
    /// <summary>The version of this contract.</summary>
    public static Version Current { get; } = Read();

    /// <summary>
    /// Whether a mod built against <paramref name="target"/> runs on this contract: the same major
    /// version, and a minor version no newer than this one's.
    /// </summary>
    public static bool Accepts(Version target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Major == Current.Major && target.Minor <= Current.Minor;
    }

    private static Version Read()
    {
        var assembly = typeof(ContractVersion).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The contract assembly has no version.");
        return new Version(assembly.Major, assembly.Minor, assembly.Build);
    }
}
