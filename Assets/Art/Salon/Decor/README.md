# Décors 2D du salon

Ces images sont des **images temporaires** (couleurs unies). Pour mettre un dessin à la place, enregistre-le
en PNG **sous le même nom de fichier**, dans ce dossier, en gardant les **mêmes proportions**.
L'image est automatiquement calée sur la bonne taille dans la scène (composant `PaintedLayer`) :
il n'y a rien à régler dans Unity. Le constructeur de scène n'écrase jamais une image existante.

La taille conseillée donne **2160 px pour la hauteur de l'écran** à la profondeur du calque :
plus un calque est loin, plus un mètre y prend peu de pixels. Les parties transparentes (fenêtre, dessous de la table)
doivent rester transparentes. Le mur du fond contient aussi le **sol, peint en perspective** sous la plinthe.

Pour la borne (rendu sans carte graphique), on pourra ensuite réduire ces images à la moitié à l'import (Max Size).

| Élément | Fichier | Profondeur z | Taille dans la scène | Taille de dessin conseillée |
|---|---|---|---|---|
| Plafond (noir) | `SAL_Plafond.png` | 3.6 | 34 × 3.1 m | **7418 × 676 px** |
| Mur du fond (map des créas, sans les meubles) | `SAL_Mur_Fond.png` | 3.5 | 26.5 × 5.97 m | **5825 × 1311 px** |
| Noir derrière le portrait | `SAL_Noir.png` | 5.6 | 5.72 × 4.8 m | **1088 × 913 px** |
| Photo de famille (disparaît quand il regarde) | `SAL_Portrait.png` | 3.49 | 1.72 × 1.8 m | **378 × 396 px** |
| Guéridon et vase | `SAL_Gueridon.png` | 0.1 | 1.04 × 1.62 m | **306 × 476 px** |
| Canapé | `SAL_Canape.png` | 0.1 | 3.75 × 1.62 m | **1102 × 476 px** |
| Piano et bougie | `SAL_Piano.png` | 0.1 | 2.55 × 2.13 m | **750 × 626 px** |
| Chaise 1 | `SAL_Chaise1.png` | 0.12 | 1.1 × 1.51 m | **322 × 443 px** |
| Table et fleurs | `SAL_Table.png` | 0.1 | 3.02 × 2.45 m | **888 × 719 px** |
| Chaise 2 | `SAL_Chaise2.png` | 0.12 | 0.91 × 1.49 m | **266 × 438 px** |
| Porte du fond (le tueur la défonce) | `SAL_Porte.png` | 0.1 | 0.8 × 3 m | **235 × 881 px** |
| Bord droit (noir) | `SAL_BordDroit.png` | 0.15 | 7.7 × 12 m | **2251 × 3508 px** |
| Bord gauche (noir) | `SAL_BordGauche.png` | 0.1 | 6 × 12 m | **1763 × 3525 px** |
