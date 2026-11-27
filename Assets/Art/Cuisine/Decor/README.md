# Décors 2D de la cuisine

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
| Salon - mur et sol | `Cuisine_Salon_Fond.png` | 9.5 | 29 × 6.5 m | **4413 × 989 px** |
| Salon - table ronde | `Cuisine_Salon_Table.png` | 7.4 | 1.5 × 1.1 m | **256 × 188 px** |
| Salon - chaise 1 | `Cuisine_Salon_Chaise1.png` | 7 | 0.8 × 1.2 m | **140 × 209 px** |
| Salon - chaise 2 | `Cuisine_Salon_Chaise2.png` | 7.8 | 0.8 × 1.2 m | **133 × 200 px** |
| Mur et sol 1/7 | `Cuisine_Mur_01.png` | 3.5 | 9 × 9.83 m | **1978 × 2160 px** |
| Mur et sol 2/7 | `Cuisine_Mur_02.png` | 3.5 | 9 × 9.83 m | **1978 × 2160 px** |
| Mur et sol 3/7 | `Cuisine_Mur_03.png` | 3.5 | 9 × 9.83 m | **1978 × 2160 px** |
| Mur et sol 4/7 | `Cuisine_Mur_04.png` | 3.5 | 9 × 9.83 m | **1978 × 2160 px** |
| Mur et sol 5/7 | `Cuisine_Mur_05.png` | 3.5 | 9 × 9.83 m | **1978 × 2160 px** |
| Mur et sol 6/7 | `Cuisine_Mur_06.png` | 3.5 | 9 × 9.83 m | **1978 × 2160 px** |
| Mur et sol 7/7 | `Cuisine_Mur_07.png` | 3.5 | 9 × 9.83 m | **1978 × 2160 px** |
| Cadre de la fenêtre | `Cuisine_Fenetre_Cadre.png` | 3.45 | 4.2 × 2.2 m | **927 × 485 px** |
| Cadre au mur 1 | `Cuisine_Cadre1.png` | 3.45 | 0.8 × 1.05 m | **176 × 232 px** |
| Cadre au mur 2 | `Cuisine_Cadre2.png` | 3.45 | 1.1 × 0.8 m | **243 × 176 px** |
| Étagère et bocaux | `Cuisine_Etagere.png` | 3.45 | 1.6 × 0.7 m | **353 × 154 px** |
| Frigo | `Cuisine_Frigo.png` | 3 | 1.5 × 2.8 m | **342 × 639 px** |
| Passage vers la salle de bain | `Cuisine_Passage.png` | 3.4 | 1.4 × 4.6 m | **310 × 1019 px** |
| Chaise 1 | `Cuisine_Chaise1.png` | 1.8 | 0.6 × 1.15 m | **151 × 289 px** |
| Chaise 2 | `Cuisine_Chaise2.png` | 1.8 | 0.6 × 1.15 m | **151 × 289 px** |
| Plan de travail | `Cuisine_PlanDeTravail.png` | 0.1 | 8.6 × 1.05 m | **2527 × 308 px** |
| Table | `Cuisine_Table.png` | 0.1 | 3.3 × 0.92 m | **970 × 270 px** |
| Meuble bas | `Cuisine_Meuble.png` | 0.1 | 2.2 × 0.9 m | **646 × 264 px** |
| Porte du fond (le tueur la défonce) | `Cuisine_PorteDuFond.png` | 0.1 | 1 × 3 m | **294 × 881 px** |
| Bord droit (noir) | `Cuisine_BordDroit.png` | 0.15 | 8.1 × 11 m | **2368 × 3216 px** |
| Bord gauche (noir) | `Cuisine_BordGauche.png` | 0.1 | 5.6 × 11 m | **1645 × 3232 px** |
| Casseroles suspendues (devant le savon) | `Cuisine_Casseroles.png` | -0.3 | 2.6 × 1.87 m | **795 × 572 px** |
| Pilier sombre 1 | `Cuisine_PremierPlan_Pilier1.png` | -3 | 0.5 × 8 m | **212 × 3391 px** |
| Pilier sombre 2 | `Cuisine_PremierPlan_Pilier2.png` | -3 | 0.5 × 8 m | **212 × 3391 px** |
