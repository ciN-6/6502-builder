# Un message en mémoire

Faites afficher au LCD `6502` sur sa première ligne et `Builder` sur la seconde, à partir d'un texte que votre programme
garde en mémoire et écrit avec une petite boucle. Pour dire autre chose, il vous suffira ensuite de changer ce texte.

Vous partez du montage d'*Attendre le LCD*. Il n'y a rien à acheter.

## Une boucle pour tous les caractères

Jusqu'ici chaque caractère avait son `lda` et son `jsr print_char`. Une boucle peut les envoyer tous.

1. Dans votre programme, retirez toutes les lignes depuis `lda #"H"` jusqu'au `jsr print_char` qui suit `lda #"!"` : les
   treize caractères, et l'instruction qui passe à la seconde ligne. Mettez ces lignes à leur place :

```asm
  ldx #0
print:
  lda message,x
  beq loop
  jsr print_char
  inx
  jmp print
```

`lda message,x` charge l'octet situé X places après l'étiquette `message`. X part de 0, et `inx` lui ajoute 1 : chaque
tour de la boucle prend le caractère suivant. `print_char` laisse X tel quel.

2. Sous la ligne `jmp loop`, ajoutez le texte :

```asm
message: .asciiz "6502Builder"
```

`.asciiz` place ces caractères dans l'EEPROM, un octet chacun, suivis d'un octet à 0. Le processeur ne les exécute jamais
comme des instructions : il reste sur `jmp loop`, juste avant.

## La fin du texte

Ce 0 dit à la boucle où s'arrêter. Chaque fois que `lda` charge un octet, le processeur note s'il vaut 0 dans son
**flag Z**, son drapeau de zéro : 1 quand l'octet vaut 0, 0 sinon. `beq` ne saute que quand le flag Z est à 1. À la fin du
texte, le programme va donc à `loop`, sans envoyer le 0 au LCD. Sans `beq`, la boucle continuerait dans ce qui suit le
texte, sans jamais s'arrêter.

3. Assemblez, écrivez l'EEPROM, remettez-la, mettez sous tension et faites un reset.

La première ligne affiche `6502Buil` et la seconde reste vide. La Validation **Message entier** ne se remplit pas.

## Quarante caractères par ligne

Le LCD garde 40 caractères pour chaque ligne, et son écran en montre les 8 premiers. Le `der` de `Builder` est là, dans des
cases que vous ne voyez pas. Le 41e caractère est le premier de la seconde ligne.

| Caractères du texte | Où ils vont |
|---|---|
| 1 à 8 | Première ligne, à l'écran |
| 9 à 40 | Première ligne, hors de vue |
| 41 à 48 | Seconde ligne, à l'écran |

4. Remplissez la première ligne avec des espaces : mettez-en 36 entre `6502` et `Builder`. Avec les 4 caractères de
   `6502`, cela fait 40, et le `B` est le 41e.

```asm
message: .asciiz "6502                                    Builder"
```

5. Assemblez, écrivez l'EEPROM, remettez-la, mettez sous tension et faites un reset.

`6502` est sur la première ligne, `Builder` sur la seconde, et la Validation **Message entier** se remplit. Avec une espace
de moins, le `B` reste hors de vue au bout de la première ligne, et la seconde affiche `uilder`. Avec une de plus, le mot
commence dans la deuxième case.
