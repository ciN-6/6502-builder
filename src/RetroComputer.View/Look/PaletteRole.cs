namespace RetroComputer.View.Look;

/// <summary>What a colour is for. Every view paints with a role, never with a colour; each Palette gives each role a value.</summary>
public enum PaletteRole
{
    /// <summary>Panel background.</summary>
    PanelBackground,

    /// <summary>Tab background.</summary>
    TabBackground,

    /// <summary>Input, code and Console background.</summary>
    InputBackground,

    /// <summary>Subtle border.</summary>
    SubtleBorder,

    /// <summary>Frame line.</summary>
    FrameStroke,

    /// <summary>Accent.</summary>
    Accent,

    /// <summary>Text.</summary>
    Text,

    /// <summary>Secondary text.</summary>
    SecondaryText,

    /// <summary>Text on accent or line.</summary>
    OnAccent,

    /// <summary>Trouble: background.</summary>
    TroubleBackground,

    /// <summary>Trouble: frame.</summary>
    TroubleFrame,

    /// <summary>Trouble: text (debt, error).</summary>
    TroubleText,

    /// <summary>News: background.</summary>
    NewBackground,

    /// <summary>News: frame, "new".</summary>
    NewFrame,

    /// <summary>Link.</summary>
    Link,

    /// <summary>Success.</summary>
    Success,

    /// <summary>Highlight, stale picture.</summary>
    Highlight,

    /// <summary>Stale picture: background.</summary>
    StaleBackground,

    /// <summary>Selection.</summary>
    Selection,

    /// <summary>Disabled: text.</summary>
    DisabledText,

    /// <summary>Console: text.</summary>
    ConsoleText,

    /// <summary>Code: mnemonic.</summary>
    CodeMnemonic,

    /// <summary>Code: operand.</summary>
    CodeOperand,

    /// <summary>Code: label.</summary>
    CodeLabel,

    /// <summary>Code: directive.</summary>
    CodeDirective,

    /// <summary>Code: number.</summary>
    CodeNumber,

    /// <summary>Code: string.</summary>
    CodeString,

    /// <summary>Code: comment.</summary>
    CodeComment,

    /// <summary>Oscilloscope: channel 1, the colour of its probe.</summary>
    OscilloscopeChannel1,

    /// <summary>Oscilloscope: channel 2, the colour of its probe.</summary>
    OscilloscopeChannel2,

    /// <summary>Oscilloscope: cursors.</summary>
    OscilloscopeCursor,
}
