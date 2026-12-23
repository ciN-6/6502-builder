# De la RAM pour la pile

Votre programme est juste, et son `jsr` écrit l'adresse de retour dans une pile qui ne garde rien. Donnez à l'ordinateur ce
qui lui manque : une mémoire où écrire. Vous allez poser une [RAM](part:core.as6c62256), la câbler, et le programme de la
Tech précédente, inchangé, affichera enfin son message.

## Poser la RAM

1. Mettez la Workbench hors tension. Si le courant reste allumé pendant que vous changez le montage, l'ancien texte reste sur
   le LCD et vous ne saurez pas si le nouveau câblage marche.
2. Trouvez de la place pour la RAM à cheval sur la rainure d'une plaque, broche 1 en bas à gauche comme les autres puces. Peu
   importe la plaque : si la vôtre est pleine, ajoutez-en une, ou libérez de la place, en retirant les LED par exemple.

```pinout core.as6c62256 highlight=14,20,22,27,28
```

3. Reliez [VCC](pin:core.as6c62256/28) à un rail **+** et [VSS](pin:core.as6c62256/14) à un rail **−**. VSS est la masse :
   la fiche de la RAM l'appelle ainsi.

## Adresses et données

La RAM a les broches de l'EEPROM aux places de l'EEPROM : on la câble de la même façon.

4. Reliez A0–A14 du processeur à A0–A14 de la RAM : [A0](pin:core.w65c02s/9) à [A0](pin:core.as6c62256/10), et ainsi de suite
   jusqu'à [A14](pin:core.w65c02s/24) et [A14](pin:core.as6c62256/1). Comme sur l'EEPROM, les broches d'adresse ne sont pas dans
   l'ordre le long de la puce : suivez leurs noms.
5. Reliez D0–D7 à DQ0–DQ7 : [D0](pin:core.w65c02s/33) à [DQ0](pin:core.as6c62256/11), jusqu'à
   [D7](pin:core.w65c02s/26) et [DQ7](pin:core.as6c62256/19).

## Quand répond-elle ?

La RAM doit répondre aux adresses `$0000` à `$3FFF`, où est la pile, et se taire ailleurs. Sa seizième ligne d'adresse, A15,
n'est pas une de ses broches : les autres puces s'en chargent.

| Adresses | Qui répond en lecture |
|---|---|
| `$0000`–`$3FFF` | La RAM, 16 Kio de ses 32 |
| `$4000`–`$5FFF` | Personne |
| `$6000`–`$7FFF` | Le 65C22 |
| `$8000`–`$FFFF` | L'EEPROM |

6. Reliez [WE](pin:core.as6c62256/27) au [R/W](pin:core.w65c02s/34) du processeur. La RAM écrit quand le processeur écrit, et
   lit quand il lit. Ne la mettez pas à 1, comme vous l'avez fait pour la ROM.
7. Reliez [OE](pin:core.as6c62256/22) à [A14](pin:core.w65c02s/24) du processeur. A14 est à 0 de `$0000` à `$3FFF` : la sortie de
   la RAM est alors active, et à partir de `$4000` elle ne l'est plus, si bien que la RAM laisse le bus au 65C22 et à l'EEPROM.

OE ne compte pas pour une écriture : une écriture en `$4000`–`$7FFF`, 65C22 compris, va donc aussi dans la moitié haute de la
RAM, que rien ne relit.

## Attendre l'horloge

[CE](pin:core.as6c62256/20) dit à la RAM qu'elle est choisie. Il doit être à 0 quand A15 l'est, pour que la RAM réponde sous
`$8000`, et seulement quand l'horloge est à 1. La vidéo appelle cette broche CS, pour *chip select*. La fiche l'appelle CE, comme
votre EEPROM.

8. Trouvez une porte NAND libre. C'est un troisième 74HC1G00, posé et alimenté comme les autres, ou une porte libre du 74HC00 si
   vous êtes passé à lui : retirez d'abord les fils qui tiennent ses entrées à 1. Reliez ses deux entrées à des sources
   différentes : A15 inversé, la ligne qui va déjà au [CE](pin:core.at28c256/20) de l'EEPROM, et l'horloge, le
   [PHI2](pin:core.w65c02s/37) du processeur.
9. Reliez la sortie de la porte au CE de la RAM.

La RAM est maintenant choisie quand A15 est à 0 et que l'horloge est à 1.

L'horloge est là pour une raison que le jeu ne vous montre pas. La fiche demande que l'adresse reste fixe pendant l'écriture. Un
vrai processeur change son adresse au rythme de l'horloge, et une RAM choisie en permanence pourrait écrire un octet parasite en
chemin. Avec CE qui suit l'horloge, la RAM est sourde pendant que l'adresse change. Le jeu ne simule pas ce délai : ses puces
répondent aussitôt et l'adresse change d'un seul coup, si bien qu'une RAM dont CE est câblé sur A15 seul marche aussi, et la
Tech peut réussir ainsi. Sur une vraie carte, ce serait risqué.

## Le même programme

10. Mettez sous tension et faites un reset, sans toucher à l'EEPROM. Le programme est celui de la Tech précédente, inchangé. Cette
    fois le message s'affiche, un caractère après l'autre, environ 67 secondes après le reset à 10 Hz, contre 45 avant les
    sous-routines : chacun des 18 appels coûte 12 cycles.

Une horloge plus rapide est facultative. Le module de {core.clock-module.grade.fast.frequency} d'*Assembly* montre le message en
une seconde ou deux.

La Tech a deux objectifs. La Validation **Sous-routines** surveille l'Arduino Mega : un `jsr` écrit son adresse de retour, et un
`rts` doit relire la même, 8 fois. La Validation **Message entier** lit le LCD, comme dans *Hello, world! on two lines*. Chacune est
remplie une fois pour toutes, et il faut les deux : l'ancien programme sans `jsr` affiche le message mais n'en remplit qu'une.

## Relire la pile

11. Mettez le module d'horloge en **STEP**, faites un reset, et avancez jusqu'au premier `rts`, en `$807C`. L'Arduino montre le
    `jsr` et le `rts` comme avant. Cette fois la RAM répond.

| Cycle | Adresse | Donnée | R/W | Ce qui se passe |
|---|---|---|---|---|
| 1 | `$807C` | `$60` | r | L'opcode de `rts` |
| 2 | `$807D` | `$8D` | r | L'octet suivant, qu'il n'utilise pas |
| 3 | `$01FD` | — | r | Un cycle interne, sur la pile |
| 4 | `$01FE` | `$11` | r | L'octet de poids faible de l'adresse de retour |
| 5 | `$01FF` | `$80` | r | L'octet de poids fort de l'adresse de retour |
| 6 | `$8011` | `$80` | r | Le dernier octet de l'appel, relu |

Le `rts` retrouve ce que le `jsr` a écrit : l'adresse de retour `$8011`. Il relit cet octet, lui ajoute 1, et le cycle suivant va chercher l'instruction en `$8012`.

## Ce que la pile permet encore

Rien à programmer ici, seulement à savoir.

- Une sous-routine qui modifie A le rend faussé à celui qui l'a appelée. Pour garder A, commencez la sous-routine par `pha`, qui
  met A sur la pile, et finissez-la par `pla`, qui le reprend, juste avant `rts`.
- Un `pha` sans `pla` laisse un octet sur la pile : le `rts` le lit comme une partie de l'adresse de retour et le processeur se
  perd.
- La pile fait 256 octets, soit 128 appels imbriqués : chacun en prend deux. Un 129e appel écrit par-dessus la première adresse
  de retour, et la pile s'écrase elle-même.
