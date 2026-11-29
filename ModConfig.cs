using System;
using BepInEx.Configuration;

namespace DevourMorePlayers;

internal sealed class ModConfig
{
    public const int VanillaMaxPlayers = 4;

    public const int MinPlayers = 2;
    public const int MaxPlayersCeiling = 16;

    public ConfigEntry<int> MaxPlayers { get; }
    public ConfigEntry<bool> AutoUpdate { get; }
    public ConfigEntry<float> DifficultyScale { get; }
    public ConfigEntry<bool> RequireSameVersion { get; }
    public ConfigEntry<bool> ShowRoster { get; }
    public ConfigEntry<bool> RequireAllReady { get; }
    public ConfigEntry<bool> AlwaysShowRoster { get; }
    public ConfigEntry<bool> Diagnostics { get; }
    public ConfigEntry<bool> TraceConnections { get; }

    public ModConfig(ConfigFile file)
    {
        MaxPlayers = file.Bind(
            "General", "MaxPlayers", 8,
            new ConfigDescription(
                "Nombre maximum de joueurs dans la partie que vous hebergez. Se regle aussi avec le curseur de l'ecran d'hebergement. Seul le reglage de l'hote compte.",
                new AcceptableValueRange<int>(MinPlayers, MaxPlayersCeiling)));

        AutoUpdate = file.Bind(
            "General", "AutoUpdate", true,
            "Au lancement du jeu, verifie s'il existe une version plus recente du mod et l'installe pour le lancement suivant. Les mises a jour sont signees ; une mise a jour non signee par l'auteur est refusee.");

        DifficultyScale = file.Bind(
            "Equilibrage", "DifficultyScale", 1f,
            new ConfigDescription(
                "Pour l'hote, au-dela de quatre joueurs : 0 garde les reglages du jeu pour quatre, 1 ajoute des demons et raccourcit l'attente entre les crises de rage en proportion des joueurs en plus, 2 double cet effet.",
                new AcceptableValueRange<float>(0f, 3f)));

        RequireSameVersion = file.Bind(
            "Lobby", "RequireSameVersion", true,
            "Pour l'hote : refuse les joueurs qui n'ont pas exactement la meme version du mod, avec un message qui leur explique pourquoi.");

        ShowRoster = file.Bind(
            "Lobby", "ShowRoster", true,
            "Affiche dans le lobby la liste de tous les joueurs, avec leur personnage et s'ils sont prets, quand il y a plus de quatre joueurs. Les joueurs hors scene y choisissent leur personnage et se declarent prets.");

        RequireAllReady = file.Bind(
            "Lobby", "RequireAllReady", true,
            "Pour l'hote : n'autorise le lancement que lorsque tous les joueurs hors scene equipes du mod sont prets.");

        AlwaysShowRoster = file.Bind(
            "Debug", "AlwaysShowRoster", false,
            "Affiche le tableau des joueurs meme a quatre joueurs ou moins.");

        Diagnostics = file.Bind(
            "Debug", "Diagnostics", true,
            "Ecrit dans le journal BepInEx les valeurs lues dans le jeu (tailles de lobby, de session, de tableaux). Ne modifie rien.");

        TraceConnections = file.Bind(
            "Debug", "TraceConnections", true,
            "Journalise l'arrivee de chaque joueur : demande, acceptation ou refus avec sa raison, case attribuee. Sans pseudo ni identifiant Steam. Necessite Diagnostics. A desactiver si le jeu plante quand un joueur rejoint.");
    }

    public static int ClampMaxPlayers(int requested) => Math.Clamp(requested, MinPlayers, MaxPlayersCeiling);
}
