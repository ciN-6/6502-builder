# Les sous-routines et la pile

Votre programme envoie le même bloc pour chaque instruction, puis pour chaque caractère. Écrit une seule fois comme *sous-routine*,
le bloc sera appelé autant de fois qu'il le faut. Vous verrez le programme raccourcir, puis tomber en panne, et vous suivrez le
processeur appel après appel jusqu'à en trouver la cause.

L'[Arduino Mega](part:core.arduino-mega) reste câblé tel quel : il vous dira ce que fait le processeur. Il ne vous faut rien
d'autre, et rien à acheter.

## Écrire le bloc une seule fois

Une sous-routine est une étiquette suivie d'un code qui se termine par `rts`. Le programme y va avec `jsr`, pour *jump to
subroutine* (saut à une sous-routine), et `rts`, *return from subroutine* (retour de sous-routine), le ramène à l'instruction qui suit le `jsr`.

1. Après `jmp loop`, tout à la fin du programme, écrivez le bloc qui envoie une instruction au LCD, avec `rts` pour dernière
   ligne :

```asm
lcd_instruction:
  sta PORTB
  lda #0          ; une instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
  rts
```

2. Là où le programme envoyait une instruction, gardez la ligne qui la met dans A et remplacez le bloc par un appel. Pour la
   première :

```asm
  lda #%00111000  ; function set : 8 bits, deux lignes
  jsr lcd_instruction
```

Faites de même pour les quatre autres instructions : affichage allumé, entry mode, effacement de l'affichage et seconde ligne.

## Un appel par caractère

Le bloc qui envoie un caractère diffère d'une ligne : RS reste à 1.

3. Écrivez-le juste après `lcd_instruction`, et dans cet ordre : les étapes suivantes lisent ce que le processeur y trouve.

```asm
print_char:
  sta PORTB
  lda #RS         ; un caractère
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA
  rts
```

4. Pour chacun des treize caractères, gardez la ligne qui le met dans A et appelez `print_char`. Voici le programme entier, à
   copier. Laissez de côté `ldx #$ff` et `txs`, que vous avez peut-être vus ailleurs : vous les ajouterez à la fin.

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
  lda #%11100000  ; port A : PA7, PA6 et PA5 sont des sorties
  sta DDRA

  lda #%00111000  ; function set : 8 bits, deux lignes
  jsr lcd_instruction

  lda #%00001110  ; affichage allumé, curseur allumé
  jsr lcd_instruction

  lda #%00000110  ; entry mode : vers la droite
  jsr lcd_instruction

  lda #%00000001  ; effacer l'affichage
  jsr lcd_instruction

  lda #"H"
  jsr print_char

  lda #"e"
  jsr print_char

  lda #"l"
  jsr print_char

  lda #"l"
  jsr print_char

  lda #"o"
  jsr print_char

  lda #","
  jsr print_char

  lda #" "
  jsr print_char

  lda #%11000000  ; aller au début de la seconde ligne
  jsr lcd_instruction

  lda #"w"
  jsr print_char

  lda #"o"
  jsr print_char

  lda #"r"
  jsr print_char

  lda #"l"
  jsr print_char

  lda #"d"
  jsr print_char

  lda #"!"
  jsr print_char

loop:
  jmp loop

lcd_instruction:
  sta PORTB
  lda #0          ; une instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
  rts

print_char:
  sta PORTB
  lda #RS         ; un caractère
  sta PORTA
  lda #(RS | E)
  sta PORTA
  lda #RS
  sta PORTA
  rts

  .org $fffc
  .word reset
  .word $0000
