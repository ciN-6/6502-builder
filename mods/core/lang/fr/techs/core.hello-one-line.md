# Hello, world! sur une ligne

Des LED montrent des bits ; un écran montre du texte. Le [LCD 8×1](part:core.lcd-8x1) a son propre petit contrôleur : vous
lui envoyez des octets, il dessine les caractères. C'est une rangée de 8 cases, et `Hello, world!` compte 13 caractères : il
faudra faire défiler le message.

Il vous faut le LCD, un [potentiomètre](part:core.potentiometer-10k) et 15 fils.

## L'alimentation

La carte ne nomme pas ses broches : la broche 1 est en haut à gauche du connecteur, la 2 à côté, la 3 sous la 1, et ainsi de
suite jusqu'à la 14.

1. Posez le LCD à côté de la plaque d'essai ; son connecteur reçoit des fils, comme celui de l'Arduino.
2. Reliez [VSS](pin:core.lcd-8x1/1) à un rail **−** et [VDD](pin:core.lcd-8x1/2) à un rail **+**.

## Régler le contraste

[V0](pin:core.lcd-8x1/3) règle le contraste : plus elle est proche de la masse, plus les points sont sombres. Réglez-le
maintenant, avant d'écrire le moindre programme pour le LCD : un écran vide ne sera plus un mystère ensuite.

3. Enfichez le potentiomètre sur la plaque d'essai. Reliez sa [broche 1](pin:core.potentiometer-10k/1) à un rail **−** et son
   curseur, la [broche 2](pin:core.potentiometer-10k/2), à V0. Sa broche 3 reste libre.
4. Mettez la Workbench sous tension et tournez le bouton vers 0 jusqu'à ce que des rectangles sombres remplissent la rangée,
   un par case. Revenez ensuite juste assez pour qu'ils s'effacent. L'écran paraît vide, et il est prêt.

## Câbler les ports

Le LCD prend un octet entier d'un coup, sur DB0 à DB7 : c'est le port B du [65C22](part:core.w65c22) qui l'envoie. Trois
autres lignes, sur le port A, disent quoi en faire :

- **RS** dit ce qu'est l'octet : 0 pour une instruction, 1 pour un caractère.
- **R/W** vaut 0 pour écrire dans le LCD, 1 pour y lire. Ici, elle reste toujours à 0.
- **E**, *enable*, donne le signal : le LCD prend l'octet quand E repasse de 1 à 0.

5. Câblez-les :

| LCD | Broche | 65C22 |
|---|---|---|
| [DB0](pin:core.lcd-8x1/7) | 7 | [PB0](pin:core.w65c22/10) |
| [DB1](pin:core.lcd-8x1/8) | 8 | [PB1](pin:core.w65c22/11) |
| [DB2](pin:core.lcd-8x1/9) | 9 | [PB2](pin:core.w65c22/12) |
| [DB3](pin:core.lcd-8x1/10) | 10 | [PB3](pin:core.w65c22/13) |
| [DB4](pin:core.lcd-8x1/11) | 11 | [PB4](pin:core.w65c22/14) |
| [DB5](pin:core.lcd-8x1/12) | 12 | [PB5](pin:core.w65c22/15) |
| [DB6](pin:core.lcd-8x1/13) | 13 | [PB6](pin:core.w65c22/16) |
| [DB7](pin:core.lcd-8x1/14) | 14 | [PB7](pin:core.w65c22/17) |
| [E](pin:core.lcd-8x1/6) | 6 | [PA7](pin:core.w65c22/9) |
| [R/W](pin:core.lcd-8x1/5) | 5 | [PA6](pin:core.w65c22/8) |
| [RS](pin:core.lcd-8x1/4) | 4 | [PA5](pin:core.w65c22/7) |

Les LED peuvent rester sur le port B : elles montrent en binaire chaque octet envoyé. Vous pouvez aussi les retirer ; le LCD
marche de la même façon.

## Des noms pour les adresses

`$6000` ne dit pas grand-chose. L'assembleur permet de donner un nom à une valeur avec `=`, une fois, en haut du source. Ces
noms commencent dans la première colonne, comme les labels, et ne produisent aucun octet.

6. Dans l'onglet Assembly, commencez un nouveau programme par les quatre registres du 65C22, les trois lignes du port A et
   les directions des deux ports :

```asm
PORTB = $6000
PORTA = $6001
DDRB  = $6002
DDRA  = $6003

E  = %10000000
RW = %01000000
RS = %00100000

  .org $8000

reset:
  lda #%11111111  ; port B : huit sorties
  sta DDRB
  lda #%11100000  ; port A : PA7, PA6 et PA5 en sortie
  sta DDRA
```

`%` écrit un nombre en binaire, un chiffre par ligne du port, le bit 7 en premier : `E` est le bit de PA7, `RW` celui de PA6
et `RS` celui de PA5.

## Envoyer une instruction

Envoyer un octet demande toujours les mêmes étapes : le mettre sur le port B, régler RS, puis monter E et la redescendre. La
première instruction, *function set*, dit au LCD comment il est câblé :

```asm
  lda #%00110000  ; function set : 8 bits, une ligne
  sta PORTB
  lda #0          ; une instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
```

Lisez-la bit par bit. Le premier 1 en partant de la gauche désigne l'instruction, les bits qui le suivent sont ses options :

| Bits | Valeur | Sens |
|---|---|---|
| 7 à 5 | `001` | Function set |
| 4 | `1` | Les octets arrivent par 8 bits |
| 3 | `0` | Une seule ligne |
| 2 | `0` | Caractères de 5 × 8 points |
| 1 et 0 | `00` | Inutilisés |

