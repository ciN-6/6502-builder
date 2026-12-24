# Modules LCD HD44780 réels (8x1, 8x2, 16x2) : brochage, comportement, contraste

Recherche pour le ticket #240 (enfant de la carte #239). Recherche faite le 2026-12-21.

## Question

Quels modules LCD à caractères compatibles HD44780 peut-on acheter en 8x1, 8x2 et 16x2, et comment se comportent-ils vus de leurs broches ? Le 8x2 et le 8x1 sont les deux formats retenus pour le jeu, le 16x2 sert de comparaison.

## Réponse courte

- **8x1** : Newhaven **NHD-0108BZ-RN-GBW** (contrôleur ST7066U, sans rétroéclairage, 14 broches). Hantronix **HDM08111H-1** est une autre référence 8x1 (14 broches au pas de 2,54 mm). Aucun 8x1 à deux moitiés de 4 caractères n'a pu être confirmé.
- **8x2** : Newhaven **NHD-0208BZ-FL-YBW** (ST7066U, rétroéclairage jaune-vert, 14 broches, 2x7 recommandé). Winstar **WH0802A-NYG-JT** (sans rétroéclairage, 14 broches, environ 5,66 GBP HT en 1 pièce chez Rapid).
- **16x2** (comparaison) : Newhaven **NHD-0216BZ-RN-GBW** (ST7066U, sans rétroéclairage, 16 broches en 1x16, 2,54 mm).
- **Breadboard** : les deux modules Newhaven de 8 caractères ont une rangée double 2x7 au pas de 2,54 mm (numéros 1-2 et 13-14 face à face sur le dessin). Elle ne se plante pas directement : dans un sens comme dans l'autre, des broches tombent sur la même bande de 5 trous, et l'écart de 2,54 mm entre les rangées n'enjambe pas la rainure centrale de 7,62 mm (déduction géométrique). Il faut des fils ou un adaptateur. Le 16x2, en rangée simple 1x16, se plante.
- **Décalage** : le contrôleur sait décaler l'affichage (instruction « Cursor or display shift », bit S en entrée de mode). Avec N=0, la mémoire DDRAM contient 80 caractères (00h à 4Fh), dont 8 visibles.
- **Réponse de la LCD** : 120 ms à 150 ms (8x1) ; 150 à 250 ms en montée et 200 à 300 ms en descente (8x2 et 16x2). Un défilement plus rapide qu'environ 3 à 4 pas par seconde se lit mal (déduction).
- **Contraste** : V0 se règle entre GND et VDD via un potentiomètre de 10 kΩ (fiche Winstar). La tension utile fait environ 0,5 V à 25 °C, pour un VDD-V0 d'au moins 4,5 V (fiche Winstar).
- **Potentiomètres** : Bourns 3296W-1-103LF (10 kΩ, réglage dessus) est affiché à 2,53 USD chez DigiKey, avec le brochage non vérifié. Piher PT-10 LH 10K est en pas de 2,5 mm (pas 2,54 mm exact), donc d'implantation limite.

## Tableau comparatif

