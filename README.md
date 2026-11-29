# DevourMorePlayers

Mod BepInEx pour DEVOUR qui permet d'héberger des parties à plus de 4 joueurs, jusqu'à 16.

Projet non officiel, sans lien avec Straight Back Games. Parties privées uniquement, entre joueurs qui ont tous le jeu sur Steam et tous le mod.

## Ce que ça fait

- L'hôte choisit le nombre maximum de joueurs, de 2 à 16, avec un curseur sur l'écran d'hébergement.
- Le lobby Steam et la session réseau acceptent ce nombre de joueurs.
- Au-delà de 4, un tableau liste tous les joueurs du lobby avec leur personnage et s'ils sont prêts. Les joueurs qui n'ont pas de place sur la scène y choisissent leur personnage et se déclarent prêts.
- L'IA du démon et des animaux tient compte de tous les joueurs : lampe UV, vue, ouïe, contact.
- La difficulté augmente avec le nombre de joueurs : plus de démons, crises de rage plus rapprochées. Réglable.
- Les joueurs au-delà de 4 retrouvent leurs statistiques et leurs objets achetés, vérifiés par Steam comme pour les autres.
- Les fins de partie et l'horloge fonctionnent au-delà de 4 joueurs.
- Les joueurs au-delà de 4 apparaissent écartés autour des points d'apparition, pas les uns sur les autres.
- Un joueur dont la version du mod diffère de celle de l'hôte est refusé à l'entrée, avec un message qui explique pourquoi.
- Mode spectateur (expérimental) : un joueur peut suivre la partie sans personnage, depuis une caméra qui suit les autres.
- Le mod se met à jour tout seul. Un message s'affiche quand une nouvelle version est prête.

## Limites connues

- Le lobby du jeu n'a que 4 emplacements visibles sur la scène. Les joueurs suivants apparaissent dans le tableau, pas en 3D.
- Les cinématiques de fin ne montrent que 4 personnages, dont toujours le joueur local.
- Le bilan de fin affiche 4 joueurs ; les autres y retrouvent leurs propres statistiques.
- Testé en partie réelle à 8 joueurs. Au-delà, rien n'est vérifié.

## Installer

Téléchargez `DevourMorePlayers.zip` dans les [versions publiées](../../releases/latest), dézippez-le, fermez DEVOUR et lancez `Installer.bat`.

L'installateur trouve le dossier du jeu grâce à Steam et y copie BepInEx, fourni dans l'archive, ainsi que le mod. Il ne modifie aucun fichier de DEVOUR et ne télécharge rien. `Installer.bat` lance simplement `fichiers\installer.ps1`, lisible avant exécution ; l'option `-ExecutionPolicy Bypass` sert seulement à autoriser ce script local au double-clic.

Le premier démarrage du jeu dure une à plusieurs minutes, avec un écran noir.

Pour désinstaller : `Desinstaller.bat`.

## Configurer

Le nombre de joueurs se règle avec le curseur de l'écran d'hébergement. Seul le réglage de l'hôte compte.

Le fichier `BepInEx\config\devour.moreplayers.cfg` contient aussi :

- `MaxPlayers` (défaut 8, de 2 à 16) : la valeur du curseur.
- `AutoUpdate` (défaut activé) : au lancement du jeu, le mod vérifie s'il existe une version plus récente et l'installe pour le lancement suivant. Les mises à jour sont signées ; une mise à jour qui ne porte pas la signature de l'auteur est refusée.
- `DifficultyScale` (défaut 1, de 0 à 3) : pour l'hôte, au-delà de 4 joueurs. 0 garde les réglages du jeu pour 4 joueurs, 1 ajoute des démons et rapproche les crises de rage en proportion des joueurs en plus, 2 double cet effet.
- `RequireSameVersion` (défaut activé) : l'hôte refuse les joueurs qui n'ont pas la même version du mod.
- `ShowRoster` (défaut activé) : affiche le tableau des joueurs au-delà de 4.
- `RequireAllReady` (défaut activé) : l'hôte ne peut lancer que lorsque tous les joueurs hors scène sont prêts.
- `Diagnostics` et `TraceConnections` : écrivent dans `BepInEx\LogOutput.log` ce que le mod observe. Sans pseudo ni identifiant Steam.

## Compiler

Il faut un SDK .NET 8 ou plus récent, DEVOUR, et BepInEx 6 Bleeding Edge (Unity IL2CPP, Windows x64, build 793 ou plus récent) installé dans le dossier du jeu et lancé une fois.

```powershell
dotnet build DevourMorePlayers.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Devour"
```

Pour ne pas retaper le chemin, on peut le placer dans un fichier `DevourMorePlayers.csproj.user`, ignoré par git :

```xml
<Project>
  <PropertyGroup>
    <GameDir>D:\Jeux\Steam\steamapps\common\Devour</GameDir>
  </PropertyGroup>
</Project>
```

Les références sont lues dans le dossier du jeu. Ce dépôt ne contient aucun fichier de DEVOUR.

## Licence

Le code de ce dépôt est sous licence MIT (fichier `LICENSE`). L'archive d'installation contient BepInEx, sous licence LGPL 2.1 (voir `installer\LICENCE-BepInEx.txt`).
