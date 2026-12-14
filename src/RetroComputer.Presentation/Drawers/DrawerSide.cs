using System.Text.Json.Serialization;

namespace RetroComputer.Presentation.Drawers;

/// <summary>The edge of the screen a drawer sits on, around the workbench (ADR-0011).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DrawerSide>))]
public enum DrawerSide
{
    Left,
    Right,
    Top,
    Bottom,
}
