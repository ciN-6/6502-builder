# Oscilloscope

Un appareil pour l'établi, pas une pièce de votre ordinateur. Il dessine la tension d'un trou au fil du temps, sur deux
voies à la fois, chacune lue par sa **sonde**. Il a son propre cordon secteur : il fonctionne dès que la Workbench est
allumée. Il ne fait qu'écouter : ses sondes ne pilotent rien, et mesurer ne change jamais ce que fait votre montage.

## Les sondes

Chaque sonde a deux bouts. Faites glisser la **pointe** depuis l'oscilloscope jusqu'au trou à lire, et la **masse**
jusqu'à un trou du rail de masse. Faites glisser un bout vers un autre trou pour le déplacer, ou de retour sur
l'oscilloscope pour le débrancher. Une sonde dont un bout est débranché, ou dont la masse est sur une ligne qui n'est pas
à 0 V, lit 0 V.

## Gardez la masse courte

La masse referme la boucle par laquelle la sonde mesure. Jusqu'à 2 cm entre pointe et masse, vous voyez ce qu'il y a sur
le fil. Plus loin, la boucle résonne d'elle-même : l'écran montre des dépassements et des ondulations que votre montage
n'a pas, d'autant plus que vous vous éloignez. Avant de croire à un ringing, rapprochez la masse de la pointe.

## La bande passante

Un oscilloscope ne peut pas montrer un front plus rapide que sa **bande passante** ne le permet. Plus elle est basse,
plus il dessine les fronts lents, et le ringing petit, par rapport à ce qu'ils sont.

| Grade | Bande passante | Prix |
|---|---|---|
| {core.oscilloscope.grade.100-mhz.name} | {core.oscilloscope.grade.100-mhz.bandwidth} | {core.oscilloscope.grade.100-mhz.price} |
| {core.oscilloscope.grade.200-mhz.name} | {core.oscilloscope.grade.200-mhz.bandwidth} | {core.oscilloscope.grade.200-mhz.price} |

C'est un équipement : vous gardez le Grade acheté. Ses deux sondes viennent avec.

## L'écran et les réglages

L'écran fait 10 divisions de large et 8 de haut. Chaque colonne d'une trace garde la tension la plus basse et la plus
haute qu'elle a vues : une impulsion bien plus courte qu'une colonne reste visible, comme une pointe.

| Réglage | Rôle |
|---|---|
| TIME/DIV | Le temps que représente une division, de 1 ns à 5 ms |
| CH1 /DIV, CH2 /DIV | La tension que représente une division, sur chaque voie |
| SOURCE | La voie que surveille le déclenchement |
| SLOPE | Déclencher sur front montant ou descendant |
| LEVEL | La tension que le signal doit franchir pour déclencher |
| TRIGGER | **Auto** dessine même sans franchissement, **Normal** seulement sur un franchissement, **Monocoup** une fois puis garde l'image |
| ARM | Réarme le **Monocoup** pour la capture suivante |

L'onglet de l'oscilloscope montre l'écran en grand. On y fait glisser une trace vers le haut ou le bas, les repères **T**
règlent le niveau et la place du déclenchement, la molette règle le temps par division, **Auto** cadre le signal tout
seul, et deux curseurs mesurent une durée ou une tension.

Sous les traces, il mesure pour chaque voie la fréquence, le temps de montée (de 10 à 90 %), et la tension la plus haute
et la plus basse de l'écran.
