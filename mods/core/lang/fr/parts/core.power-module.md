# Module d'alimentation 5 V

Une petite carte prête à l'emploi qui alimente votre montage : c'est l'alimentation, elle n'a donc pas de broche
d'alimentation à elle. Elle coûte {core.power-module.price}.

## Broches

- [+5V](pin:core.power-module/1) : impose +5 V.
- [GND](pin:core.power-module/2) : impose la masse, 0 V.

Les deux broches sont espacées de 100 mils, sur une seule rangée. La carte reste libre sur l'établi ou s'enfiche dans la
[plaque d'essai](part:core.breadboard).

## L'utiliser

Reliez +5V à un rail **+** et GND à un rail **−** de la plaque, puis reliez chaque puce aux rails. L'établi doit être
sous tension : la LED de la carte s'allume tant qu'elle alimente le montage.

Toute puce qui a besoin d'alimentation la prend sur ces rails : le processeur sur [VDD](pin:core.w65c02s/8) et
[VSS](pin:core.w65c02s/21), la mémoire sur [VCC](pin:core.at28c256/28) et [GND](pin:core.at28c256/14). Une puce dont
l'alimentation n'est pas reliée ne fonctionne pas, et ses sorties lâchent.

## Ce qui le grille

Le module tient 1 A. Relier sa broche +5V, directement ou par un rail, à la masse d'une alimentation (sa propre broche
GND, ou les rails **−** d'une [plaque d'essai](part:core.breadboard) alimentée) le court-circuite : il débite 3 A et
**grille au bout d'une demi-seconde**, quelle que soit l'alimentation en face ; les deux grillent quand les deux tiennent
la ligne. Pendant ce temps, les puces de cette ligne perdent leur alimentation. Un module grillé ne pilote plus rien et
sa LED s'éteint ; il compte comme grillé, donc il est marqué et perdu si vous le retirez.
