# Hello, world! sur deux lignes

Le [LCD 8×2](part:core.lcd-8x2) a deux rangées de 8 cases : `Hello, ` tient sur la première, `world!` sur la seconde, et il
n'y a plus rien à faire défiler. Il a le même contrôleur que le [8×1](part:core.lcd-8x1), et une chose en plus : une lumière
derrière la vitre.

Il vous faut le LCD 8×2, une [résistance de 15 Ω](part:core.resistor-15) et 2 fils de plus. Le potentiomètre et les fils du
8×1 resservent.

## Changer d'écran

1. Mettez la Workbench hors tension. Retirez les quatorze fils qui arrivent au 8×1, puis le 8×1 lui-même : ils retournent
   dans l'Inventory. Laissez le [potentiomètre](part:core.potentiometer-10k) en place, avec son fil vers la masse.
2. Posez le 8×2 à la place. Les quatorze broches de son connecteur ont le même rôle, dans le même ordre, à partir de la
   broche 1 en haut à gauche. Remettez les mêmes fils :

| LCD | Broche | Va vers |
|---|---|---|
| [VSS](pin:core.lcd-8x2/1) | 1 | Un rail **−** |
| [VDD](pin:core.lcd-8x2/2) | 2 | Un rail **+** |
| [V0](pin:core.lcd-8x2/3) | 3 | La [broche 2](pin:core.potentiometer-10k/2) du potentiomètre |
| [RS](pin:core.lcd-8x2/4) | 4 | [PA5](pin:core.w65c22/7) |
| [R/W](pin:core.lcd-8x2/5) | 5 | [PA6](pin:core.w65c22/8) |
| [E](pin:core.lcd-8x2/6) | 6 | [PA7](pin:core.w65c22/9) |
| [DB0](pin:core.lcd-8x2/7) à [DB7](pin:core.lcd-8x2/14) | 7 à 14 | [PB0](pin:core.w65c22/10) à [PB7](pin:core.w65c22/17) |

## Câbler le rétroéclairage

La lumière a deux pastilles à elle, au bord droit de la carte : le courant entre par [A](pin:core.lcd-8x2/15) et sort par
[K](pin:core.lcd-8x2/16). Comme une LED, elle a besoin d'une résistance en série, et la carte n'en a pas. À travers 15 Ω, il
passe environ 60 mA, ce qu'elle demande. Branchée directement entre les rails, elle en prendrait 240 et grillerait en moins
d'une seconde.

3. Ne remettez pas le courant avant d'avoir fini cette étape. Enfichez la résistance de 15 Ω, une patte dans un rail **+** et
   l'autre dans une bande libre. Reliez cette bande à A, et K à un rail **−**.

## Lancer l'ancien programme

4. Mettez la Workbench sous tension et faites un reset, sans toucher à l'EEPROM. La vitre s'éclaire, et environ 45 secondes
   plus tard le message commence à défiler, comme sur le 8×1 : sur la première rangée seulement, la seconde reste vide.

Cela vérifie le câblage avant de toucher au code. Si l'écran se lit mal, tournez le potentiomètre comme vous l'avez fait pour
le 8×1.

## Demander deux lignes

La seconde rangée est vide parce que *function set* a demandé une seule ligne. C'est le bit 3 qui en donne le nombre : 1 pour
deux lignes.

5. Dans la première instruction qu'envoie votre programme, remplacez la première ligne par celle-ci :

```asm
  lda #%00111000  ; function set : 8 bits, deux lignes
```

## Passer à la seconde ligne

La mémoire du LCD forme maintenant deux lignes de 40 caractères. La première rangée montre le début de la première ligne, la
seconde rangée le début de la seconde. Après `Hello, `, le curseur est encore sur la première ligne : `world!` s'y écrirait,
et seul son `w` tiendrait à l'écran.

6. Entre le bloc qui envoie `" "` et celui qui envoie `"w"`, envoyez cette instruction :

```asm
  lda #%11000000  ; aller au début de la seconde ligne
  sta PORTB
  lda #0          ; une instruction
  sta PORTA
  lda #E
  sta PORTA
  lda #0
  sta PORTA
```

Son premier 1 désigne l'instruction, qui déplace le curseur à une adresse ; les sept bits suivants sont cette adresse. La
seconde ligne commence en `$40`, c'est-à-dire `%1000000`.

## Arrêter le défilement

Le message tient à l'écran : il doit rester immobile.

7. À la fin du programme, retirez le défilement, de `lda #%00011000` à `jmp scroll`, et remettez la boucle sur place :

```asm
loop:
  jmp loop
```

8. Assemblez, écrivez l'EEPROM, remettez-la en place et faites un reset. La validation **Message entier** compte chaque
   caractère affiché à sa place, 12 en tout, car les espaces ne comptent pas. La Tech réussit quand le `!` apparaît, environ
   45 secondes après le reset à {core.clock-module.grade.slow.frequency}.

## Treize fois le même bloc

Relisez votre programme. Treize blocs envoient les treize caractères et, de l'un à l'autre, une seule ligne change. Une
*sous-routine* contiendrait ce bloc une seule fois, et le programme l'appellerait pour chaque caractère.

Mais quand une sous-routine se termine, le processeur doit revenir là d'où il l'a appelée : il faut donc qu'il ait noté cette
adresse quelque part. L'EEPROM ne peut pas la recevoir, puisque le processeur ne fait qu'y lire. Il lui faut une mémoire où
écrire, de la **RAM**, et cet ordinateur n'en a pas encore.
