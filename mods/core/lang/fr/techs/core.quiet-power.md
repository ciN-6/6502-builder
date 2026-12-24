# Une alimentation calme

Faites apparaître à l'écran un bloc plein devant votre message : `█Hello, ` sur la première ligne, `world!` sur la
seconde. Le bloc est l'octet `$FF`, envoyé au LCD comme une lettre. Votre ordinateur va le perdre. Vous prendrez la cause
sur le fait avec un [oscilloscope](part:core.oscilloscope) et la soignerez avec un
[Capaciteur de 0,1 µF](part:core.capacitor-100n).

Les deux sont maintenant en vente. Le module d'horloge et le reste du montage ne changent pas.

## Poser l'oscilloscope

1. Mettez la Workbench hors tension. Achetez l'oscilloscope et posez-le à côté des plaques.
2. Glissez la pointe de **CH1** dans un trou libre de la colonne de [PA7](pin:core.w65c22/9), dont le fil va à
   [E](pin:core.lcd-8x2/6) du LCD. Glissez sa masse sur le rail **−** juste en dessous, à quelques trous.
3. Glissez la pointe de **CH2** dans un trou libre de la colonne de [PB7](pin:core.w65c22/17), et sa masse sur le rail
   **−** aussi, tout près. Une masse à plus de 2 cm de sa pointe dessine des ondulations que votre montage n'a pas.

E est ce que vous voulez observer. PB7 dit à l'oscilloscope quand regarder : chaque caractère de `Hello` le laisse à 0,
et le bloc est le premier octet qui le fait monter.

## Envoyer le bloc

4. Dans votre programme, trouvez les deux lignes qui effacent l'écran, `lda #%00000001` et `jsr lcd_instruction`, et ajoutez
   ces lignes juste après :

```asm
  lda #$00
  sta PORTB
  lda #$ff
  jsr print_char
```

**Ne sautez pas les deux premières lignes.** Le port B doit être à `$00` quand `$FF` arrive. L'effacement y laisse `$01` :
passer de là droit à `$FF` fait monter sept sorties, pas huit, et rien ne se passe mal. Vous verriez le bloc sans rien
apprendre de ce qui peut l'emporter.

5. Assemblez, écrivez l'EEPROM, remettez-la, mettez sous tension et faites un reset.

## Le voir disparaître

6. Regardez l'écran. Environ 24 secondes après le reset à 10 Hz, le `H` se pose dans la première case, là où devrait être
   le bloc. Le message continue comme avant, et le bloc n'est nulle part. La Validation **Message entier** n'avance pas.

Le programme est juste : il envoie `$FF` en premier. Quelque chose entre le 65C22 et le LCD en a fait plus que le programme
ne demandait.

## Prendre l'impulsion sur le fait

7. Sur la façade de l'oscilloscope ou dans son onglet, réglez la base de temps sur 10 ns par division, CH1 sur 1 V par
   division, la source du déclenchement sur CH2 et son mode sur **Monocoup**. La façade nomme ces réglages **TIME/DIV**,
   **CH1 /DIV**, **SOURCE** et **TRIGGER**. Laissez le front sur **Montant**.
8. Appuyez sur le bouton de reset, relâchez-le, puis appuyez sur **ARM**, nommé **Armer** dans l'onglet. L'oscilloscope
   attend maintenant que PB7 monte, environ 19 secondes plus tard, et garde cette seule image.

CH2 monte de 0 à 5 V : le port B qui passe à `$FF`. CH1 montre sur E une pointe brève d'environ 1,7 V, alors que le
programme le tient à 0 à ce moment-là.

C'est le **rebond de masse**. Huit sorties du 65C22 sont passées de 0 à 1 au même instant. La puce a tiré d'un coup un
courant à travers ses propres pattes et fils d'alimentation, sa masse a sauté, et chaque sortie qu'elle tenait à 0 a
sauté avec elle. Le LCD agit sur les fronts de E : il a pris la pointe pour une impulsion. RS était à 0 : il a lu `$FF`
comme une instruction, qui place son curseur là où il n'y a aucune case. Le bloc envoyé ensuite par le programme est
parti là.

## Poser un Capaciteur près de la puce

9. Mettez hors tension. Achetez un Capaciteur et plantez-le avec une patte dans le rail **+** et l'autre dans le rail **−** voisin, sur
   la plaque du [65C22](part:core.w65c22) et à la hauteur de cette puce. Il n'a pas de sens : l'une ou l'autre patte peut
   aller au plus.

```pinout core.capacitor-100n highlight=1,2
```

10. Mettez sous tension et faites un reset. Environ 20 secondes plus tard le bloc s'allume dans la première case, et
    `Hello, ` le suit. Le message entier est là environ 71 secondes après le reset, bloc compris : c'est ce que demande la
    Validation **Message entier**.

Le Capaciteur garde un peu de charge tout près de la puce et la rend aussitôt quand les sorties basculent : le courant n'a
plus à venir tout entier par les fils. Armez de nouveau l'oscilloscope comme à l'étape 8 : la pointe est toujours là,
bien plus petite, trop petite pour agir.

Il doit être près : à 5 cm au plus de la puce, soit 20 trous, mesurés de sa patte la plus proche à la broche la plus proche
de la puce. Plus loin, ou ailleurs qu'entre le plus et le moins, il ne fait rien.

## Une bonne habitude

Sur bien des breadboards, ce saut est plus petit et passe inaperçu, jusqu'au jour où un programme plus long ou un fil de
plus le rend assez grand. Posez un Capaciteur près de **chaque** puce, entre son plus et son moins : il ne coûte presque
rien, et la panne qu'il évite est parmi les plus difficiles à trouver.
