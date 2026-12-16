using Avalonia.Controls;
using Avalonia.Threading;
using RetroComputer.Game.Mods;

namespace RetroComputer.View;

/// <summary>
/// The smoke test the CI runs on the published executable: started with <see cref="Argument"/>, the game loads its
/// mods, opens its window and quits, with exit code 0 only if the core mod loaded. It saves nothing.
/// </summary>
public static class SmokeTest
{
    /// <summary>The command-line argument that turns the smoke test on.</summary>
    public const string Argument = "--smoke-test";

    /// <summary>The id of the mod the game cannot run without.</summary>
    public const string CoreModId = "core";

    /// <summary>Whether <paramref name="args"/>, the executable's command line, asks for the smoke test.</summary>
    public static bool IsRequested(IEnumerable<string>? args) =>
        args is not null && args.Contains(Argument, StringComparer.Ordinal);

    /// <summary>What is wrong with <paramref name="mods"/> for the game to run, or <see langword="null"/> when nothing is.</summary>
    public static string? Failure(LoadedMods mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        if (mods.Mods.Any(mod => mod.Id == CoreModId)) return null;

        var refused = mods.Refused.FirstOrDefault(refusal => refusal.Mod.Id == CoreModId);
        return refused is null
            ? $"The mod '{CoreModId}' is not in the mods folder."
            : $"The mod '{CoreModId}' was refused: {refused.Reason}.";
    }

    /// <summary>
    /// Once <paramref name="window"/> has opened, calls <paramref name="quit"/> with exit code 0, or with 1 after writing
    /// to <paramref name="error"/> what is wrong with <paramref name="mods"/>.
    /// </summary>
    public static void QuitOnceOpened(Window window, LoadedMods mods, TextWriter error, Action<int> quit)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(quit);

        window.Opened += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            var failure = Failure(mods);
            if (failure is not null)
                error.WriteLine(failure);
            quit(failure is null ? 0 : 1);
        });
    }
}