```

## Plus court, un peu plus lent

5. Assemblez. Le programme est bien plus court, et chaque appel coûte quelques cycles : `jsr` en prend 6 et `rts` 6, autour
   d'un bloc qui n'a pas changé.

| | Avant | Après |
|---|---|---|
| Taille, sans les vecteurs | 373 octets | 141 octets |
| Chaque appel | aucun | 12 cycles de plus : `jsr` 6, `rts` 6 |

## L'écran reste vide

6. Mettez la Workbench hors tension avant de retirer l'EEPROM. Écrivez le nouveau programme, remettez la puce en place,
   remettez sous tension et faites un reset.

L'écran reste vide. C'est attendu : le programme est juste, et il manque quelque chose à cet ordinateur. Suivez le processeur
avec l'Arduino pour voir quoi.

## Suivre l'appel

7. Mettez le module d'horloge en **STEP**, tenez le bouton de reset pour une impulsion ou deux, relâchez, et avancez jusqu'à ce
   que l'Arduino montre la lecture de `$20` en `$800C` : l'opcode de `jsr`.

Un `jsr` prend 6 cycles. Son adresse, `$8067`, tient dans les deux octets après l'opcode, octet de poids faible d'abord.
L'adresse de retour va sur la **pile**, une zone de mémoire où le processeur écrit. L'Arduino montre une adresse de `$0100` à
`$01FF` : appelez-la *T*.

| Cycle | Adresse | Donnée | R/W | Ce qui se passe |
|---|---|---|---|---|
| 1 | `$800C` | `$20` | r | L'opcode de `jsr` |
| 2 | `$800D` | `$67` | r | L'octet de poids faible de l'adresse de la sous-routine |
| 3 | T | `$67` | r | Un cycle interne : le processeur lit la pile et n'en tire rien ; le bus garde le dernier octet |
| 4 | T | `$80` | W | L'octet de poids fort de l'adresse de retour, `$800E` |
| 5 | T − 1 | `$0E` | W | L'octet de poids faible de l'adresse de retour |
| 6 | `$800E` | `$80` | r | L'octet de poids fort de l'adresse de la sous-routine |

L'adresse de retour est celle du dernier octet du `jsr`, et `rts` lui ajoutera 1. Le cycle suivant est déjà le premier de la
sous-routine, en `$8067`. Avancez dedans : elle envoie l'instruction en `$6000` et fait battre `E` en `$6001`, comme avant.

## Suivre le retour

8. Avancez jusqu'à la lecture de `$60` en `$8079` : l'opcode de `rts`.

Un `rts` prend lui aussi 6 cycles. Il relit les deux octets que le `jsr` a écrits, et va à l'adresse qu'ils forment.

| Cycle | Adresse | Donnée | R/W | Ce qui se passe |
|---|---|---|---|---|
| 1 | `$8079` | `$60` | r | L'opcode de `rts` |
| 2 | `$807A` | `$8D` | r | L'octet suivant, qu'il n'utilise pas |
| 3 | T − 2 | `$8D` | r | Un cycle interne, sur la pile |
| 4 | T − 1 | `$8D` | r | L'octet de poids faible de l'adresse de retour |
| 5 | T | `$8D` | r | L'octet de poids fort de l'adresse de retour |
| 6 | `$8D8D` | — | r | Il lit là où ces deux octets mènent |

Ce sont les deux adresses que le `jsr` a écrites, et le processeur y lit `$8D` partout : rien ne garde ce qu'on y a écrit, donc
le bus porte encore le dernier octet qu'il a transporté, le `$8D` du `sta` qui commence `print_char`, juste après le `rts`.
L'adresse de retour devient `$8D8D`, et le processeur s'y perd.

## La pile

La pile est la page de mémoire de `$0100` à `$01FF`. Un registre du processeur, **S**, le pointeur de pile, tient l'octet de poids
faible de l'adresse où va le prochain octet. `jsr` y écrit, puis descend S d'un cran, deux fois ; `rts` remonte S de deux et
lit. Comme les autres registres, S contient n'importe quoi après la mise sous tension : voilà pourquoi le `jsr` a écrit en T, un
endroit que personne n'a choisi.

## Choisir le départ

La pile doit partir du haut, `$01FF`, et descendre. On ne peut pas charger S directement : chargez X, puis copiez-le avec `txs`.

9. Au début du programme, juste après `reset:`, ajoutez :

```asm
  ldx #$ff
  txs
```

10. Mettez hors tension, écrivez l'EEPROM, remettez-la, remettez sous tension et faites un reset. Avancez jusqu'au premier
    `jsr` : il écrit maintenant en `$01FF` et `$01FE`, quelle que soit la mise sous tension.

Le programme ayant trois octets de plus, le `jsr` est maintenant en `$800F`, et il revient en `$8011`.

| | Avant l'appel | Après l'appel |
|---|---|---|
| `$01FF` | rien encore | `$80` |
| `$01FE` | rien encore | `$11` |
| S | `$FF` | `$FD` |

La Tech réussit dès qu'un `rts` lit ces deux adresses, quoi qu'il y trouve. L'écran reste vide, et c'est attendu : la pile n'a
nulle part où garder ce que le `jsr` écrit. L'ordinateur a besoin d'une mémoire où écrire.
