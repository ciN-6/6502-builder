# Polices pixel libres et netteté dans Avalonia

Recherche pour le ticket #311 (enfant de la carte #310, look rétro 8-bit). Date de recherche : 2026-12-22.

Ce document sépare ce qui est **vérifié** (lu dans la source primaire : licence de la police, documentation ou code Avalonia, métadonnées officielles) de ce qui est **inféré** (déduit, non testé) et de ce qui **n'a pas pu être vérifié**. Aucun fichier de police n'a été installé. La couverture est vérifiée caractère par caractère dans les sources texte des polices quand elles existent (section 1.4). Aucun code du jeu n'a été modifié.

## Question

1. Quelles polices pixel peut-on livrer avec le jeu, avec quelle licence, couvrant les accents français (é è ê ë à â ç î ï ô ù û œ É À Ç « »), les caractères de cadre et de bloc (U+2500 à U+259F), et à quelle taille native ?
2. Quelles polices à chasse fixe nettes pour lire et coder, avec les mêmes critères ?
3. Comment Avalonia rend le texte : peut-on désactiver le lissage, et que devient le rendu aux tailles qui ne sont pas des multiples de la taille native, avec le Zoom des panneaux (50 % à 200 %) et l'échelle Windows (125 %, 150 %) ?
4. Comment embarquer une police dans une application Avalonia ?

## Réponse courte

- **Lissage : `TextOptions.TextRenderingMode="Alias"`** existe dans Avalonia 12 (namespace `Avalonia.Media`, assembly `Avalonia.Base`). Vérifié dans la documentation officielle.
- **Zoom et échelle Windows :** la police pixel est nette quand un de ses pixels couvre un nombre entier de pixels de l'écran. Une police de 8 px affichée à **16 px** l'est aux Zooms 50, 100, 150 et 200 % (section 3.4). À l'échelle Windows 125 %, elle ne l'est pas au Zoom 100 %. **Inféré**, non testé.
- **Embarquement :** `<AvaloniaResource Include="Assets\Fonts\*" />` dans le `.csproj`, puis `FontFamily` en `avares://Assembly/Chemin#Nom de famille`. Vérifié dans la documentation officielle.
- **Polices pixel :** **Unscii** (domaine public, versions 8 et 16 px) est le candidat le plus solide : tous les accents et tous les caractères de cadre et de bloc sont vérifiés. **Spleen** (BSD-2-Clause) les a aussi. Silkscreen et VT323 (OFL 1.1) ont les accents mais **aucun** caractère de cadre. Press Start 2P (OFL 1.1, 8 px) reste non vérifiée.
- **Polices de lecture :** JetBrains Mono (OFL 1.1) a tous les accents et tous les caractères de cadre, vérifié. IBM Plex Mono (OFL 1.1) n'a pas de source texte lisible : couverture non vérifiée.

Le choix final revient à #312, avec l'auteur.

## Méthode

- Métadonnées officielles de Google Fonts (`METADATA.pb`, dépôt `google/fonts`) pour la licence, le concepteur et les sous-ensembles déclarés.
- Licences `OFL.txt` lues dans le même dépôt, pour le nom exact et la ligne de copyright.
- Pages « about » de Fontsource (qui reprennent la description de la police) pour la taille native.
- Documentation Avalonia officielle (`docs.avaloniaui.net`) et page d'API `TextRenderingMode`.
- Code du dépôt : `src/RetroComputer.Presentation/Drawers/Zoom.cs`, `src/RetroComputer.View/Screens/ZoomHost.cs`, `src/RetroComputer.View/RetroComputer.View.csproj` (Avalonia 12.2.1).
- Pas de téléchargement de fichier de police, pas d'installation.

## 1. Polices pixel candidates

### 1.1 Press Start 2P (candidat principal)

