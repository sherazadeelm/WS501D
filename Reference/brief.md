Brief complet du jeu
He's Still Inside est un jeu de rythme horrifique en solo pour la borne d'arcade Anatidae. Tu es un savon qui nettoie une scène de crime en rythme, dans une maison où le tueur est encore là : chaque bruit peut l'attirer.

Élément
Choix
Genre
Jeu de rythme + horreur + plateforme, avec une course-poursuite finale
Support
Borne d'arcade Anatidae (MMI Troyes), jeu web 1920×1080
Moteur
Unity, export WebGL
Joueurs
1 joueur (mode 2 joueurs envisagé plus tard ?)
Durée d'une partie
Environ 3/4 minutes (à valider en test)
Vue
Plateforme vue de côté dans la maison, 3D derrière le savon pendant la poursuite
Public
Étudiants et visiteurs de l'IUT
Cartes tirées
Borne d'arcade · rythme · personnage savon · émotion peur

Intentions et piliers
Le joueur doit sentir une tension permanente entre jouer en rythme pour nettoyer vite et rester discret pour ne pas être trouvé. Quatre piliers guident chaque décision.
La peur monte avec la réussite. Plus tu joues bien, plus la musique s'emballe et plus tu fais de bruit.
Le rythme est le geste. Nettoyer, sauter, esquiver : tout se fait sur le temps.
Le savon est fragile. Il sèche, se salit, moisit ; son état se lit sur lui, pas dans une jauge.
Une cassette retrouvée. L'image VHS donne l'impression de regarder un enregistrement interdit, qui se dérègle quand le tueur apparaît.
Ce qu'on évite : un jeu de rythme façon Piano Tiles ou Subway Surfers, la vue du dessus, le tir automatique, la coopération. Ce qu'on vise : des impacts musicaux façon Ape Out, la poursuite façon Doors (Roblox), l'énergie de Metal: Hellsinger.
Prérequis borne : comprendre le jeu en 10 secondes, sans lire, avec des commandes simples.
Histoire, univers et personnages
Une nuit, dans une maison silencieuse, un meurtre vient d'avoir lieu. Un petit savon rose se réveille au bord de la baignoire et commence à effacer les traces, pièce par pièce. Mais le tueur n'est jamais parti : il est toujours dans la maison.
Personnage
Description
Rendu
Le savon
Petit, rose, fragile. Il a besoin d'eau pour mousser, sèche quand il en manque, se salit et se couvre de moisissure au fil des taches nettoyées.
3D
Le tueur
Grande silhouette noire aux yeux blancs. On l'entend, on l'entrevoit (couloir, miroir, fenêtre), puis il surgit et te poursuit.
3D
La maison
Salle de bain, cuisine, salon, couloir. Murs tachés, ampoules nues, objets qui tombent.
Décors 2D peints, objets en 3D


Cadre : nuit de novembre 1998, de 3 h 12 à 4 h 06, comme l'indique l'horodatage VHS à l'écran.
Question ouverte : faut-il raconter qui sont les victimes et pourquoi le tueur est encore là (indices sous les taches, fin secrète) ?
Déroulé d'une partie
Une partie enchaîne trois phases en environ 3 minutes, de plus en plus rapides, jusqu'à la fuite ou la capture.
Phase
Lieu et vue
Tempo
Durée visée
Objectif
Ce qui déclenche la suite
1. Salle de bain
Plateforme vue de côté
84 BPM, musique douce et inquiétante
1 min
Nettoyer les 6 taches, apprendre l'eau
Taches nettoyées ou temps écoulé : la porte vers la cuisine s'ouvre
2. Cuisine
Plateforme vue de côté
110 BPM, plus rapide
1 min 15
Nettoyer les 10 taches, éteindre la radio, rester discret
Grande flaque finale nettoyée, ou jauge de bruit pleine : le tueur défonce la porte
3. Poursuite
3D derrière le savon, dans un couloir
140 BPM, +10 BPM toutes les 4 mesures, jusqu'à 200
45 s à 1 min
Esquiver les obstacles en rythme jusqu'à la sortie
Sortie atteinte (victoire) ou savon attrapé (défaite)


