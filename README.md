# DevourMorePlayers

Mod BepInEx pour DEVOUR qui permet d'héberger des parties à plus de 4 joueurs, jusqu'à 16.

Projet non officiel, sans lien avec Straight Back Games. Parties privées uniquement, entre joueurs qui ont tous le jeu sur Steam et tous le mod.

## Ce que ça fait

- L'hôte choisit le nombre maximum de joueurs, de 2 à 16, avec un curseur sur l'écran d'hébergement.
- Le lobby Steam et la session réseau acceptent ce nombre de joueurs.
- Le bouton d'invitation reste actif au-delà de 4 joueurs, et un compteur s'affiche à côté du nom du serveur.
- L'IA du démon et des animaux tient compte de tous les joueurs, pas seulement des quatre premiers : lampe UV, vue, ouïe, contact.

## Limites connues

- Le lobby du jeu n'a que 4 emplacements. À partir du cinquième, les joueurs sont connectés mais n'y apparaissent pas : pas de personnage visible, pas de bouton « prêt ». Ils jouent ensuite normalement, avec le dernier personnage qu'ils avaient choisi.
- Testé en partie réelle à 8 joueurs. Au-delà, rien n'est vérifié.
- Les statistiques de fin de partie n'ont que 4 places : au-delà, seuls quatre joueurs y figurent.
- Les cinématiques de fin prévoient 4 personnages.

## Installer

Téléchargez la dernière archive dans les [versions publiées](../../releases/latest), dézippez-la, fermez DEVOUR et lancez `Installer.bat`. Tout est dans l'archive, BepInEx compris.

Le premier démarrage du jeu dure une à plusieurs minutes, avec un écran noir.

Pour désinstaller : `Desinstaller.bat`.

## Configurer

Le nombre de joueurs se règle avec le curseur de l'écran d'hébergement. Seul le réglage de l'hôte compte.

Le fichier `BepInEx\config\devour.moreplayers.cfg` contient aussi :

- `MaxPlayers` (défaut 8, de 2 à 16) : la valeur du curseur.
- `AutoUpdate` (défaut activé) : au lancement du jeu, le mod vérifie s'il existe une version plus récente et l'installe pour le lancement suivant. Les mises à jour sont signées ; une mise à jour qui ne porte pas la signature de l'auteur est refusée.
- `Diagnostics` et `TraceConnections` : écrivent dans `BepInEx\LogOutput.log` ce que le mod observe. Sans pseudo ni identifiant Steam.

## Compiler

Il faut un SDK .NET 8 ou plus récent, DEVOUR, et BepInEx 6 Bleeding Edge (Unity IL2CPP, Windows x64, build 793 ou plus récent) installé dans le dossier du jeu et lancé une fois.

```powershell
dotnet build DevourMorePlayers.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Devour"
```

Les références sont lues dans le dossier du jeu. Ce dépôt ne contient aucun fichier de DEVOUR.