- **Licence : SIL Open Font License 1.1.** Vérifié : `OFL.txt` du dépôt `google/fonts` (https://raw.githubusercontent.com/google/fonts/main/ofl/pressstart2p/OFL.txt) et la mention OFL de `METADATA.pb` (https://raw.githubusercontent.com/google/fonts/main/ofl/pressstart2p/METADATA.pb). Copyright : « Copyright 2012 The Press Start 2P Project Authors (cody@zone38.net), with Reserved Font Name "Press Start 2P". » Vérifié.
- **Nom réservé :** la police porte un « Reserved Font Name ». Une version modifiée ne peut pas garder ce nom. Ici, la police serait livrée telle quelle, donc sans problème. Vérifié dans la licence.
- **Concepteur :** CodeMan38 (Cody Boisclair). Vérifié (`METADATA.pb`).
- **Taille native : 8 px et multiples.** Vérifié : Fontsource indique « It works best at sizes of 8px, 16px and other multiples of 8. » (https://fontsource.org/fonts/press-start-2p/about).
- **Couverture :** sous-ensembles déclarés `latin`, `latin-ext`, `cyrillic`, `cyrillic-ext`, `greek`, `menu` (Vérifié, `METADATA.pb`). Fontsource indique « a wide variety of non-ASCII Unicode characters for pan-European use ». Inféré : les accents français sont couverts par le sous-ensemble `latin`. **Non vérifié glyphe par glyphe.**
- **Caractères de cadre U+2500 à U+259F : non vérifié.** Aucune des sources lues ne le mentionne.
- **Dépôt amont : non trouvé.** Le dépôt sur GitHub indiqué par la recherche (`codeman38/Press-Start-2P`) a renvoyé 404. Pas de source de glyphes lisible.

### 1.2 Silkscreen

- **Licence : SIL OFL 1.1.** Vérifié : `OFL.txt` (https://raw.githubusercontent.com/google/fonts/main/ofl/silkscreen/OFL.txt). Copyright : « Copyright 2001 The Silkscreen Project Authors (https://github.com/googlefonts/silkscreen) ». Vérifié.
- **Concepteur :** Jason Kottke. Vérifié (`METADATA.pb`).
- **Couverture :** sous-ensembles `latin`, `latin-ext`, `menu` (Vérifié). Accents : inféré d'après `latin`, non vérifié. Caractères de cadre : **non vérifié**; le dépôt (https://github.com/googlefonts/silkscreen) n'en parle pas.
- **Taille native : non vérifiée.** Ni `METADATA.pb` ni le dépôt ne déclarent de taille. Le dessin de Silkscreen n'est pas confirmé sur une grille de 8 px.

### 1.3 VT323

- **Licence : SIL OFL 1.1.** Vérifié : `OFL.txt` (https://raw.githubusercontent.com/google/fonts/main/ofl/vt323/OFL.txt). Copyright : « Copyright 2011, The VT323 Project Authors (peter.hull@oikoi.com) ». Vérifié.
- **Concepteur :** Peter Hull. Vérifié (`METADATA.pb`).
- **Couverture :** sous-ensembles `latin`, `latin-ext`, `menu`, `vietnamese` (Vérifié). Le dépôt amont (https://github.com/phoikoi/VT323) dit : « I have attempted to support most of the glyphs available on the VT320, but that is a limited set to begin with ». Caractères de cadre : le VT320 en avait, mais **non vérifié** dans cette police.
- **Taille native : non déclarée.** Le dépôt dit que les glyphes ont été dessinés « into a 1:1 pixel grid as a monochrome PNG », sans donner la taille. Inféré : la grille est bien une grille de pixels, mais la taille native en points n'est pas établie.

### 1.4 Couverture vérifiée dans les sources texte

Compté dans les sources des dépôts amont : les 18 caractères accentués et guillemets demandés, et les 160 caractères de U+2500 à U+259F.

| Police | Licence | Source lue | Accents | Cadres et blocs |
|---|---|---|---|---|
| Unscii 8 | domaine public (CC0) | `viznut/unscii`, `fontfiles/unscii-8.hex` | 18/18 | 160/160 |
| Unscii 16 | domaine public (CC0) | `viznut/unscii`, `fontfiles/unscii-16.hex` | 18/18 | 160/160 |
| Spleen 8x16 et 16x32 | BSD-2-Clause | `fcambus/spleen`, fichiers `.bdf` | 18/18 | 160/160 |
| Silkscreen | OFL 1.1 | `googlefonts/silkscreen`, `sources/Silkscreen.glyphs` | 18/18 | 0/160 |
| VT323 | OFL 1.1 | `phoikoi/VT323`, `sources/VT323.glyphs` | 18/18 | 0/160 |
| JetBrains Mono (lecture) | OFL 1.1 | `JetBrains/JetBrainsMono`, `sources/JetBrainsMono.glyphs` | 18/18 | 160/160 |
| Press Start 2P, IBM Plex Mono | OFL 1.1 | pas de source texte trouvée | non vérifié | non vérifié |

- **Unscii** (https://github.com/viznut/unscii) : police matricielle « based on classic system fonts », livrée en TTF et OTF. Ne pas utiliser `unscii-16-full` : elle contient des glyphes d'Unifont, sous GPL. Des variantes de 8 px existent (`thin`, `alt`, `mcr`, `fantasy`), et `tall`.
- **Spleen** (https://github.com/fcambus/spleen) : dessin plus proche d'un terminal que d'un C64. Son auteur présente les versions OTF, générées automatiquement, comme un dernier recours.

Ce tableau prévaut sur les mentions « non vérifié » des sections 1.2, 1.3 et 2.2.

## 2. Polices à chasse fixe pour lire et coder

### 2.1 IBM Plex Mono

- **Licence : SIL OFL 1.1.** Vérifié : mention OFL dans `METADATA.pb` (https://raw.githubusercontent.com/google/fonts/main/ofl/ibmplexmono/METADATA.pb). En-tête de `OFL.txt` lu ; « Plex » est un nom réservé.
- **Concepteurs :** Mike Abbink, Bold Monday. Vérifié.
- **Couverture :** sous-ensembles `latin`, `latin-ext`, `cyrillic`, `cyrillic-ext`, `vietnamese`, `symbols2`, `menu` (Vérifié). Accents : inféré d'après `latin`. Caractères de cadre : **non vérifié**.

### 2.2 JetBrains Mono

- **Licence : SIL OFL 1.1.** Vérifié : mention OFL dans `METADATA.pb` (https://raw.githubusercontent.com/google/fonts/main/ofl/jetbrainsmono/METADATA.pb). En-tête de `OFL.txt` lu.
- **Concepteurs :** JetBrains, Philipp Nurullin, Konstantin Bulenkov. Vérifié.
- **Couverture :** sous-ensembles `latin`, `latin-ext`, `greek`, `cyrillic`, `cyrillic-ext`, `vietnamese`, `menu` (Vérifié). Accents : inféré. Caractères de cadre : **non vérifié**.

## 3. Rendu dans Avalonia

### 3.1 Désactiver le lissage : `TextRenderingMode.Alias` (vérifié)

- Propriété attachée : `TextOptions.TextRenderingMode`. Namespace `Avalonia.Media`, assembly `Avalonia.Base` (paquet `Avalonia`). Source : https://docs.avaloniaui.net/api/avalonia/media/textrenderingmode
- Membres de l'énumération : `Auto`, `Alias`, `Antialias`, `SubpixelAntialias`, `Unspecified`. La doc officielle dit : « `Alias`: Text is rendered without anti-aliasing. » Source : https://docs.avaloniaui.net/docs/graphics-animation/text-options
- Exemple officiel en XAML : `<TextBlock Text="Aliased text" TextOptions.TextRenderingMode="Alias" />`. Source : même page.
- Défaut : la page de guide dit `Auto`, la page d'API dit que `Unspecified` veut dire « le système ou la plateforme choisit ». **Désaccord entre les deux pages de documentation ; non tranché par la source.**
- En code : `TextOptions.SetTextRenderingMode(visual, TextRenderingMode.Alias)`. Le code source lu (https://github.com/AvaloniaUI/Avalonia/blob/master/src/Avalonia.Base/Media/TextOptions.cs) montre que ce setter écrit `visual.TextOptions = visual.TextOptions with { TextRenderingMode = value };`, donc la valeur est stockée sur `Visual.TextOptions` ; la déclaration de la propriété n'était pas dans ce fichier.
- Hinting : la page de guide décrit `TextHintingMode`, dont la valeur par défaut est `Full` (« Maximum pixel-grid alignment for sharpest small text »). Elle avertit que le hinting « can distort glyph shapes ». Source : https://docs.avaloniaui.net/docs/graphics-animation/text-options. Pour une police pixel, le hinting est un risque de déformation à surveiller.
- **Non vérifié :** l'effet réel de `Alias` sur le backend Skia de Windows (aucun rendu testé). Une application de test (`Avalonia.Headless` ne rend pas de pixels) serait nécessaire.

### 3.2 Zoom des panneaux (vérifié dans le code du dépôt)

- `Zoom.cs` : pas de 10, de 50 à 200, défaut 100 ; `Scale(percent) = percent / 100.0`. Niveaux : 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 160, 170, 180, 190, 200.
- `ZoomHost.cs` : le contenu est mis en page dans une zone `room / Factor`, puis un `ScaleTransform(Factor, Factor)` est appliqué en `RenderTransform`. Le texte est donc dessiné par Avalonia puis mis à l'échelle par transformation, et non agrandi comme une image.

Conséquence (**inféré**) : un texte de police pixel à 8 px en logique, vu à 150 %, tombe sur 12 px : un pixel de police vaut 1,5 pixel écran, donc largeurs inégales avec `Alias`. À 200 % : 16 px, chaque pixel vaut 2 pixels écran, rendu net. À 100 % : 8 px, rendu net. À 50 % : 4 px, chaque pixel vaut 0,5 pixel écran, donc pixels perdus ou doublés.

### 3.3 Échelle Windows 125 % et 150 % (inféré, non testé)

- Avalonia rend en pixels physiques ; l'échelle Windows est un facteur de rendu (`RenderScaling`). Non vérifié dans la doc Avalonia lue (la recherche n'a rien trouvé sur `RenderScaling` ni `UseLayoutRounding` pour Avalonia).
- Une police de 8 px en logique à 125 % occupe 10 pixels physiques, donc chaque pixel de la police vaut 1,25 pixel. À 150 %, 12 pixels physiques, chaque pixel vaut 1,5. Les rapports entiers (100 %, 200 %, 300 %) sont les seuls où chaque pixel reste égal.
- Les rapports fractionnaires donnent du flou ou des pixels de largeur inégale, ce qu'on observe sur d'autres toolkits (KDE, GTK). Source comparative seulement : https://blog.gtk.org/2024/03/07/on-fractional-scales-fonts-and-hinting/ ; ce n'est pas Avalonia.
- **Piste à tester :** dessiner la police à des tailles multiples de 8 px en logique (16 px, 24 px…), et tester 125 % et 150 % sur une machine réelle avant de trancher.

### 3.4 Quand la police pixel est nette (inféré, non testé)

Pixels d'écran par pixel de police = taille affichée × Zoom × échelle Windows ÷ taille native. Le résultat doit être entier. Les exemples ci-dessus prennent 8 px affichés ; 16 px affichés donnent bien plus de niveaux nets.

| Échelle Windows | Police native 8 px affichée à 16 px | Police native 16 px affichée à 16 px |
|---|---|---|
| 100 % | Zoom 50, 100, 150, 200 % | Zoom 100, 200 % |
| 125 % | Zoom 80, 120, 160, 200 % | Zoom 80, 160 % |
| 150 % | Zoom 100, 200 % | Zoom 200 % |

- À 125 %, le Zoom par défaut (100 %) n'est pas net : 2,5 pixels d'écran par pixel de police.
- Le Zoom ne touche que le contenu des panneaux. Les onglets, la barre du haut et le menu principal ne subissent que l'échelle Windows.
- L'origine du texte doit aussi tomber sur un pixel entier de l'écran. À vérifier dans le prototype.

## 4. Embarquer une police dans Avalonia (vérifié)

Source : https://docs.avaloniaui.net/docs/styling/custom-fonts

Dans le `.csproj` :

```xml
<AvaloniaResource Include="Assets\Fonts\*" />
```

Dans le XAML, avec le nom de famille interne de la police (pas le nom du fichier) :

```xml
<FontFamily x:Key="PixelFont">avares://MyApp/Assets/Fonts#Press Start 2P</FontFamily>
```

- Le suffixe `#Nom de famille` est **obligatoire**. Sans lui, « the font will silently fall back to the default ».
- Le nom doit correspondre aux métadonnées internes de la police, pas au nom du fichier.
- Pour le projet : l'assembly s'appelle `RetroComputer.View` ; la forme serait donc `avares://RetroComputer.View/Assets/Fonts#Press Start 2P`. Le chemin exact du dossier reste à choisir.
- Autre voie : sous-classer `EmbeddedFontCollection` pour un schéma personnalisé (`fonts:MonSchema#Nom`). La doc de référence est https://docs.avaloniaui.net/docs/guides/styles-and-resources/how-to-use-fonts (documentation v12 citée par la recherche, non relue en entier).
- Un désaccord entre versions de la documentation existe (v11, v12) ; la forme `avares://` ci-dessus est celle de la page de style actuelle.

## Ce qui reste incertain

- **Press Start 2P et IBM Plex Mono** : accents et caractères de cadre non vérifiés.
- **Aspect réel des polices à l'écran** : à juger dans le prototype.
- **Effet réel de `Alias` sur Skia/Windows** : non testé.
- **Défaut de `TextRenderingMode`** : la documentation donne `Auto` dans un endroit et `Unspecified` ailleurs.
- **Rendu aux échelles 125 % et 150 %** : inféré, à mesurer sur une machine réelle.

## Sources

- Press Start 2P, licence : https://raw.githubusercontent.com/google/fonts/main/ofl/pressstart2p/OFL.txt
- Press Start 2P, métadonnées : https://raw.githubusercontent.com/google/fonts/main/ofl/pressstart2p/METADATA.pb
- Press Start 2P, taille native et description : https://fontsource.org/fonts/press-start-2p/about
- Silkscreen, licence : https://raw.githubusercontent.com/google/fonts/main/ofl/silkscreen/OFL.txt
- Silkscreen, métadonnées : https://raw.githubusercontent.com/google/fonts/main/ofl/silkscreen/METADATA.pb
- Silkscreen, dépôt : https://github.com/googlefonts/silkscreen
- VT323, licence : https://raw.githubusercontent.com/google/fonts/main/ofl/vt323/OFL.txt
- VT323, métadonnées : https://raw.githubusercontent.com/google/fonts/main/ofl/vt323/METADATA.pb
- VT323, dépôt : https://github.com/phoikoi/VT323
- IBM Plex Mono, métadonnées : https://raw.githubusercontent.com/google/fonts/main/ofl/ibmplexmono/METADATA.pb
- JetBrains Mono, métadonnées : https://raw.githubusercontent.com/google/fonts/main/ofl/jetbrainsmono/METADATA.pb
- Avalonia, TextRenderingMode (API) : https://docs.avaloniaui.net/api/avalonia/media/textrenderingmode
- Avalonia, options de texte (guide) : https://docs.avaloniaui.net/docs/graphics-animation/text-options
- Avalonia, TextOptions.cs (setter) : https://github.com/AvaloniaUI/Avalonia/blob/master/src/Avalonia.Base/Media/TextOptions.cs
- Avalonia, polices embarquées : https://docs.avaloniaui.net/docs/styling/custom-fonts
- Avalonia, utilisation des polices (v12 citée) : https://docs.avaloniaui.net/docs/guides/styles-and-resources/how-to-use-fonts
- Dépôt du jeu : `src/RetroComputer.Presentation/Drawers/Zoom.cs`, `src/RetroComputer.View/Screens/ZoomHost.cs`, `src/RetroComputer.View/RetroComputer.View.csproj`
- Comparaison fractionnaire (autre toolkit) : https://blog.gtk.org/2024/03/07/on-fractional-scales-fonts-and-hinting/
- Unscii, dépôt et licence : https://github.com/viznut/unscii
- Spleen, dépôt et licence : https://github.com/fcambus/spleen
- JetBrains Mono, source des glyphes : https://github.com/JetBrains/JetBrainsMono/blob/master/sources/JetBrainsMono.glyphs
