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

        Diagnostics = file.Bind(
            "Debug", "Diagnostics", true,
            "Ecrit dans le journal BepInEx les valeurs lues dans le jeu (tailles de lobby, de session, de tableaux). Ne modifie rien.");

        TraceConnections = file.Bind(
            "Debug", "TraceConnections", true,
            "Journalise l'arrivee de chaque joueur : demande, acceptation ou refus avec sa raison, case attribuee. Sans pseudo ni identifiant Steam. Necessite Diagnostics. A desactiver si le jeu plante quand un joueur rejoint.");
    }

    public static int ClampMaxPlayers(int requested) => Math.Clamp(requested, MinPlayers, MaxPlayersCeiling);
}
