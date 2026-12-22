# Module d'horloge

Une petite carte qui bat la mesure. Elle donne au processeur l'horloge qu'il n'a pas, et vous laisse choisir sa vitesse,
l'arrêter, ou la faire avancer à la main.

## Broches

- [GND](pin:core.clock-module/1) : la masse.
- [+5V](pin:core.clock-module/2) : l'alimentation.
- [CLK](pin:core.clock-module/3) : l'horloge, un signal carré, haut la moitié du temps et bas l'autre moitié. Sans
  alimentation, CLK flotte et le processeur ne voit aucune horloge.

Reliez CLK au [PHI2](pin:core.w65c02s/37) du processeur, et à celui du [65C22](part:core.w65c22) quand il sera là.

## Commandes

| Commande | Ce qu'elle fait |
|---|---|
| Le bouton rotatif | Règle la fréquence : 1, 2 et 5 fois chaque puissance de dix, jusqu'à ce que son modèle permet |
| L'interrupteur | **RUN** bat tout seul ; **STEP** attend le bouton |
| Le bouton-poussoir | En **STEP**, donne une impulsion propre à chaque appui, sans rebond |

## Modèles

| Modèle | Fréquence maximale | Prix |
|---|---|---|
| {core.clock-module.grade.slow.name} | {core.clock-module.grade.slow.frequency} | {core.clock-module.grade.slow.price} |
| {core.clock-module.grade.fast.name} | {core.clock-module.grade.fast.frequency} | {core.clock-module.grade.fast.price} |

Vous commencez avec le lent, qui suffit pour regarder chaque cycle. Le rapide vient plus tard. Un module est un
équipement : vous gardez le modèle acheté. Aucun n'approche les 14 MHz du processeur : le processeur n'est pas la limite.
