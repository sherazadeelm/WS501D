# Décors 2D de la salle de bain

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
| Sol et plafond 1/3 | `SDB_Sol_01.png` | 3.6 | 9.4 × 11.6 m | **2051 × 2531 px** |
| Sol et plafond 2/3 | `SDB_Sol_02.png` | 3.6 | 9.4 × 11.6 m | **2051 × 2531 px** |
| Sol et plafond 3/3 | `SDB_Sol_03.png` | 3.6 | 9.4 × 11.6 m | **2051 × 2531 px** |
| Mur du fond (map des créas, sans les meubles) | `SDB_Mur_Fond.png` | 3.5 | 26.5 × 5.97 m | **5825 × 1311 px** |
| Barre à serviettes | `SDB_Obj_BarreServiettes.png` | 0.1 | 2.2 × 1.12 m | **646 × 329 px** |
| Étagère à bocaux | `SDB_Obj_Etagere.png` | 0.1 | 1.72 × 1.1 m | **505 × 323 px** |
| Armoire | `SDB_Obj_Armoire.png` | 0.1 | 2.34 × 3.85 m | **687 × 1131 px** |
| Clim | `SDB_Obj_Clim.png` | 0.1 | 1.28 × 1.08 m | **376 × 317 px** |
| Baignoire (on passe devant) | `SDB_Baignoire.png` | 0.1 | 5.2 × 0.95 m | **1528 × 279 px** |
| Porte de la cuisine (s'ouvre à la fin) | `SDB_Porte.png` | 0.1 | 0.8 × 3 m | **235 × 881 px** |
| Bord droit (noir) | `SDB_BordDroit.png` | 0.15 | 7.7 × 12 m | **2251 × 3508 px** |
| Bord gauche (noir) | `SDB_BordGauche.png` | 0.1 | 6 × 12 m | **1763 × 3525 px** |
