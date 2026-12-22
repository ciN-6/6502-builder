# Potentiomètre, 10 kΩ

Un petit ajustable bleu. Entre ses deux extrémités, il y a une résistance fixe de 10 kΩ ; un curseur glisse le long de
celle-ci quand vous tournez le bouton. La position du curseur décide de ce qui en sort : une tension, n'importe où entre
celles des deux extrémités. C'est ainsi que l'on règle le contraste de l'[écran LCD](part:core.lcd-8x1).

## Broches

- [1](pin:core.potentiometer-10k/1) : une extrémité de la résistance.
- [2](pin:core.potentiometer-10k/2) : le curseur. Sur la plaque, il est décalé d'une rangée par rapport aux deux autres.
- [3](pin:core.potentiometer-10k/3) : l'autre extrémité.

Tourné à fond dans un sens, le curseur touche la broche 1 ; à fond dans l'autre, la broche 3. Le bouton tourne sur 280°,
et part du milieu.

## Le diviseur

Le curseur coupe la résistance en deux, `R1` entre la broche 1 et le curseur, `R2` entre le curseur et la broche 3, avec
`R1 + R2 = 10 kΩ`. Avec la broche 1 à 0 V et la broche 3 à 5 V, et rien d'autre qui tire du courant sur le curseur, sa
tension vaut

`V = 5 V × R1 ÷ (R1 + R2)`

Au milieu, cela fait 2,5 V ; aux butées, 0 V ou 5 V. Ce qui est relié au curseur charge le diviseur : une entrée qui ne
prend aucun courant ne change rien, une faible résistance fait chuter la tension.

## Le câbler

| Montage | Broches | Ce que l'on obtient |
|---|---|---|
| Trois fils | 1 à la masse, 3 au +5 V, 2 vers l'entrée | Une tension réglable de 0 V à 5 V |
| Deux fils | 1 et 2 seulement, 3 laissée libre | Une résistance variable, de 0 à 10 kΩ |
| Deux fils, curseur lié à une extrémité | 2 reliée à 3, on utilise 1 et 3 | La même résistance variable, sans extrémité laissée en l'air |

Tournez le bouton pendant que le circuit tourne : la tension suit aussitôt, sans rien reconstruire. Le tourner ne change
pas votre montage, et un essai en cours continue.
