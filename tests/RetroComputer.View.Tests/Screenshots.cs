using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;

namespace RetroComputer.View.Tests;

/// <summary>
/// Frames rendered by Skia, saved beside the tests under <c>screenshots/</c> for the author to review
/// (CI uploads them as an artifact). They are never compared pixel by pixel.
/// </summary>
internal static class Screenshots
{
    public static string Folder => Path.Combine(AppContext.BaseDirectory, "screenshots");

    public static void Save(Window window, string fileName)
    {
        var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("No frame was rendered.");
        Directory.CreateDirectory(Folder);
        frame.Save(Path.Combine(Folder, fileName), new PngBitmapEncoderOptions());
    }
}
