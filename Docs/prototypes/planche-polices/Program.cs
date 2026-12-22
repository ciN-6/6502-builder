using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Layout; using Avalonia.Media; using Avalonia.Media.Imaging; using SkiaSharp;
foreach (var f in Directory.GetFiles("Fonts")) { using var t = SKTypeface.FromFile(f); using var k = new SKFont(t, 16); Console.WriteLine($"{Path.GetFileName(f)} family='{t.FamilyName}' em={t.UnitsPerEm} advance@16={k.MeasureText("M")} asc={k.Metrics.Ascent} desc={k.Metrics.Descent} missing={string.Concat("éèêëàâçîïôùûœÉÀÇ«»─│┌┐└┘├┤█▒✓×−".Where(c => t.GetGlyph(c) == 0))}"); }
AppBuilder.Configure<Application>().UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
string Fam(string f) { using var t = SKTypeface.FromFile("Fonts/" + f); return t.FamilyName; }
FontFamily FF(string f) => new($"avares://planche/Fonts/{f}#{(f.StartsWith("unscii") ? "unscii" : Fam(f))}");
var u8 = FF("unscii-8.ttf"); var u16 = FF("unscii-16.ttf"); var sp = FF("spleen-8x16.otf"); var jb = FF("JetBrainsMono-Regular.ttf"); var inter = new FontFamily("fonts:Inter#Inter");
IBrush B(string c) => Brush.Parse(c);
TextBlock T(string s, FontFamily f, double size, string col = "#DDDDDD", bool alias = false, TextWrapping w = TextWrapping.NoWrap) { var t = new TextBlock { Text = s, FontFamily = f, FontSize = size, Foreground = B(col), TextWrapping = w }; TextOptions.SetTextRenderingMode(t, alias ? TextRenderingMode.Alias : TextRenderingMode.Antialias); return t; }
StackPanel V(double sp_, params Control[] c) { var p = new StackPanel { Spacing = sp_ }; p.Children.AddRange(c); return p; }
StackPanel H(double sp_, params Control[] c) { var p = V(sp_, c); p.Orientation = Orientation.Horizontal; return p; }
Border Box(Control c, string bg, string edge, Thickness pad, double th = 2) => new() { Child = c, Background = B(bg), BorderBrush = B(edge), BorderThickness = new(th), Padding = pad, HorizontalAlignment = HorizontalAlignment.Left };
void Save(Control c, string name) { c.Measure(Size.Infinity); c.Arrange(new Rect(c.DesiredSize)); var r = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(c.DesiredSize.Width), (int)Math.Ceiling(c.DesiredSize.Height)), new Vector(96, 96)); r.Render(c); r.Save(name); Console.WriteLine($"{name} {r.PixelSize}"); }
const string prose = "Le 6502 lit l'adresse de départ aux octets $FFFC et $FFFD. Écris-la à l'envers :\nl'octet faible d'abord, puis l'octet fort. « Ça paraît étrange », mais c'est la règle.";
const string code = "reset:  LDX #$FF      ; pile en $01FF\n        TXS\n        LDA #%11111111\n        STA $6002     ; port B en sortie\nloop:   JMP loop";
Control Panel(string label, FontFamily f, double size, double title) {
  Control Tab(string s, bool on) => new Border { Child = T(s, f, size, on ? "#FFFFFF" : "#AAAAAA", true), Background = B(on ? "#2C2D31" : "#26272B"), BorderBrush = B(on ? "#E0C060" : "#3A3B40"), BorderThickness = new(2), Padding = new(8, 6) };
  Control Btn(string s) => Box(T(s, f, size, "#E0C060", true), "#26272B", "#E0C060", new(8, 4));
  return V(8, T(label, inter, 13, "#7FB2F0"), Box(V(12, H(0, Tab("Inventaire", false), Tab("Éditeur", true), Tab("Calculatrice", false), Tab("Jeu d'instructions", false)),
    T("Éditeur", f, title, "#E0C060", true), H(8, Btn("Assembler"), Btn("Écrire la puce"), Btn("Réinitialiser")),
    T("┌──────────────┐\n│ Déjà validé  │\n└──────────────┘", f, size, "#DDDDDD", true),
    T(prose, jb, 14), T(code, jb, 14, "#9FD8A0")), "#1F1F22", "#3A3B40", new(12), 1)); }
