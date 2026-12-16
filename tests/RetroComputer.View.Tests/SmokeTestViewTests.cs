using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using RetroComputer.Game.Mods;
using static RetroComputer.View.Tests.Ui;

namespace RetroComputer.View.Tests;

/// <summary>
/// The smoke test the CI runs on the published executable (<c>--smoke-test</c>): the game loads its mods, opens its
/// window and quits, with exit code 0 only if the core mod loaded.
/// </summary>
public sealed class SmokeTestViewTests
{
    [AvaloniaFact]
    public void The_argument_turns_the_smoke_test_on()
    {
        Assert.True(SmokeTest.IsRequested(["--smoke-test"]));
        Assert.False(SmokeTest.IsRequested([]));
        Assert.False(SmokeTest.IsRequested(["--other"]));
    }

    [AvaloniaFact]
    public void With_the_core_mod_loaded_the_smoke_test_finds_nothing_wrong() =>
        Assert.Null(SmokeTest.Failure(CurrentApp.Mods));

    [AvaloniaFact]
    public void Without_the_core_mod_the_smoke_test_says_so()
    {
        var empty = Directory.CreateTempSubdirectory("smoke-test-");
        try
        {
            var failure = SmokeTest.Failure(ModLoader.Load(empty.FullName));

            Assert.NotNull(failure);
            Assert.Contains("core", failure, StringComparison.Ordinal);
        }
        finally
        {
            empty.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public void Once_the_window_opens_the_smoke_test_quits_with_exit_code_0()
    {
        var window = CurrentApp.CreateMainWindow();
        int? exitCode = null;
        SmokeTest.QuitOnceOpened(window, CurrentApp.Mods, Console.Error, code => exitCode = code);
        Assert.Null(exitCode);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, exitCode);
        window.Close();
    }

    [AvaloniaFact]
    public void Without_the_core_mod_the_smoke_test_quits_with_exit_code_1_and_the_reason()
    {
        var empty = Directory.CreateTempSubdirectory("smoke-test-");
        try
        {
            var window = CurrentApp.CreateMainWindow();
            var error = new StringWriter();
            int? exitCode = null;
            SmokeTest.QuitOnceOpened(window, ModLoader.Load(empty.FullName), error, code => exitCode = code);

            window.Show();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, exitCode);
            Assert.Contains("core", error.ToString(), StringComparison.Ordinal);
            window.Close();
        }
        finally
        {
            empty.Delete(recursive: true);
        }
    }
}
