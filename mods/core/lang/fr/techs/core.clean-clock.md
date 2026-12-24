# Une horloge propre à 1 MHz

Faites passer votre ordinateur à 1 MHz avec une horloge aux fronts nets : une montée de quelques nanosecondes, et un état
haut qui reste haut. Un [oscillateur à quartz 1 MHz](part:core.crystal-oscillator-1mhz) la donne. Vous la regarderez à
l'[oscilloscope](part:core.oscilloscope), puis vous l'abîmerez exprès avec un fil trop long, pour reconnaître cette panne le
jour où elle viendra seule. L'oscillateur est maintenant en vente.

La Tech a deux objectifs, dans l'ordre que vous voulez : la Validation **Horloge propre** et la Validation **Horloge qui
sonne**. Chacune lit la sonde de l'oscilloscope posée sur [PHI2](pin:core.w65c02s/37), pendant 1 000 périodes à 1 MHz, et se
remplit d'elle-même.

## Poser la sonde sur l'horloge

1. La pointe de **CH1** doit aller dans la colonne de [PHI2](pin:core.w65c02s/37), sur la plaque du processeur. Si cette
   colonne n'a plus de trou libre, faites-y de la place : glissez le bout du fil qui part de là vers la broche 2 de l'Arduino
   jusqu'à un trou libre de la colonne de [PHI2](pin:core.w65c22/25) du 65C22. C'est le même signal.
2. Glissez la pointe de **CH1** dans le trou libéré, et sa masse sur le rail **−** juste au-dessus, à quelques trous. À plus
   de 2 cm de la pointe, la masse déforme la mesure et aucune des deux Validations ne la lit.

## Regarder les fronts du module d'horloge

3. Sur la façade de l'oscilloscope ou dans son onglet, réglez la source du déclenchement sur CH1, la base de temps sur 50 ns
   par division, CH1 sur 2 V par division et le mode de déclenchement sur **Normal**. Sous tension, chaque front montant de
   l'horloge redessine l'écran.

La trace monte de 0 à 5 V en pente. La mesure **montée** de CH1 donne environ 100 ns, et la fréquence est celle que vous avez
réglée sur le module.

## Poser l'oscillateur

4. Mettez hors tension. Retirez le [module d'horloge](part:core.clock-module) et ses trois fils.
5. Achetez l'oscillateur. Posez-le à cheval sur la rainure de la plaque du processeur, sur sept colonnes libres, patte 1 en
   bas à gauche.

```pinout core.crystal-oscillator-1mhz highlight=7,8,14
```

6. Reliez [VCC](pin:core.crystal-oscillator-1mhz/14) à un rail **+**, [GND](pin:core.crystal-oscillator-1mhz/7) à un rail
   **−**, et [OUT](pin:core.crystal-oscillator-1mhz/8) au trou que le fil du module a laissé dans la colonne de PHI2. Ce fil
   d'horloge doit être court : droit, et de moins de 10 cm.

## Mesurer à 1 MHz

7. Mettez sous tension et faites un reset. Réglez la base de temps sur 200 ns par division : deux périodes tiennent à l'écran,
   et la fréquence de CH1 est de 1 MHz.
8. Passez à 5 ns par division. La montée est d'environ 4 ns, vingt-cinq fois plus raide que celle du module. L'oscillateur en
   met 3 ; un oscilloscope de 100 MHz ne peut pas montrer un front aussi raide tel qu'il est, et l'allonge un peu.

La pointe est au processeur et la masse tout près : ce que vous voyez est ce que le processeur reçoit. L'état haut reste à
5 V, et la Validation **Horloge propre** est remplie.

## L'Arduino ne suit plus

L'Arduino met 100 µs à lire un cycle. À 1 MHz, il en passe cent pendant ce temps : l'Arduino en lit un sur cent, et la
**Console** dit, entre deux lignes, combien ont été manqués. Chaque ligne reste juste.

Après le reset, le programme est très vite au bout. La Console ne montre plus que les trois adresses de sa dernière
instruction, `loop: jmp loop`, qui reviennent sans cesse, dont l'une avec la donnée `4c`. C'est le signe que le processeur
tourne rond.

## Faire sonner le fil

9. Sous tension, cliquez sur le fil d'horloge, celui qui part de OUT, puis faites glisser son milieu loin de la plaque,
   d'environ une longueur de plaque : le fil dépasse alors les 25 cm. Au milieu d'un fil, ce détour ne change rien au
   branchement.
10. Réglez la base de temps sur 10 ns par division. Après chaque montée, la tension dépasse les 5 V puis retombe. Dans
    l'onglet de l'oscilloscope, la mesure **creux après le front** passe sous 4,75 V : la Validation **Horloge qui sonne** est
    remplie.
11. Faites un reset et regardez la Console : elle montre d'autres adresses, loin de celles de la boucle, et n'y revient pas.
    Des broches peuvent clignoter en rouge : le processeur perdu et les autres puces se disputent le bus.

Le fil **sonne** : le front arrive au bout, repart en arrière, revient, et la tension oscille avant de se poser. Quand elle
retombe assez bas, puis remonte, le processeur compte un front d'horloge de plus. Il avance d'un cycle que la mémoire n'a pas
eu, et se perd.

## Raccourcir

12. Faites Maj + clic droit sur la poignée ronde au milieu du fil : il redevient droit. Faites un reset : la Console revient
    aux trois adresses de la boucle.

Gardez le fil d'horloge court. Cette règle vaut pour tout signal aux fronts raides.

## Pourquoi un front raide est difficile

Rien à faire ici, seulement à savoir.

- Un signal carré à 1 MHz n'est pas fait que de 1 MHz. C'est une somme de sinusoïdes, ses **harmoniques** : 1 MHz, puis 3,
  5, 7 MHz et ainsi de suite. Plus le front est raide, plus elles montent haut : des fronts de quelques nanosecondes en ont
  au-delà de 100 MHz.
- Une breadboard ne les traite pas toutes de la même façon. Ses rangées de métal côte à côte et ses fils **atténuent** les
  plus hautes et les retardent : elles se **déphasent**. Ce qui arrive n'a plus la forme de ce qui est parti.
- Une bonne breadboard serre mieux les fils. Le contact est plus franc, et un fil ne bouge pas quand on travaille à côté.

## L'écran vide

Le LCD reste vide. Le programme est le même qu'avant, le LCD aussi, et le processeur tourne rond. Le processeur envoie
désormais ses instructions les unes derrière les autres en quelques microsecondes : le LCD a-t-il le temps de les faire ? La
prochaine Tech y répond.
