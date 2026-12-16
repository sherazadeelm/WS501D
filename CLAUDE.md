# CLAUDE.md

Réponds toujours en français.

## Projet

« He's Still Inside » : jeu de borne d'arcade (MMI). Un savon nettoie le sang dans une maison, sur le rythme de la musique, avant que le tueur ne le trouve. Le prototype web de référence est dans `Reference/prototypesae501.html`.

## Contraintes techniques (borne)

- **Cible : WebGL en 1920×1080**, une résolution fixe. L'interface est conçue pour 1920×1080 (CanvasScaler de référence 1920×1080).
- **Navigateur : Firefox ESR, sans carte graphique** (rendu logiciel). Le budget GPU est donc minimal :
  - très peu de lumières temps réel (viser 1, au plus 2) et pas d'ombres temps réel ;
  - préférer les lumières précalculées (lightmaps), les matériaux émissifs ou unlit et les faux halos ;
  - limiter la transparence plein écran, le post-traitement, le MSAA, le HDR et le nombre de particules.
- **Bouton blanc de la borne = retour au menu** : rediriger la page vers `http://localhost:3000` (sur WebGL, via un `.jslib` qui fait `window.location.href = ...`).
- **Retour automatique au menu après 60 s sans aucune action** (même redirection).
- **Zone morte du joystick** : les sticks d'arcade ne reviennent pas toujours parfaitement au centre. Appliquer une zone morte avant de lire une direction.
- **Touches de test au clavier** : flèches = déplacement, Espace = frotter, E = pouvoir, C = se retourner (poursuite).
- **Synchronisation du rythme sur `AudioSettings.dspTime`**, jamais sur `Time.time`, pour juger les frappes et programmer la musique.

## Organisation

- Les entrées passent par des Input Actions (`Assets/Input/CuisineControls.inputactions`) pour être remappables sur la borne.
- Les images, sons et modèles 3D sont suivis par Git LFS (voir `.gitattributes`).
- API de la borne Anatidae (scores top 10 et réglages extradata `vitesse`, `tolerance`, `bruit`, `phase`) : `Assets/Scripts/Cuisine/Anatidae.cs` ; saisie du nom en fin de partie : `ScoreEntry.cs`.
- Build : menu *Cuisine > Build WebGL pour la borne* → `Builds/hes-still-inside/` (index.html, Build/, info.json, thumbnail.png). Le nom du dossier doit rester `hes-still-inside` (clé de l'API). Doc de la borne : `../BUT3/anatidae-arcade/readme.md`.
