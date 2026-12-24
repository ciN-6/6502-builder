# Attendre le LCD

Faites apparaître le message entier à 1 MHz, et vite : `Hello, ` sur la première ligne, `world!` sur la seconde, à
2 000 caractères par seconde ou plus. Le LCD a besoin d'un instant pour faire chaque octet qu'il reçoit. Votre programme va
apprendre à attendre juste ce temps-là, et pas davantage.

Vous partez du montage de l'horloge propre. Il n'y a rien à acheter.

## Retirer le bloc

1. Le message demandé est `Hello, ` puis `world!`, sans bloc devant. Dans votre programme, retirez les quatre lignes du
   bloc plein : `lda #$00`, `sta PORTB`, `lda #$ff` et `jsr print_char`. Assemblez, écrivez l'EEPROM, remettez-la, mettez
   sous tension et faites un reset.

L'écran reste vide. L'affichage ne s'allume même pas.

## Compter les cycles

À 1 MHz, un cycle dure 1 µs. D'une impulsion sur [E](pin:core.lcd-8x2/6) à la suivante, le programme exécute ces
instructions :

| Instructions | Cycles |
|---|---|
| `rts`, retour de l'envoi | 6 |
| `lda` de l'octet suivant | 2 |
| `jsr` vers l'envoi | 6 |
| `sta PORTB` | 4 |
| `lda` puis `sta PORTA`, trois fois | 18 |
| Total | 36 |

Il faut au LCD 37 µs pour faire une instruction ou un caractère, et 1,52 ms pour effacer l'écran. Tant qu'il est occupé, il
ne prend rien : l'octet est perdu, sans aucune erreur. 36 µs, c'est tout juste trop court. La deuxième instruction, celle
qui allume l'affichage, est déjà perdue.

## Faire attendre le programme

Un `nop` ne fait rien et dure 2 cycles : 2 µs. Vous en mettrez le même nombre au début des deux sous-routines, juste sous
`lcd_instruction:` et sous `print_char:`. Après chaque changement : assemblez, écrivez l'EEPROM, remettez-la, mettez sous
tension et faites un reset.

2. Mettez-en dix dans chacune.

```asm
  nop
  nop
  nop
  nop
  nop
  nop
  nop
  nop
  nop
  nop
```

L'affichage s'allume, son curseur dans la première case, sans aucun caractère. Un envoi dure maintenant 56 µs, assez pour
la plupart des instructions, pas pour l'effacement : toutes les lettres arrivent pendant que l'écran s'efface encore.

3. Passez à 20 dans chacune : copiez les dix lignes et collez-les à la suite. Rien de plus.
4. Passez à 100 dans chacune. `world!` s'affiche, seul, sur la seconde ligne : l'effacement s'est terminé quelque part au
   milieu du message.
5. Passez à 750 dans chacune : copiez un bloc de 100 et collez-le jusqu'à en avoir 700, puis ajoutez cinq blocs de dix. Le
   message entier est là.

Un envoi dure maintenant 36 + 2 × 750 = 1 536 µs, un peu plus que les 1,52 ms de l'effacement. Essayez 740 si vous voulez :
1 516 µs, et le `H` manque.

La Validation **Message entier** ne se remplit pas. Le message passe à moins de 500 caractères par seconde : seul
l'effacement est aussi lent, et chaque envoi attend autant que lui.

## Regarder E

6. Glissez la pointe de **CH1** de l'[oscilloscope](part:core.oscilloscope) dans un trou libre de la colonne de
   [PA7](pin:core.w65c22/9), dont le fil va à E, et sa masse sur le rail **−** juste en dessous, à quelques trous.
7. Sur la façade de l'oscilloscope ou dans son onglet, réglez la base de temps sur 5 ms par division, CH1 sur 2 V par
   division, la source du déclenchement sur CH1 et son mode sur **Monocoup**. Laissez le front sur **Montant**.
8. Sous tension, le message à l'écran, appuyez sur **ARM**, nommé **Armer** dans l'onglet, puis appuyez sur le bouton de
   reset et relâchez-le.

Une impulsion par octet envoyé, 18 en tout, une toutes les 1,5 ms : la fréquence de CH1 est d'environ 650 Hz. L'envoi
complet occupe plus de cinq divisions.

## Demander au LCD

Le LCD sait dire quand il est prêt. Avec [RS](pin:core.lcd-8x2/4) à 0 et [RW](pin:core.lcd-8x2/5) à 1, il met son
**Busy flag**, son drapeau d'occupation, sur [DB7](pin:core.lcd-8x2/14) tant que E est haut : 1 tant qu'il est occupé, 0
quand il peut prendre l'octet suivant.

9. Retirez tous les `nop`. Ajoutez cette routine après les autres sous-routines, avant `.org $fffc` :

```asm
lcd_wait:
  pha
  lda #%00000000  ; port B : entrées
  sta DDRB
lcd_busy:
  lda #RW
  sta PORTA
  lda #(RW | E)
  sta PORTA
  lda PORTB
  and #%10000000  ; le Busy flag, sur DB7
  bne lcd_busy

  lda #RW
  sta PORTA
  lda #%11111111  ; port B : de nouveau des sorties
  sta DDRB
  pla
  rts
```

10. Faites de cette ligne la première de `lcd_instruction` et de `print_char` :

```asm
  jsr lcd_wait
```

Pour lire, le port B doit être en entrées : c'est le LCD qui commande maintenant ces huit lignes. `pha` range sur la pile
l'octet à envoyer et `pla` le reprend.

11. Assemblez, écrivez l'EEPROM, remettez-la, mettez sous tension et faites un reset. Le message entier est là d'un coup, et
    la Validation **Message entier** se remplit : environ 4 000 caractères par seconde.

## Comparer sur E

12. Appuyez sur **ARM**, puis faites un reset, comme à l'étape 8.

Les impulsions sont maintenant si serrées qu'elles font une seule bande, de moins d'une division, puis plus rien. Le
programme demande, encore et encore, et envoie l'octet suivant dès que le LCD se dit prêt. Le même message est passé huit
fois plus vite.

Une attente fixe doit être aussi longue que le pire des cas. Demander n'attend que le temps qu'il faut.
