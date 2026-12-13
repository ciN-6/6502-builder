// PROTOTYPE, jetable. Le contrat public entre le cœur et la vue : tout ce que la vue a le droit de voir.
// Trois canaux seulement :
//   vue → cœur : Command (file sans verrou, appliquée entre deux tranches de simulation) ;
//   cœur → vue : Snapshot (triple tampon, état continu, le dernier gagne, on peut en sauter) ;
//   cœur → vue : SimEvent (file, faits discrets qu'on ne doit jamais perdre).
// Aucun texte lisible ici : seulement des clés de message et des arguments typés.
namespace Proto.Core;

// ---------- Géométrie de la plaque (partagée : la vue dessine, le cœur relie) ----------

public readonly record struct Hole(int Col, int Row)
{
    public override string ToString() => Board.Name(this);
}

public static class Board
{
    public const int Cols = 30;
    // 0 rail haut +, 1 rail haut −, 2..6 rangées a..e, 7..11 rangées f..j, 12 rail bas +, 13 rail bas −
    public const int Rows = 14;
    public const int RowA = 2, RowE = 6, RowF = 7, RowJ = 11;
    public const int TopPlus = 0, TopMinus = 1, BottomPlus = 12, BottomMinus = 13;
    public const int StripCount = 4 + Cols * 2;

    public static bool InBounds(Hole h) => h.Col is >= 0 and < Cols && h.Row is >= 0 and < Rows;
    public static int Index(Hole h) => h.Row * Cols + h.Col;
    public static bool IsRail(int row) => row is TopPlus or TopMinus or BottomPlus or BottomMinus;

    public static int Strip(Hole h) => h.Row switch
    {
        TopPlus => 0,
        TopMinus => 1,
        BottomPlus => 2,
        BottomMinus => 3,
        <= RowE => 4 + h.Col,
        _ => 4 + Cols + h.Col,
    };

    // Nom de trou : un identifiant, pas un texte traduit (comme « D7 » sur une fiche technique).
    public static string Name(Hole h) => h.Row switch
    {
        TopPlus => $"T+{h.Col + 1}",
        TopMinus => $"T-{h.Col + 1}",
        BottomPlus => $"B+{h.Col + 1}",
        BottomMinus => $"B-{h.Col + 1}",
        _ => $"{(char)('a' + h.Row - RowA)}{h.Col + 1}",
    };
}

// ---------- Catalogue des Parts (données pures, lues par les deux côtés) ----------

public enum Footprint { Dip, TwoLead }

/// <param name="NameKey">clé traduisible du nom de la Part</param>
/// <param name="Marking">sérigraphie, jamais traduite</param>
/// <param name="Pins">noms de broche de la fiche technique, jamais traduits</param>
/// <param name="VisualChannels">nombre de valeurs visuelles que la Part publie dans le Snapshot (LED : 1 luminosité)</param>
public sealed record PartDef(string Kind, string NameKey, string Marking, Footprint Footprint, string[] Pins, int VisualChannels);

public static class Catalog
{
    public static readonly PartDef Osc = new("osc", "part.kind.osc", "OSC", Footprint.Dip, ["NC", "GND", "OUT", "VCC"], 0);
    public static readonly PartDef Counter = new("counter", "part.kind.counter", "74HC161", Footprint.Dip,
        ["/MR", "CP", "D0", "D1", "D2", "D3", "CEP", "GND", "/PE", "CET", "Q3", "Q2", "Q1", "Q0", "TC", "VCC"], 0);
    public static readonly PartDef Led = new("led", "part.kind.led", "", Footprint.TwoLead, ["A", "K"], 1);

    public static PartDef? Get(string kind) => kind switch { "osc" => Osc, "counter" => Counter, "led" => Led, _ => null };

    /// Un DIP est ancré par la broche 1 (rangée f), à cheval sur la tranchée ; une Part à deux pattes par ses deux trous.
    public static Hole[] PinHoles(PartDef def, Hole[] anchors)
    {
        if (def.Footprint == Footprint.TwoLead) return [anchors[0], anchors[1]];
        int n = def.Pins.Length / 2, c = anchors[0].Col;
        var holes = new Hole[def.Pins.Length];
        for (int i = 0; i < def.Pins.Length; i++)
            holes[i] = i < n ? new Hole(c + i, Board.RowF) : new Hole(c + (2 * n - 1 - i), Board.RowE);
        return holes;
    }
}

// ---------- Vue → cœur ----------

/// Id : numéro donné par la vue, renvoyé dans Snapshot.LastCommandId et dans les rejets.
public abstract record Command { public int Id { get; init; } }
public sealed record PlacePart(string PartId, string Kind, Hole[] Anchors) : Command;
public sealed record RemovePart(string PartId) : Command;
public sealed record AddWire(string WireId, Hole A, Hole B) : Command;
public sealed record RemoveWire(string WireId) : Command;
public sealed record SetPower(bool On) : Command;
public sealed record SetRunning(bool Running) : Command;
public sealed record SetSpeed(double Hz) : Command;
public sealed record Step(int Cycles) : Command;

// ---------- Cœur → vue : événements ----------

public enum ArgKind { Raw, Key, Hz }

/// Raw : identifiant affiché tel quel (« a12 », « 74HC161 ») ; Key : clé à traduire ; Hz : nombre que la vue formate selon la langue.
public readonly record struct MsgArg(string Name, ArgKind Kind, string Text = "", double Number = 0)
{
    public static MsgArg Raw(string name, string text) => new(name, ArgKind.Raw, text);
    public static MsgArg Key(string name, string key) => new(name, ArgKind.Key, key);
    public static MsgArg Hz(string name, double hz) => new(name, ArgKind.Hz, Number: hz);
}

public sealed record Message(string Key, params MsgArg[] Args);

public enum EventKind { Info, Warning, Rejected }

/// CommandId : 0 si l'événement ne répond pas à une commande.
public sealed record SimEvent(EventKind Kind, long Cycle, int CommandId, Message Message);

// ---------- Cœur → vue : instantané ----------

public static class Level
{
    public const byte Low = 0, High = 1, Z = 2, X = 3;
}

public sealed record PartPlacement(string Id, PartDef Def, Hole[] Pins, int[] PinNets, int VisualOffset);
public sealed record WirePlacement(string Id, Hole A, Hole B, int Net);

/// Immuable, partagée par référence entre les Snapshots ; une nouvelle à chaque édition du Build.
public sealed class Topology
{
    public required long Version { get; init; }
    public required PartPlacement[] Parts { get; init; }
    public required WirePlacement[] Wires { get; init; }
    public required int[] NetOfHole { get; init; } // indexé par Board.Index
    public required int NetCount { get; init; }
    public required string[] NetName { get; init; }
    public required int VisualCount { get; init; }
}

/// Réécrit en entier à chaque publication. La vue ne doit pas garder une référence au-delà de sa prochaine lecture.
public sealed class Snapshot
{
    public long Seq;
    public Topology Topology = null!;
    public long Cycle;
    public double SimSeconds;
    public double TargetHz;
    public double AchievedHz;
    public bool Running;
    public bool Powered;
    public int LastCommandId;
    public byte[] NetLevel = [];   // niveau instantané au moment de la publication
    public float[] NetDuty = [];   // fraction du temps simulé à 1 depuis la publication précédente
    public float[] Visuals = [];   // valeurs visuelles des Parts, moyennées sur la même fenêtre
}