Toutes les autres instructions se lisent ainsi ; leur table est dans la datasheet du [LCD](part:core.lcd-8x1). Deux de plus
terminent l'initialisation. `%00001110` allume l'écran et son curseur. `%00000110` fait avancer le curseur d'une case vers la
droite après chaque caractère.

## Le premier caractère

Un caractère s'envoie de la même façon, avec RS à 1 avant, pendant et après l'impulsion sur E :

```asm
  lda #"H"
  sta PORTB
  lda #RS         ; un caractère
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA
```

`"H"` est le code de la lettre H, `$48` : l'assembleur le cherche pour vous. `RS | E` a les deux bits à 1.

7. Voici le programme entier. Complétez le vôtre, assemblez-le, écrivez l'EEPROM, remettez-la en place et faites un reset :

```asm
PORTB = $6000
PORTA = $6001
DDRB  = $6002
DDRA  = $6003

E  = %10000000
RW = %01000000
RS = %00100000

  .org $8000

reset:
  lda #%11111111  ; port B : huit sorties
  sta DDRB
  lda #%11100000  ; port A : PA7, PA6 et PA5 en sortie
  sta DDRA

  lda #%00110000  ; function set : 8 bits, une ligne
  sta PORTB
  lda #0          ; une instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  lda #%00001110  ; écran allumé, curseur visible
  sta PORTB
  lda #0
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  lda #%00000110  ; mode d'entrée : vers la droite
  sta PORTB
  lda #0
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  lda #"H"
  sta PORTB
  lda #RS         ; un caractère
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA

loop:
  jmp loop

  .org $fffc
  .word reset
  .word $0000
```

À {core.clock-module.grade.slow.frequency}, le `H` apparaît environ 12 secondes après le reset. Le programme saute ensuite
sur place : le LCD garde le texte dans sa propre mémoire et le redessine seul, le processeur n'a plus rien à faire.

## Effacer l'écran

8. Appuyez de nouveau sur le bouton de reset et attendez : l'écran montre `HH`. Le LCD n'a pas de broche de reset. Il a gardé
   le premier `H`, et le curseur placé après lui.
9. Envoyez une instruction de plus, juste après le mode d'entrée. `%00000001` efface le texte et ramène le curseur et
   l'affichage au début :

```asm
  lda #%00000001  ; effacer l'écran
  sta PORTB
  lda #0
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
```

Assemblez, écrivez l'EEPROM et faites un reset : un seul `H`, quel que soit le nombre de resets.

## Le message entier

10. Copiez le bloc qui envoie `"H"`, une fois pour chaque caractère qui suit, en ne changeant que le caractère : `"e"`,
    `"l"`, `"l"`, `"o"`, `","`, `" "`, `"w"`, `"o"`, `"r"`, `"l"`, `"d"`, `"!"`. La boucle `jmp loop` reste à la fin.
11. Assemblez, écrivez l'EEPROM et faites un reset. Après environ 43 secondes, tout le message est envoyé, mais l'écran
    s'arrête à `Hello, w`. La mémoire du LCD contient les 13 caractères ; l'écran montre les 8 premiers.

## Faire défiler le message

`%00011000` décale l'affichage d'une case vers la gauche : la mémoire ne change pas, les 8 cases la regardent un caractère
plus loin.

12. Remplacez la boucle de la fin, `loop:` et `jmp loop`, par celle-ci :

```asm
  lda #%00011000  ; décaler l'affichage d'une case à gauche
  sta PORTB
  lda #0          ; une instruction
  sta PORTA

scroll:
  lda #E
  sta PORTA
  lda #0
  sta PORTA
  jmp scroll
```

L'octet reste sur le port B : chaque impulsion sur E envoie donc de nouveau la même instruction, et le texte avance d'une
case toutes les 1,5 secondes.

13. Assemblez, écrivez l'EEPROM et faites un reset. La validation **Message défilant** attend `Hello, w`, puis compte chaque
    décalage : la Tech réussit au cinquième, quand `, world!` s'affiche, environ 51 secondes après le reset.

La boucle ne finit jamais. La ligne du LCD fait 80 caractères, et l'affichage revient au début après 80 décalages : à
{core.clock-module.grade.slow.frequency}, l'écran reste vide environ 90 secondes avant le retour du message.

## Facultatif : une horloge plus rapide

Le module d'horloge à {core.clock-module.grade.fast.frequency} est maintenant dans le Shop, pour
{core.clock-module.grade.fast.price}. Vous n'en avez pas besoin pour réussir.

14. Achetez-le, mettez-le à la place du lent et tournez son bouton jusqu'à {core.clock-module.grade.fast.frequency}. Faites un
    reset : le message s'écrit en une seconde environ, puis se brouille. Chaque décalage dure 30 ms, trop peu pour lire, et la
    validation demande que chaque vue du message reste au moins 250 ms.
15. Faites attendre le processeur entre deux décalages. Remplacez la boucle par celle-ci :

```asm
scroll:
  lda #E
  sta PORTA
  lda #0
  sta PORTA

  ldx #50
wait:
  dex
  bne wait
  jmp scroll
```

`ldx #50` charge 50 dans X, un registre que vous n'aviez pas encore utilisé. `dex` lui retire 1, et `bne`, *branch if not
equal*, retourne à `wait` jusqu'à ce que X atteigne 0. Cinquante tours prennent environ une demi-seconde à
{core.clock-module.grade.fast.frequency} : assemblez, écrivez l'EEPROM et faites un reset, et le message défile à une vitesse
lisible.