Control Sheet(params Control[] c) => new Border { Background = B("#141416"), Padding = new(20), Child = V(24, c) };
Save(Sheet(Panel("A. Unscii 8 à 16 px partout (lettres carrées, C64)", u8, 16, 16), Panel("B. Unscii 16 à 16 px, titre de panneau à 32 px", u16, 16, 32), Panel("C. Spleen 8x16 à 16 px, titre à 32 px", sp, 16, 32),
  Panel("D. Unscii 16 à 16 px, titre de panneau en Unscii 8 à 16 px : voir la ligne suivante", u16, 16, 16), T("Éditeur   Boutique   Arbre des techs", u8, 16, "#E0C060", true)), "polices.png");
Save(Sheet(new Control[] { }.Concat(new[] { 12, 13, 14, 15 }.SelectMany(s => new Control[] { T($"JetBrains Mono {s} px", inter, 13, "#7FB2F0"), T(prose, jb, s), T(code, jb, s, "#9FD8A0") })).ToArray()), "lecture.png");
Control Z(string s, FontFamily f, double z, bool alias, bool snap, double nat) { var t = T(s, f, 16, "#E0C060", alias); if (snap) { var k = Math.Max(1, Math.Ceiling(16 * z / nat - 0.5)); t.FontSize = k * nat; return t; } t.RenderTransform = new ScaleTransform(z, z); t.RenderTransformOrigin = RelativePoint.TopLeft; t.Measure(Size.Infinity); return new Border { Width = t.DesiredSize.Width * z, Height = t.DesiredSize.Height * z, Child = new Canvas { Children = { t } }, HorizontalAlignment = HorizontalAlignment.Left }; }
Control Zs(FontFamily f, double nat, string name) => V(10, new Control[] { T(name, inter, 15, "#7FB2F0") }.Concat(new[] { .7, 1, 1.1, 1.25, 1.3, 1.5, 1.7, 2 }.Select(z => (Control)H(24, new Border { Width = 50, Child = T($"{z * 100:0} %", inter, 13) }, new Border { Width = 300, Child = Z("Éditeur 6502", f, z, true, true, nat) }, new Border { Width = 300, Child = Z("Éditeur 6502", f, z, true, false, nat) }, new Border { Width = 300, Child = Z("Éditeur 6502", f, z, false, false, nat) }))).ToArray());
Save(Sheet(H(24, new Border { Width = 50 }, new Border { Width = 300, Child = T("a. taille nette la plus proche", inter, 13) }, new Border { Width = 300, Child = T("c. pixels inégaux", inter, 13) }, new Border { Width = 300, Child = T("d. lissage", inter, 13) }), Zs(u8, 8, "Unscii 8"), Zs(u16, 16, "Unscii 16")), "zoom.png");
// Netteté mesurée : nombre de couleurs du rendu et blocs de k pixels
foreach (var (n, f, s, k) in new[] { ("unscii-8", u8, 16.0, 2), ("unscii-8", u8, 8.0, 1), ("unscii-8", u8, 24.0, 3), ("unscii-16", u16, 16.0, 1), ("unscii-16", u16, 32.0, 2), ("spleen", sp, 16.0, 1), ("spleen", sp, 32.0, 2), ("unscii-8", u8, 20.0, 1) }) foreach (var al in new[] { true, false }) {
  var c = new Border { Background = Brushes.Black, Child = T("Éditeur 6502 çœ", f, s, "#FFFFFF", al) }; Save(c, "m.png"); using var b = SKBitmap.Decode("m.png"); var cols = new HashSet<uint>(); int bad = 0, x0 = -1, y0 = -1;
  for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) cols.Add((uint)b.GetPixel(x, y));
  var best = int.MaxValue; for (int oy = 0; oy < k; oy++) for (int ox = 0; ox < k; ox++) { bad = 0; for (int y = oy; y + k <= b.Height; y += k) for (int x = ox; x + k <= b.Width; x += k) { var p = b.GetPixel(x, y); for (int d = 0; d < k * k; d++) if (b.GetPixel(x + d % k, y + d / k) != p) { bad++; break; } } best = Math.Min(best, bad); }
  Console.WriteLine($"{n} {s}px alias={al} couleurs={cols.Count} blocs-inegaux({k})={best}"); }
