# Capaciteur de 0,1 µF

Un petit disque de céramique sur deux pattes, marqué 104. Il garde un peu de charge et la rend aussitôt : c'est ce qu'il
faut à une puce quand beaucoup de ses sorties basculent ensemble. Il n'a pas de sens : l'une ou l'autre patte peut aller
au plus.

## Le rebond de masse

Quand huit sorties d'une même puce passent de 0 à 1 au même instant, comme le port B d'un [65C22](part:core.w65c22) qui
passe de `$00` à `$FF`, la puce tire d'un coup un courant à travers ses propres pattes et fils d'alimentation. Sa masse
saute un instant, et chaque sortie qu'elle doit tenir à 0 saute avec elle. Une entrée qui agit sur un front, comme le E
d'un LCD ou le PHI2 d'un processeur, prend cette pointe pour une impulsion.

Moins de huit sorties qui montent ensemble ne le font jamais.

## Où le placer

- Une patte sur un rail **+**, l'autre sur un rail **−**.
- À **5 cm** au plus de la puce, soit 20 trous, mesurés de sa patte la plus proche à la broche la plus proche de la puce.

Il protège toutes les puces à cette distance. Plus loin, ou ailleurs qu'entre le plus et le moins, il ne fait rien.

| Distance de la puce | Pointe qui reste sur une sortie tenue à 0 |
|---|---|
| sans Capaciteur | environ 1,9 V : une fausse impulsion |
| 0 mm | environ 0,4 V |
| 10 mm | environ 0,55 V |
| 25 mm | environ 0,8 V |
| 50 mm | environ 1,1 V |

La pointe qui reste est trop petite pour agir, et un [oscilloscope](part:core.oscilloscope) la montre encore. La hauteur
du saut varie d'une plaque à l'autre : sur beaucoup, il est plus petit et passe inaperçu.
