# AT28C256

L'AT28C256 est une EEPROM de 256 Kbit : 32 768 octets de mémoire qui gardent leur contenu hors tension, et qui
peuvent être effacés et réécrits. C'est la ROM de votre ordinateur : le programme y vit.

```pinout core.at28c256
```

## Alimentation

[VCC](pin:core.at28c256/28) reçoit +5 V et [GND](pin:core.at28c256/14) la masse. Sans alimentation, ses broches de
données lâchent le bus.

## Adresses et données

- **Adresses** : `A0` à `A14`, 15 lignes, qui choisissent un des 32 768 octets. Le `A15` du processeur n'en fait pas
  partie : c'est la ligne qui dit à la puce quand répondre.
- **Données** : `I/O0` à `I/O7`. La puce les pilote pour montrer l'octet qu'elle lit, ou prend l'octet qu'on lui
  donne à écrire.

Une puce neuve sort de son boîtier effacée : tous les octets valent `$FF`. Une puce coûte {core.at28c256.price}.

## Les trois commandes

Toutes sont actives à l'état bas. La puce ne met un octet sur le bus de données que si elle est sélectionnée et qu'on
lui demande de lire :

| [CE](pin:core.at28c256/20) | [OE](pin:core.at28c256/22) | [WE](pin:core.at28c256/27) | Ce que fait la puce |
|---|---|---|---|
| bas | bas | haut | Lit : pilote l'octet de l'adresse sur I/O0 à I/O7 |
| haut | indifférent | indifférent | Non sélectionnée : lâche le bus de données |
| indifférent | haut | haut | Sortie coupée : lâche le bus de données |
| bas | haut | bas | Écrit l'octet présent sur I/O0 à I/O7 à l'adresse |

Pour l'utiliser comme ROM, reliez [WE](pin:core.at28c256/27) au haut, [OE](pin:core.at28c256/22) au bas, et laissez
le décodage d'adresses piloter [CE](pin:core.at28c256/20). Avec le 74HC00, un inverseur sur A15 donne un CE bas de
`$8000` à `$FFFF` : la ROM répond dans la moitié haute de la mémoire, où se trouve le vecteur de reset en `$FFFC`.

## Temps

| Quoi | Valeur |
|---|---|
| Temps d'accès en lecture | 150 ns au plus après stabilisation de l'adresse |
| Cycle d'écriture d'un octet | 10 ms au plus ; la puce est occupée pendant ce temps |
| Écriture par page | Jusqu'à 64 octets en un cycle, avec au plus 150 µs entre deux octets chargés |
| Endurance | 10 000 cycles d'écriture |

Dans ce jeu, vous ne l'écrivez pas dans le circuit. Gardez WE haut et mettez la puce dans le
[programmateur](part:core.programmer), qui écrit et lit ses 32 768 octets pour vous. Aux vitesses du processeur dans le
jeu, le temps d'accès en lecture n'est jamais une limite.

## Où vont les vecteurs

Le processeur lit ses vecteurs tout à la fin de la mémoire. Avec la ROM en `$8000`, les octets `$7FFA` à `$7FFF` de la
puce sont les vecteurs : `$7FFC` et `$7FFD` portent le vecteur de reset, octet de poids faible d'abord. Une puce pleine
de `$FF` envoie le processeur en `$FFFF`.
