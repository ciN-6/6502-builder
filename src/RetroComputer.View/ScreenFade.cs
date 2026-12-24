using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;

namespace RetroComputer.View;

/// <summary>
/// The change of screen: the new screen fades in over the previous one, which fades out, a step at each frame. It goes by
/// the game's clock (<see cref="App.Time"/>), where Avalonia's own <see cref="CrossFade"/> only knows the machine's: a
/// test's frames then play it in simulated time, like everything else they wait for.
/// </summary>
public sealed class ScreenFade(TimeSpan duration, TimeProvider time) : IPageTransition
{
    public Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.CompletedTask;
        if (to is not null)
            to.IsVisible = true;
        if ((to ?? from) is not { } shown || TopLevel.GetTopLevel(shown) is not { } top)
        {
            Show(1);
            return Task.CompletedTask;
        }

        var done = new TaskCompletionSource();
        // Building the new screen may make this frame long: the time counts from the next one.
        long? start = null;
        Show(0);
        top.RequestAnimationFrame(OnFrame);
        return done.Task;

        void OnFrame(TimeSpan _)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                // Another change of screen took over: the opacities are its own now.
                done.SetResult();
                return;
            }

            start ??= time.GetTimestamp();
            var progress = Math.Min(1, time.GetElapsedTime(start.Value) / duration);
            Show(progress);
            if (progress < 1)
                top.RequestAnimationFrame(OnFrame);
            else
                done.SetResult();
        }

        void Show(double progress)
        {
            if (from is not null)
            {
                from.Opacity = 1 - progress;
                from.IsVisible = progress < 1;
            }

            if (to is not null)
                to.Opacity = progress;
        }
    }
}