| Format | Référence exemple | Contrôleur | Broches | Mécanique (module) | Zone visible | Rétroéclairage | Prix / stock (relevé 2026-12-21) | Sources |
|---|---|---|---|---|---|---|---|---|
| 8x1 | NHD-0108BZ-RN-GBW | ST7066U | 14, 2x7 recommandé au pas 2,54 mm | non extrait de la fiche | non extrait de la fiche | aucun | 8,55 "Now" (devise incertaine, données structurées en CAD), "IN STOCK" avec avis de faible stock | [page produit](https://www.newhavendisplay.com/nhd0108bzrngbw-p-197.html), [fiche Newhaven](https://newhavendisplay.com/content/specs/NHD-0108BZ-RN-GBW.pdf) |
| 8x1 | HDM08111H-1 (Hantronix) | HD44780 ou équivalent (indiqué) | 14, pas 2,54 mm | 54,0 x 37,0 x 10,0 mm | 32,0 x 16 mm | EL en option | non relevé | [fiche Hantronix (Mouser)](https://static.datasheets.com/doc/19708015-hantronix-hdm08111h-1-001p-ds.pdf) |
| 8x2 | NHD-0208BZ-FL-YBW | ST7066U | 14, 2x7 recommandé au pas 2,54 mm | 58 x 32 x 13,5 mm | 38 x 16 mm (zone active 27,81 x 11,48 mm) | jaune-vert, A/K, 4,1 V, 60 mA | 8,13 affiché (devise CAD dans les données), "IN STOCK" avec avis de faible stock | [page produit](https://www.newhavendisplay.com/nhd0208bzflybw-p-262.html), [fiche](https://newhavendisplay.com/content/specs/NHD-0208BZ-FL-YBW.pdf) |
| 8x2 | WH0802A-NYG-JT (Winstar) | ST7066U (selon la fiche) | 14 (brochage fiche) ; rangée non vérifiée | 58,0 x 32,0 x 8,9 mm max | 38,0 x 16,0 mm | sans (NYG) | 5,66 GBP HT (1+), 39 en stock, date non affichée | [fiche Winstar](https://static.rapidonline.com/pdf/57-2212_v1.pdf), [Rapid Electronics](https://www.rapidonline.com/winstar-8-x-2-alphanumeric-lcd-displays-500158) |
| 16x2 (comparaison) | NHD-0216BZ-RN-GBW | ST7066U | 16, 1x16 recommandé au pas 2,54 mm | 84 x 44 x 9 mm | 64,5 x 16,4 mm | sans | 8,66 USD (1 pièce), 93 en stock, délai 16 semaines | [DigiKey](https://www.digikey.com/en/products/detail/newhaven-display-intl/NHD-0216BZ-RN-GBW/4022823), [fiche](https://newhavendisplay.com/content/specs/NHD-0216BZ-RN-GBW.pdf) |

Les prix sont des instantanés affichés sans date sur les pages. Ils doivent être revérifiés avant tout achat.

## Brochage et mécanique

### Brochage commun HD44780 (14 broches sans rétroéclairage)

| Broche | Symbole | Rôle | Source |
|---|---|---|---|
| 1 | VSS | masse | [fiche 8x2 Newhaven](https://newhavendisplay.com/content/specs/NHD-0208BZ-FL-YBW.pdf) |
| 2 | VDD | alimentation logique, 5,0 V (la fiche 8x1 écrit « +3,3 V » en un endroit et « 5,0 V » ailleurs, incohérence) | fiches Newhaven 8x1 et 8x2 |
| 3 | V0 | contraste | idem |
| 4 | RS | 0 = commande, 1 = donnée | idem |
| 5 | R/W | 1 = lecture, 0 = écriture | idem |
| 6 | E | validation, front descendant | idem ; « Falling edge triggered » |
| 7-10 | DB0-DB3 | bus bas (inutilisés en 4 bits) | idem |
| 11-14 | DB4-DB7 | bus haut | idem |
| 15-16 | A (LED+), K (LED-) | rétroéclairage, si présent | fiche 8x2 : 4,1 V, 60 mA |

Pour le 16x2 NHD-0216BZ-RN-GBW, les broches 15 et 16 sont NC (fiche Newhaven 16x2).

### Format 8x1

- Newhaven NHD-0108BZ-RN-GBW : 14 broches, 2x7 recommandé au pas 2,54 mm, sans rétroéclairage. Dimensions et zone visible non extraites de la fiche. Source : [page produit](https://www.newhavendisplay.com/nhd0108bzrngbw-p-197.html) (2x7) et [fiche](https://newhavendisplay.com/content/specs/NHD-0108BZ-RN-GBW.pdf) (« Recommended LCD connector: 2.54mm pitch pins »).
- Hantronix HDM08111H-1 : 14 broches au pas de 2,54 mm, module 54,0 x 37,0 x 10,0 mm, zone visible 32,0 x 16 mm, rétroéclairage EL en option. La fiche ne permet pas de confirmer si les broches sont en rangée simple ou double ; **rangée non vérifiée**. Source : [fiche Hantronix](https://static.datasheets.com/doc/19708015-hantronix-hdm08111h-1-001p-ds.pdf).
- Référence « rangée simple » 8x1 : **non confirmée**. Crystalfontz (CFAH0801Z) et Blaze sont cités dans les résultats de recherche, mais leurs fiches n'ont pas été lues.

### Format 8x2

- Newhaven NHD-0208BZ-FL-YBW : 14 broches, 2x7 recommandé au pas 2,54 mm (« 5. Recommended Pin Header: 2x7pin 2.54mm pitch »), module 58 x 32 x 13,5 mm, zone visible 38 x 16 mm, zone active 27,81 x 11,48 mm. Source : [fiche](https://newhavendisplay.com/content/specs/NHD-0208BZ-FL-YBW.pdf), [page produit](https://www.newhavendisplay.com/nhd0208bzflybw-p-262.html).
- Les variantes Newhaven « AZ » du 8x2 sont en 2x8 (16 broches) selon les pages produits des variantes AZ-RN-GBW et AZ-FL-YBW (résultats de recherche, non lues). Source : [recherche](https://www.newhavendisplay.com/nhd0208azflybw-p-259.html) (non lue).
- Winstar WH0802A-NYG-JT : fiche de 14 broches (VSS, VDD, VO, RS, R/W, E, DB0-DB7), sans rétroéclairage, module 58,0 x 32,0 x 8,9 mm max. Rangée non extraite. Source : [fiche Winstar](https://static.rapidonline.com/pdf/57-2212_v1.pdf). La variante YYH-JT (rétroéclairée) ajoute des broches A et K ; non vérifié.

### Format 16x2 (comparaison)

- NHD-0216BZ-RN-GBW : 16 broches en 1x16 recommandé au pas 2,54 mm, module 84 x 44 x 9 mm, zone visible 64,5 x 16,4 mm. La fiche écrit « 1x16 Duty » pour le mode de commande, ce qui semble une coquille. Source : [fiche](https://newhavendisplay.com/content/specs/NHD-0216BZ-RN-GBW.pdf), [DigiKey](https://www.digikey.com/en/products/detail/newhaven-display-intl/NHD-0216BZ-RN-GBW/4022823).

### Breadboard

- Rangée double 2x7 au pas de 2,54 mm : pas d'implantation directe. Les deux rangées sont à 2,54 mm l'une de l'autre et la rainure centrale en fait 7,62 ; parallèles à la rainure, les broches face à face partagent une bande de 5 trous ; perpendiculaires, les 7 broches d'une rangée se suivent sur les mêmes bandes. Déduction géométrique, les fiches n'en parlent pas.
- Le 16x2 en rangée simple 1x16 pose moins de problème de court-circuit, mais occupe une bande longue.

## Adresses DDRAM

Source principale : [HD44780U](https://cdn.sparkfun.com/assets/9/5/f/7/b/HD44780.pdf), section « Set DDRAM Address » (p. 29) et figures 8, 19, 20.

- **N = 0 (1 ligne)** : adresses 00h à 4Fh, soit 80 caractères. Seuls 8 sont visibles sur un 8x1, 16 sur un 16x1. Source : HD44780U p. 29 et p. 39 (« the RAM can store data for 80 characters »).
- **N = 1 (2 lignes)** : ligne 1 de 00h à 27h (40 caractères), ligne 2 de 40h à 67h. Source : HD44780U p. 29.
- **8x2** : visibles 00h-07h (ligne 1) et 40h-47h (ligne 2). Source : fiche Newhaven 8x2, « DDRAM Address ».
- **16x2** : 00h-0Fh et 40h-4Fh. Source : fiche Newhaven 16x2.
- **8x1** : 00h-07h. Source : fiche Newhaven 8x1 (« 00 01 02 03 04 05 06 07 »).
- **Réglage N** : le bit N sert à choisir le nombre de lignes. Un 8x1 réglé à N=1 n'affiche plus une ligne continue : la ligne 2 commence à 40h. Un 8x2 réglé à N=0 n'affiche que la ligne 1 et perd la moitié de l'écran. Source : HD44780U p. 29 (Function set, « N: Sets the number of display lines »). Le comportement exact sur un module réel est déduit.
- **Module câblé autrement** : HD44780U p. 36 (Figure 20) indique que les adresses DDRAM pour 4 caractères x 2 lignes et 16 caractères x 1 ligne sont **les mêmes que la figure 19**. La figure elle-même n'a pas été extraite, donc la correspondance exacte est **non vérifiée**.
- **8x1 en deux moitiés de 4 caractères** : aucun trouvé. Le Newhaven 8x1 n'en est pas un : sa fiche donne les adresses 00h à 07h d'affilée et un rapport cyclique de 1/8, celui d'une seule ligne (N = 0). Le câblage en deux moitiés concerne des 16x1 (source secondaire : [industrialmonitordirect](https://industrialmonitordirect.com/blogs/knowledgebase/16x1-lcd-only-shows-first-8-characters-fix-displaytech-addressing)).

### Décalage sur un 8x1

Source : HD44780U, Table 7 (p. 29, « Shift Function ») et Table 11 (p. 40-41).

- Instruction « Cursor or display shift » : S/C = 1 et R/L = 0 décale tout l'affichage à gauche (le curseur suit) ; S/C = 1 et R/L = 1 à droite ; S/C = 0 décale seulement le curseur, sans modifier la DDRAM.
- Mode d'entrée S = 1 : l'écriture décale l'affichage (sens selon I/D). Avec I/D = 1, l'affichage glisse vers la gauche ; le curseur paraît immobile. Le datasheet dit : « it will seem as if the cursor does not move but the display does ».
- Avec N = 0, un décalage à gauche fait passer la fenêtre de 00h-07h à 01h-08h ; un décalage à droite, à 4Fh, 00h-06h. Source : HD44780U, figure 3 (« 1-Line by 8-Character Display Example », p. 10).
- Retour à 00h : l'instruction « Return home » (0x02) remet la fenêtre à 00h sans toucher à la DDRAM.
- La fenêtre boucle donc sur les 80 caractères : un message défile en rond avec 80 décalages par tour. Sur un 8x2, chaque ligne boucle sur ses 40 caractères (figure 5, p. 11).

### Décalage sur un 8x2

- L'adresse de début de la ligne 2 est **40h** (fiche HD44780U p. 29 ; fiche Newhaven 8x2).
- Un décalage s'applique aux deux lignes en même temps. Une ligne ne se décale pas dans l'autre. Source : HD44780U, « Cursor or Display Shift » (p. 27) et « Instruction and Display Correspondence » (p. 39).

## Contrôleur (HD44780U, ST7066U)

Source : [HD44780U](https://cdn.sparkfun.com/assets/9/5/f/7/b/HD44780.pdf), sauf mention contraire. Les 8x1 et 8x2 Newhaven utilisent le ST7066U, présenté comme compatible HD44780 (fiches Newhaven). Le ST7066U n'a pas été lu directement : les écarts éventuels avec le HD44780U sont **non vérifiés**.

### Instructions et durées (fOSC = 270 kHz)

| Instruction | Code (RS R/W DB7..DB0) | Durée max | Source |
|---|---|---|---|
| Clear display | 0 0 0000 0001 | 1,52 ms | fiche 8x1 Newhaven « Clear Display 1.52ms » ; fiche Winstar « 1.52ms » ; HD44780U Table 6 p. 24 |
| Return home | 0 0 0000 001x | 1,52 ms | HD44780U p. 24 |
| Entry mode set | 0 0 0000 01 I/D S | 37 µs | HD44780U p. 24 |
| Display on/off | 0 0 0000 1 D C B | 37 µs | HD44780U p. 24 |
| Cursor/display shift | 0 0 0001 S/C R/L xx | 37 µs | HD44780U p. 24 |
| Function set | 0 0 001 DL N F xx | 37 µs | HD44780U p. 24 |
| Set CGRAM address | 0 0 01 AAAAAA | 37 µs | HD44780U p. 24 |
| Set DDRAM address | 0 0 1 AAAAAAA | 37 µs | HD44780U p. 24 |
| Read busy flag + AC | 0 1 BF AAAAAAA | 0 µs | HD44780U p. 24 |
| Write data | 1 0 DDDDDDDD | 37 µs (tADD = 4 µs) | HD44780U p. 25 |
| Read data | 1 1 DDDDDDDD | 37 µs (tADD = 4 µs) | HD44780U p. 25 |

À 250 kHz, les 37 µs deviennent 40 µs (HD44780U p. 25). Le datasheet donne « 37 µs × 270 / 250 = 40 µs ».

### Cycle de l'interface E

Valeurs de la fiche HD44780U p. 52 (VCC 4,5-5,5 V) et p. 49 (VCC 2,7-4,5 V). Le 5 V est le cas du jeu.

| Paramètre | 4,5-5,5 V | 2,7-4,5 V |
|---|---|---|
| Durée de cycle E (tcycE) | 500 ns min | 1000 ns min |
| Largeur d'impulsion E haute (PWEH) | 230 ns min | 450 ns min |
| Temps de montée/descente E | 20 ns max | non précisé |
| Adresse RS/R-W vers E (tAS) | 40 ns min | 60 ns min |
| Maintien adresse (tAH) | 10 ns min | 20 ns min |
| Donnée vers E (tDSW), écriture | 80 ns min | 195 ns min |
| Maintien donnée (tH), écriture | 10 ns min | 10 ns min |
| Donnée valide après E (tDDR), lecture | 160 ns max | non précisé |
| Maintien donnée lue (tDHR) | 5 ns min | non précisé |

- **Front qui prend la donnée** : le descendant de E, « Falling edge triggered » (fiche Newhaven 8x1/8x2/16x2 ; HD44780U figure 25, tH après tEf).
- Le ST7066U (fiche Winstar) donne un cycle E de 1200 ns et une impulsion de 140 ns, valeurs différentes ; **non vérifié** pour le 5 V sur le ST7066U.

### Busy flag et lecture d'adresse

- Lecture RS=0, R/W=1 : DB7 = BF, DB6..DB0 = AC (HD44780U p. 24).
- Quand BF = 1, le module travaille. « The next instruction will not be accepted until BF is reset » (HD44780U p. 29 : Read busy flag). Les écritures suivantes ne sont pas acceptées tant que BF reste à 1. Ce qui se passe exactement dans le module (perte, file, corruption) n'est pas décrit : **non vérifié**.
- En 4 bits, la lecture du busy flag demande deux cycles, avec l'ordre de nibbles haut puis bas (HD44780U p. 22).

### Initialisation interne à la mise sous tension

Source : HD44780U p. 23 (« Initializing by Internal Reset Circuit »), figure 28 (p. 59).

- Conditions : VCC monte entre 0,1 ms et 10 ms ; VCC doit passer à 4,5 V ; le temps d'arrêt tOFF est d'au moins 1 ms.
- Séquence interne : display clear ; function set 8 bits, 1 ligne, 5x8 ; display off ; entry mode I/D = 1, S = 0.
- BF reste à 1 pendant 10 ms après que VCC atteint 4,5 V.
- Si les conditions ne sont pas remplies, il faut une initialisation par instructions (p. 45-46).
- Avant initialisation, la fiche indique « Initialized. No display. » (Table 11, étape 1, p. 40) : affichage éteint. En pratique, `Docs/transcripts/stage-4.md` montre qu'un contraste trop fort assombrit l'écran avant toute instruction ; l'aspect exact est à trancher, pas donné par les fiches.

### Initialisation par instructions

Source : HD44780U figure 23 (8 bits, p. 45) et figure 24 (4 bits, p. 46).

- 8 bits : attendre plus de 15 ms après VCC à 4,5 V (40 ms après VCC à 2,7 V), puis `0011xxxx`, attendre plus de 4,1 ms, puis `0011xxxx`, attendre plus de 100 µs, puis `0011xxxx`, puis function set, display off, clear, entry mode.
- 4 bits : mêmes trois `0011` (sur DB7..DB4), puis `0010` pour passer en 4 bits, puis function set `0010 NF xx` (en deux nibbles), display off, clear, entry mode. Les nibbles sont envoyés poids fort puis poids faible.
- BF ne peut pas être lu avant les premières instructions de cette séquence (« BF cannot be checked before this instruction », figure 23 et 24).

### Modes 8 et 4 bits

- 8 bits : DB0-DB7 utilisés ; DL = 1.
- 4 bits : seuls DB4-DB7 ; DL = 0. Donnée envoyée en deux fois (haut puis bas). Source : HD44780U p. 22 et Table 12 (p. 42).
- Le réglage 4 bits se fait à l'initialisation. Après la fonction set, il ne faut plus la réexécuter sauf pour changer le mode de bus (HD44780U p. 27, note « Perform the function at the head of the program »).

### Table de caractères

- HD44780U : deux ROM courantes, **A00** (police japonaise) et **A02** (police européenne), d'après le tableau de commande de la fiche ; la table 4 donne les codes de l'A00. La police du ST7066U monté sur les modules Newhaven n'est pas vérifiée.
- Le ST7066U et le KS0066 ne sont pas lus. **Non vérifié**.

## Contraste (V0)

### Tension utile à 5 V

- Fiche Newhaven 8x1 : VDD-V0 = 4,4 V typique à VDD = 5,0 V, plage 4,2 à 4,6 V. Cela donne V0 entre environ 0,4 V et 0,8 V. La même fiche écrit « approx. 0.0V » pour V0 : incohérence, la valeur calculée est celle qui compte. Source : [fiche 8x1](https://newhavendisplay.com/content/specs/NHD-0108BZ-RN-GBW.pdf).
- Fiche Newhaven 8x2 et 16x2 : V0 « approx. 0.6V ». Source : [fiche 8x2](https://newhavendisplay.com/content/specs/NHD-0208BZ-FL-YBW.pdf), [fiche 16x2](https://newhavendisplay.com/content/specs/NHD-0216BZ-RN-GBW.pdf).
- Fiche Winstar WH0802A : VDD-V0 au moins 4,5 V à 25 °C, au moins 3,5 V à 70 °C, avec VDD = 5 V. V0 se règle donc entre 0 V et 0,5 V à 25 °C, et jusqu'à 1,5 V à 70 °C. Source : [fiche Winstar](https://static.rapidonline.com/pdf/57-2212_v1.pdf), section « Electrical Characteristics ».
- Note de la fiche HD44780U (figure 21, p. 37) : la tension de V0 vient d'un diviseur résistif interne ; le datasheet ne donne pas de plage utile en volts.

### Extrêmes

- Trop de tension sur V0 (V0 proche de VDD, donc VDD-V0 trop faible) : contraste très faible, écran pâle ou vide. Déduit de la fiche Winstar (la tension est définie par le taux de contraste maximal Vop).
- Trop peu de tension (V0 proche de GND dans le cas 5 V, donc VDD-V0 trop élevé) : écran noir, sans contraste. Non vérifié sur une fiche précise.
- La note Newhaven « Voltage Generating Circuits for LCD Contrast Control » dit qu'une variation de cette tension se voit tout de suite à l'écran. Elle recommande une tension stable à plus de 200 mV près et un ondulement inférieur à 100 mV (source : [note Newhaven](https://www.newhavendisplay.com/app_notes/LCD_Contrast_Voltage_Circuits.pdf)).

### Courant tiré par V0

- Non donné par la fiche HD44780U ni par les fiches modules. **Non vérifié**.
- Calcul de borne haute : un potentiomètre de 10 kΩ entre VDD (5 V) et GND laisse passer au plus 5 V / 10 kΩ = 0,5 mA (calcul, pas une valeur de fiche). Le courant réel vers V0 est bien plus faible, car V0 est une entrée à haute impédance du module.

### Montage du potentiomètre

- Fiche Winstar, figure « Block Diagram » : potentiomètre de **10 kΩ à 20 kΩ** entre VDD et VSS, curseur sur VO (broche 3). Source : [fiche Winstar](https://static.rapidonline.com/pdf/57-2212_v1.pdf).
- Fiche Newhaven 8x2 et 16x2 : broche 3 V0 « Adj Power Supply », sans valeur de potentiomètre donnée.
- Note Newhaven sur les 10 kΩ à 20 kΩ : la fiche de contraste Newhaven (charge pump) donne un exemple avec un potentiomètre 10 kΩ pour une tension négative. Le montage ici est un diviseur positif, il ne se transpose pas tel quel.

### Potentiomètres réels

| Référence | Valeur | Réglage | Brochage / pas | Prix (date de relevé) | Source |
|---|---|---|---|---|---|
| Bourns 3296W-1-103LF | 10 kΩ | dessus (top) | pas non relevé sur DigiKey ; fiche Bourns non accessible | 2,53 USD en tube, 25 947 en stock, délai 15 semaines (relevé 2026-12-21) | [DigiKey](https://www.digikey.com/en/products/detail/bourns-inc/3296W-1-103LF/1088045) |
| Piher PT-10 LH 10K | 10 kΩ, 0,15 W, 220° | non vérifié | pas de contact 2,5 mm (RM 5/2.5 ; pas 2,54 exact non confirmé) | non relevé (page Buerklin refusée, HTTP 403) | [Buerklin (résultat de recherche)](https://www.buerklin.com/en/p/piher/trimmer-potentiometers/pt-10-lh-10k/66E642/?view=GRID) |

- Le 3296W est un potentiomètre à trois broches. Son pas exact au 2,54 mm n'est **pas vérifié** (fiche Bourns non accessible pendant la recherche).

## Temps de réponse du cristal liquide

Fiches fabricants, pour un écran à 25 °C :

| Module | Montée (Tr) typ / max | Descente (Tf) typ / max | Source |
|---|---|---|---|
| NHD-0108BZ-RN-GBW (8x1) | 120 / 150 ms | 120 / 150 ms | [fiche Newhaven 8x1](https://newhavendisplay.com/content/specs/NHD-0108BZ-RN-GBW.pdf) (colonnes lues en texte brut, à confirmer) |
| NHD-0208BZ-FL-YBW (8x2) | 150 / 250 ms | 200 / 300 ms | [fiche Newhaven 8x2](https://newhavendisplay.com/content/specs/NHD-0208BZ-FL-YBW.pdf) |
| NHD-0216BZ-RN-GBW (16x2) | 150 / 250 ms | 200 / 300 ms | [fiche Newhaven 16x2](https://newhavendisplay.com/content/specs/NHD-0216BZ-RN-GBW.pdf) |
| WH0802A-NYG-JT (Winstar 8x2) | 150 / 200 ms | 150 / 200 ms | [fiche Winstar](https://static.rapidonline.com/pdf/57-2212_v1.pdf) (colonne typ/max non lisible sans ambiguïté) |

Conséquence (déduction, pas une valeur de fiche) : avec un temps de montée et de descente d'environ 150 à 300 ms, un défilement à plus de 3 ou 4 pas par seconde se lit mal. Le caractère « fantôme » reste visible plusieurs centaines de millisecondes.

## Points non vérifiés

- Dimensions de module et de zone visible du 8x1 Newhaven : elles sont sur le dessin de la fiche (p. 3), à lire à l'œil.
- Rangée (simple ou double) et ordre exact des broches du WH0802A-NYG-JT et du HDM08111H-1.
- Quel adaptateur 2x7 vers breadboard se vend, et à quel prix.
- Correspondance exacte de la figure 20 du HD44780U (adresses de 4x2 et 16x1).
- Comportement exact sur une écriture pendant BF = 1 au-delà de la phrase « will not be accepted ».
- Courant tiré par V0, et effets visuels précis aux extrémités de la plage V0.
- Pas et brochage du potentiomètre Bourns 3296W en version breadboard, et tout prix de Piher PT-10 (page Buerklin refusée).
- Fiche ST7066U (écart éventuel avec le HD44780U).
- Dates des prix : les pages ne donnent pas de date ; les chiffres sont ceux du jour de la recherche.

## Sources

- HD44780U (Hitachi) : https://cdn.sparkfun.com/assets/9/5/f/7/b/HD44780.pdf (texte extrait localement, pages citées d'après la pagination imprimée).
- Newhaven NHD-0108BZ-RN-GBW : https://newhavendisplay.com/content/specs/NHD-0108BZ-RN-GBW.pdf ; https://www.newhavendisplay.com/nhd0108bzrngbw-p-197.html
- Newhaven NHD-0208BZ-FL-YBW : https://newhavendisplay.com/content/specs/NHD-0208BZ-FL-YBW.pdf ; https://www.newhavendisplay.com/nhd0208bzflybw-p-262.html
- Newhaven NHD-0216BZ-RN-GBW : https://newhavendisplay.com/content/specs/NHD-0216BZ-RN-GBW.pdf ; https://www.digikey.com/en/products/detail/newhaven-display-intl/NHD-0216BZ-RN-GBW/4022823
- Newhaven, note « Voltage Generating Circuits for LCD Contrast Control » (2013) : https://www.newhavendisplay.com/app_notes/LCD_Contrast_Voltage_Circuits.pdf
- Winstar WH0802A-NYG-JT (fiche) : https://static.rapidonline.com/pdf/57-2212_v1.pdf ; prix : https://www.rapidonline.com/winstar-8-x-2-alphanumeric-lcd-displays-500158
- Hantronix HDM08111H-1 : https://static.datasheets.com/doc/19708015-hantronix-hdm08111h-1-001p-ds.pdf
- Bourns 3296W : https://www.digikey.com/en/products/detail/bourns-inc/3296W-1-103LF/1088045 (fiche Bourns non accessible)
- Piher PT-10 : https://www.buerklin.com/en/p/piher/trimmer-potentiometers/pt-10-lh-10k/66E642/?view=GRID (page refusée, HTTP 403 ; données issues de l'extrait de recherche)
