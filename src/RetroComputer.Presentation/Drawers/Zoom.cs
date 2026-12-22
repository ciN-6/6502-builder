namespace RetroComputer.Presentation.Drawers;

/// <summary>The arithmetic of a panel's Zoom: percent, from 50 to 200 in steps of 10, 100 unless the player chose.</summary>
public static class Zoom
{
    public const int Step = 10;
    public const int Minimum = 50;
    public const int Maximum = 200;
    public const int Default = 100;

    /// <summary>The nearest level the player can choose: kept between <see cref="Minimum"/> and <see cref="Maximum"/>.</summary>
    public static int Clamp(int percent) => Math.Clamp(percent, Minimum, Maximum);

    /// <summary>One step closer, up to <see cref="Maximum"/>.</summary>
    public static int In(int percent) => Clamp(percent + Step);

    /// <summary>One step farther, down to <see cref="Minimum"/>.</summary>
    public static int Out(int percent) => Clamp(percent - Step);

    /// <summary>The factor the view scales a panel's content by.</summary>
    public static double Scale(int percent) => percent / 100.0;
}
