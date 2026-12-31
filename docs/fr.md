# Bangré Néo Lab · Guide de démonstration

[English](../README.md) · [V1 signée](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/v1.0.0) · [Discovery de test](https://github.com/UlkhadPharaon/bangre-neo-lab-xr/releases/tag/discovery-v1.5.1-qa)

## Un laboratoire de réalité virtuelle sur un téléphone Android de milieu de gamme

Sur mon **TECNO SPARK 40 Pro+**, j’ai réussi à faire fonctionner le **suivi de position et de rotation à six degrés de liberté (6DoF)** et le **suivi des mains** en même temps. Je peux me pencher au-dessus de la paillasse, saisir un tube entre le pouce et l’index et tourner le poignet pour verser son contenu.

[![Ma main s’approche des tubes pendant que je me penche vers la paillasse](media/hand-tracking.gif)](media/osmosis.mp4)

*Extrait de V1 sur téléphone. Regardez comment la perspective change quand je m’approche des tubes.*

La difficulté, c’est que la même caméra arrière doit voir la pièce pour repérer mes déplacements et distinguer mes doigts pour détecter la pince. Plus j’approche la main, plus je masque la pièce. J’ai travaillé sur le filtrage des petits tremblements et la réponse aux gestes rapides. Pour moi, le déclic a été de pouvoir regarder la solution changer de couleur sans avoir à réfléchir aux commandes.

## Démonstration en une minute avec Discovery

1. **Montrez le déplacement.** Sur un téléphone compatible ARCore, ouvrez **Réglages → 6DOF + mains → Appliquer et tester**. Autorisez la caméra. Pour la vue stéréoscopique, activez **Casque**. Visez une surface éclairée et texturée, déplacez doucement le téléphone et attendez la fin du compte à rebours.
2. **Montrez la prise.** Présentez la paume à 30–45 cm de la caméra arrière, pointez la cible et pincez. En cas de perte du suivi, écartez la main pour laisser la caméra retrouver ses repères.
3. **Faites verser le public.** Dans **Chimie en couleurs**, attendez **À mon tour**. Pincez le tube, levez-le vers la droite et tournez le poignet. Observez la couleur du mélange. Pour montrer un geste à deux mains, choisissez **Explorer** en biologie et écartez les mains en maintenant les deux pinces.

[Voir le versement sur téléphone · 1 min 55 s](media/chemistry.mp4) · [Code du suivi des mains](../Discovery/Assets/NeoXR/Diagnostics/SpatialHands.cs)

![Le laboratoire au coucher du soleil](media/courtyard.jpg)

Au Burkina Faso, j’ai créé Bangré Néo Lab dans le cadre de TKS Innovate pour permettre aux élèves de manipuler des modèles scientifiques sur un téléphone. Les deux applications s’installent séparément sur Android 8 ou supérieur, avec un processeur ARM64.

## Présenter l’osmose avec V1

1. Ouvrez **Sans caméra → Commencer → Entrer sans les mains**. Demandez au public de prédire le sens du déplacement de l’eau.
2. Comparez les trois bains. Observez la forme du globule rouge et les flèches qui indiquent les échanges.
3. Proposez le cas suivant avant de montrer la correction. Quel indice permet de prévoir si le globule va gonfler ou rétrécir ?

[Voir la manipulation sur téléphone · 2 min 21 s](media/osmosis.mp4)

Discovery 1.5.1 porte une signature Android de débogage. Pour chaque version, téléchargez le fichier APK et son empreinte SHA-256 depuis la même page. [Vérifier le téléchargement et ouvrir les projets Unity](build.md).
