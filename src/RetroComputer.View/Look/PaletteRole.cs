namespace RetroComputer.View.Look;

/// <summary>What a colour is for. Every view paints with a role, never with a colour; each Palette gives each role a value.</summary>
public enum PaletteRole
{
    /// <summary>Fond de panneau.</summary>
    PanelBackground,

    /// <summary>Fond des onglets.</summary>
    TabBackground,

    /// <summary>Fond de saisie, code, Console.</summary>
    InputBackground,

    /// <summary>Bord discret.</summary>
    SubtleBorder,

    /// <summary>Trait des cadres.</summary>
    FrameStroke,

    /// <summary>Accent.</summary>
    Accent,

    /// <summary>Texte.</summary>
    Text,

    /// <summary>Texte secondaire.</summary>
    SecondaryText,

    /// <summary>Texte sur accent ou trait.</summary>
    OnAccent,

    /// <summary>Ennui : fond.</summary>
    TroubleBackground,

    /// <summary>Ennui : cadre.</summary>
    TroubleFrame,

    /// <summary>Ennui : texte (dette, erreur).</summary>
    TroubleText,

    /// <summary>Nouvelle : fond.</summary>
    NewBackground,

    /// <summary>Nouvelle : cadre, nouveau.</summary>
    NewFrame,

    /// <summary>Lien.</summary>
    Link,

    /// <summary>Réussite.</summary>
    Success,

    /// <summary>Surbrillance, image périmée.</summary>
    Highlight,

    /// <summary>Image périmée : fond.</summary>
    StaleBackground,

    /// <summary>Sélection.</summary>
    Selection,

    /// <summary>Désactivé : texte.</summary>
    DisabledText,

    /// <summary>Console : texte.</summary>
    ConsoleText,

    /// <summary>Code : mnémonique.</summary>
    CodeMnemonic,

    /// <summary>Code : opérande.</summary>
    CodeOperand,

    /// <summary>Code : étiquette.</summary>
    CodeLabel,

    /// <summary>Code : directive.</summary>
    CodeDirective,

    /// <summary>Code : nombre.</summary>
    CodeNumber,

    /// <summary>Code : chaîne.</summary>
    CodeString,

    /// <summary>Code : commentaire.</summary>
    CodeComment,
}
