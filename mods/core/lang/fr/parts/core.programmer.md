# Programmateur

Un boîtier à côté de la plaque d'essai avec un support ZIF de 28 contacts : il tient une puce programmable à l'écart du
circuit, et lit et écrit ses octets. Il coûte {core.programmer.price}.

Il n'a pas de broches, ni de puce à lui : il travaille sur la puce que vous mettez dans son support.

## L'utiliser

1. Sortez la puce, une [AT28C256](part:core.at28c256), du circuit et mettez-la dans le support.
2. Lisez ses 32 768 octets, ou écrivez-y une nouvelle image de 32 768 octets.
3. Sortez-la du support et replacez-la dans le circuit.

La puce garde ses octets hors tension : ils la suivent, où que vous l'enfichiez. Une puce neuve est effacée, tous les
octets valent `$FF`. Écrire remplace tous les octets, et une image fait exactement 32 768 octets : les vecteurs en sont
les six derniers.
