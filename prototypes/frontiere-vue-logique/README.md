# PROTOTYPE jetable : frontière vue / logique

Répond au ticket [Frontière vue / logique](https://github.com/ciN-6/6502-builder/issues/11).
Vit seulement sur la branche `prototype/frontiere-vue-logique` ; rien ici ne va dans `main`.

```powershell
.\prototypes\frontiere-vue-logique\run.ps1
```

- `core/` : cœur C# pur (`net10.0`, aucune référence à Godot). `Contract.cs` est toute la surface visible de la vue.
- `game/` : projet Godot 4.8 C#. Il envoie des `Command`, lit des `Snapshot` et des `SimEvent`, et ne simule rien.

Le circuit : un oscillateur sur l'entrée d'horloge d'un compteur 74HC161, et ses sorties Q0 à Q3 sur quatre LED.
Les outils Fil, LED et Supprimer passent tous par des commandes ; « Court-circuiter » relie les deux rails du haut.

La simulation est volontairement naïve (pas à demi-cycle, relaxation des Nets) : la question est la frontière, pas le moteur.