Transitions : chaque changement de phase est un moment de peur (porte forcée, tueur qui surgit, bug caméra VHS, cri « COURS ! »).
Dans le prototype actuel, la partie dure environ 3 min 30 : 1 min 10 de salle de bain, 1 min 20 de cuisine, 45 s de poursuite.
Mécaniques de jeu
La boucle de base : avancer, trouver une tache, la frotter sur le temps, garder le savon mouillé, sans faire assez de bruit pour attirer le tueur.
Frotter en rythme
Un cercle se referme autour du savon à chaque temps : on frotte quand il touche le savon.
Parfait ou bon = la tache perd de la vie et le combo monte ; raté = « COUIC ! », combo cassé, un peu de bruit.
Plus le combo monte, plus la musique gagne de couches (jusqu'à 3) et plus le score est multiplié.
L'eau
Le savon a besoin d'eau pour mousser. La goutte au-dessus de lui montre sa réserve.
À sec, il devient terne et craquelé, et la tache ne part presque pas (« TROP SEC ! »).
On se recharge en passant dans une flaque (« GLOU GLOU ! »). Une goutte qui rebondit et une flèche « EAU » guident vers la plus proche.
La partie commence savon sec, à côté d'une flaque : on apprend en jouant.
Le bruit
Courir, rater un frottement, faire tomber un objet ou laisser la radio allumée remplit la jauge de bruit.
Se baisser, se cacher ou utiliser la bulle de silence la fait redescendre.
Jauge pleine = le tueur arrive et la poursuite commence.
Se déplacer dans la maison
Sauter sur les meubles (baignoire, lavabo, plan de travail, table) pour atteindre les taches en hauteur.
Se baisser ou glisser sous les passages bas (serviette suspendue, casseroles).
Se cacher sous la table de la cuisine : le bruit redescend plus vite.
Les objets posés sur les meubles tombent si on les heurte.
La radio s'allume toute seule dans la cuisine : il faut monter sur le plan de travail pour l'éteindre.
La poursuite
Le savon court tout seul, de plus en plus vite.
Obstacles en rythme : sauter (bas), glisser (haut), se décaler (gauche ou droite), choisir la bonne porte.
Frotter les taches au passage pour le score ; attraper les flaques pour l'eau.
Maintenir le bouton « se retourner » pour voir le tueur, au risque de rater l'obstacle suivant.
3 vies ; chaque erreur rapproche le tueur.

Pouvoirs du savon
Proposition : un seul bouton « pouvoir » dont l'effet change selon la phase, un pouvoir automatique lié à l'eau, et le Grand Bain déclenché par le joueur. L'eau est la ressource commune.
Pouvoir
Déclenchement
Effet
Coût
Statut
Coup de mousse
Automatique quand le savon est mouillé
Chaque frottement réussi nettoie plus vite
Un peu d'eau par frottement
À garder
Bulle de silence
Bouton pouvoir, dans la maison
Quelques secondes presque sans bruit, la jauge de bruit redescend
Eau
À garder
Traînée savonneuse
Bouton pouvoir, pendant la poursuite
Flaque derrière soi : le tueur glisse et recule
Eau
Fusionnée avec la bulle (même bouton)
Grand Bain
Bouton dédié quand la jauge de combo est pleine
Une vague nettoie toutes les taches proches d'un coup
Beaucoup de bruit (risque d'attirer le tueur)
Proposé en manuel, à tester


Pourquoi le Grand Bain en manuel : le joueur choisit son moment, ce qui crée un pari entre score et survie. Aujourd'hui il se déclenche tout seul dans le prototype.
Contrôles sur la borne
Le jeu se joue côté joueur 1 (rouge) : un joystick et trois boutons du bas pour tout le jeu, le Grand Bain en haut pour éviter de le lancer par erreur, deux boutons gardés libres.

commandes du joueur 1 sur la borne Anatidae · proposition
Les boutons du bas sont sous les doigts au repos ; à vérifier sur la vraie borne que chaque numéro de bouton correspond à cette position. Au clavier (tests) : flèches, Espace = frotter, E = pouvoir, C = se retourner.
La peur
La peur monte en trois temps : on l'entend, on l'entrevoit, puis il surgit. Le tueur vient à son propre rythme, pas seulement quand le joueur se trompe.
Moment
Événement
Effet
Salle de bain, début
Coups à la porte, pas au-dessus
Son seul, texte d'ambiance
Salle de bain
Il passe dans le couloir derrière l'ouverture du mur
Bug caméra VHS
Salle de bain
La lumière se coupe, il surgit devant le savon
Jumpscare + bug caméra
Salle de bain
Son visage dans le miroir du lavabo
Jumpscare + bug caméra
Salle de bain, fin
La porte est forcée si le temps est écoulé
Passage en cuisine
Cuisine
La radio s'allume toute seule
Bruit qui monte à chaque temps
Cuisine
Il passe dans le salon, puis se poste derrière la fenêtre
Bug caméra, il regarde le joueur
Cuisine, fin
Il défonce la porte
Bug caméra, cri, début de la poursuite
Poursuite
On se retourne et il est à moins de 4 m
Son de frayeur, secousse


Bugs caméra VHS : à chaque vraie apparition, l'image se fige, décroche ou passe en neige (« TRACKING », « NO SIGNAL ») pendant 0,2 s environ, au maximum une fois toutes les 10 s, pour garder l'effet de surprise.
Direction artistique
Un mélange 2D et 3D vu à travers une vieille cassette VHS : décors dessinés par les créas, savon et tueur en 3D, le tout filmé comme un enregistrement trouvé.
Décors en 2D : longs décors peints en couches (fond, murs, meubles découpés, premier plan sombre), qui défilent avec la caméra. Les meubles peuvent venir d'assets existants.
Personnages en 3D : le savon et le tueur ; les objets qui tombent aussi.
Lumière : ampoules nues avec halo, cône de lumière et poussière ; maison sombre, lumière douce autour du savon.
Palette : savon rose, murs vert-gris délavés, sang rouge foncé, eau bleue lumineuse (seule couleur vive avec le savon).
Rendu VHS : grain, lignes de balayage, couleurs qui bavent, bande de tracking occasionnelle, coins sombres. Intensité réglable (40 % par défaut) ; l'effet fort est réservé aux moments de peur.
Interface façon magnétoscope : police VT323, « PLAY ▶ » puis « ● REC » pendant la poursuite, compteur « SP 0:01:23 » et date « NOV. 26 1998 ».
Inspirations : Inside et Little Nightmares (plateforme sombre), Doors (poursuite), photos de couloirs et de pièces éclairées à l'ampoule (moodboard).
À éviter (retours de l'équipe) : typographies arrondies et effets 3D sur le titre.
Son et musique
Trois musiques, une par phase, qui gagnent des couches quand le joueur enchaîne les bons frottements ; le son est aussi le premier signal du danger.
Musique
Tempo
Ambiance
Couches
1. Salle de bain
84 BPM
Douce, inquiétante, façon boîte à musique
Combo ×3, ×8, ×15 = 1, 2, 3 couches en plus
2. Cuisine
110 BPM
Plus rapide, plus tendue
Idem
3. Poursuite
140 → 200 BPM
Intense, toutes les couches dès le départ
Accélère de 10 BPM toutes les 4 mesures


Bruitages clés : frottement et mousse, couinement d'un frottement raté, frottement à sec, « glou-glou » de l'eau, coups à la porte, pas du tueur, radio, cri, grésillement des bugs VHS.
À faire dans Unity : synchroniser le jeu sur l'horloge audio (AudioSettings.dspTime), pas sur les images, pour que le rythme reste juste sur la borne.
Question ouverte : qui compose les musiques (création, banque libre de droits) ?
Score, victoire et défaite
On gagne en sortant de la maison pendant la poursuite ; on perd si le tueur attrape le savon. Le score récompense le rythme, la propreté et la distance.
Source de points
Valeur dans le prototype
Frottement sur le temps
Points × multiplicateur de combo (jusqu'à ×4)
Tache nettoyée en poursuite
150 × multiplicateur
Obstacle bien passé
50 à 200
Distance parcourue en poursuite
10 par mètre
Bonus de fuite (victoire)
5 000


Écran de fin : frottements sur le temps, taches nettoyées, combo max, distance, bonus de fuite, meilleur score.
Rejouabilité : classement des meilleurs scores sur la borne et sur le site, parties courtes, tempo qui pousse à faire mieux.
Questions ouvertes : peut-on perdre dans la maison (temps écoulé) ou seulement en poursuite ? Une fin secrète si tout est nettoyé ?
Contraintes techniques
Le jeu tourne dans un navigateur sur une borne sans carte graphique : tout doit rester léger et respecter les règles d'Anatidae Arcade.
Contrainte
Détail
Moteur
Unity (Anatidae Toolkit), export WebGL
Écran
1920×1080
Navigateur
Firefox ESR, pas de carte graphique : peu de lumières en temps réel, éclairage précalculé quand c'est possible
Bouton blanc
Retour obligatoire au menu de la borne (localhost:3000)
Inactivité
Retour automatique au menu après 60 s sans action
Joystick
Zone morte à prévoir
Scores et réglages
API extradata d'Anatidae (lecture et écriture par jeu), reliée au site et au back-office
Back-office
Au minimum : réglage de la difficulté (vitesse, tolérance du rythme, sensibilité au bruit, phase de départ)
Rendu VHS
Effet en post-traitement, désactivable si la borne rame
Versionnage
GitHub avec .gitignore Unity, Git LFS pour les gros fichiers, une scène modifiée par une seule personne à la fois


Pistes Unity : URP, Cinemachine pour les caméras, ProBuilder pour les volumes, décors 2D en SpriteRenderer, taches en Decal Projector, tueur animé avec Mixamo.
Livrables et équipe
La SAÉ demande quatre rendus, réalisés par une équipe de cinq : trois développeurs et deux créatifs.
Livrable
Contenu
Le jeu
Version jouable sur la borne Anatidae
Site façon Kickstarter
Suivi de l'avancement : actualités, maquettes, captures, FAQ
Site promo + back-office
Présentation du jeu, scores, réglages à distance via l'API
Vidéo d'attraction
20 s pour l'écran d'attente de la borne

Équipe : Shéra, Houroiti, Thaïs, Myriam, Simon. Répartition des rôles à compléter (dev gameplay, dev site et API, créa décors, créa personnages et interface, son).
Usage de l'IA : aide pour certains textes et pour prototyper rapidement des idées de gameplay ; les choix créatifs, les graphismes et le développement final sont faits par l'équipe.
Décisions à prendre
La priorité est de choisir une mécanique centrale qui lie musique, rythme et nettoyage : c'est elle qui rendra le jeu vraiment original.
Mécanique centrale : pistes à voter
Piste
Principe
Pourquoi c'est fort
Les taches chantent
Chaque tache fredonne une voix qui couvre ton bruit ; la nettoyer la fait taire.
Au début on est caché par le bruit, à la fin exposé par le silence.
Nettoyer, c'est composer
Chaque tache nettoyée ajoute un instrument ; la chanson complète attire le tueur.
La réussite est exactement ce qui met en danger.
Statues musicales
Quand la musique s'arrête, il ne faut plus bouger.
Compris en 5 secondes sur une borne.
Le tempo, c'est toi
La vitesse de frottement donne le tempo ; le tueur avance à ce tempo.
Le joueur contrôle le danger.
Frotter sur ses pas
Quand il approche, la musique se coupe : on frotte sur ses pas pour être couvert.
Le rythme et la peur ne font plus qu'un.
Le geste est la note
On frotte au joystick (gauche-droite, cercle, haut-bas) selon la forme de la tache.
Le geste de nettoyer devient l'entrée rythmique.

À trancher en équipe
☐ Voter la mécanique centrale (1 ou 2 pistes combinées)
☐ Garder ou couper chaque pouvoir ; Grand Bain manuel ou automatique
☐ Saut au joystick (▲) ou sur un bouton
☐ Durée cible d'une partie (3 min proposées)
☐ Défaite possible dans la maison ou seulement en poursuite
☐ Raconter l'histoire des victimes (indices, fin secrète) ou non
☐ Âge conseillé affiché sur la borne et le site
☐ Qui fait la musique et les sons
☐ Répartition des rôles dans l'équipe
☐ Vérifier sur la borne la correspondance numéro de bouton et position
