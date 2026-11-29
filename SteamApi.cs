using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DevourMorePlayers;

internal static class SteamApi
{
    private const string Lib = "steam_api64";

    static SteamApi()
    {
        NativeLibrary.SetDllImportResolver(typeof(SteamApi).Assembly, Resolve);
    }

    private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? path) =>
        name == Lib ? GetModuleHandle("steam_api64.dll") : IntPtr.Zero;

    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string name);

    [DllImport(Lib, EntryPoint = "SteamAPI_SteamMatchmaking_v009")] private static extern IntPtr MatchmakingInterface();
    [DllImport(Lib, EntryPoint = "SteamAPI_SteamFriends_v018")] private static extern IntPtr FriendsInterface();
    [DllImport(Lib, EntryPoint = "SteamAPI_SteamUser_v023")] private static extern IntPtr UserInterface();

    [DllImport(Lib, EntryPoint = "SteamAPI_ISteamMatchmaking_GetNumLobbyMembers")]
    private static extern int NumLobbyMembers(IntPtr self, ulong lobby);

    [DllImport(Lib, EntryPoint = "SteamAPI_ISteamMatchmaking_GetLobbyMemberByIndex")]
    private static extern ulong LobbyMemberByIndex(IntPtr self, ulong lobby, int index);

    [DllImport(Lib, EntryPoint = "SteamAPI_ISteamMatchmaking_GetLobbyMemberData")]
    private static extern IntPtr LobbyMemberData(IntPtr self, ulong lobby, ulong user, [MarshalAs(UnmanagedType.LPUTF8Str)] string key);

    [DllImport(Lib, EntryPoint = "SteamAPI_ISteamMatchmaking_SetLobbyMemberData")]
    private static extern void SetLobbyMemberData(IntPtr self, ulong lobby,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string key, [MarshalAs(UnmanagedType.LPUTF8Str)] string value);

    [DllImport(Lib, EntryPoint = "SteamAPI_ISteamFriends_GetFriendPersonaName")]
    private static extern IntPtr FriendPersonaName(IntPtr self, ulong user);

    [DllImport(Lib, EntryPoint = "SteamAPI_ISteamUser_GetSteamID")]
    private static extern ulong SteamId(IntPtr self);

    public static ulong MySteamId() => SteamId(UserInterface());

    public static int MemberCount(ulong lobby) => NumLobbyMembers(MatchmakingInterface(), lobby);

    public static ulong Member(ulong lobby, int index) => LobbyMemberByIndex(MatchmakingInterface(), lobby, index);

    public static string MemberData(ulong lobby, ulong user, string key) =>
        Marshal.PtrToStringUTF8(LobbyMemberData(MatchmakingInterface(), lobby, user, key)) ?? string.Empty;

    public static void SetMyData(ulong lobby, string key, string value) => SetLobbyMemberData(MatchmakingInterface(), lobby, key, value);

    public static string Name(ulong user) => Marshal.PtrToStringUTF8(FriendPersonaName(FriendsInterface(), user)) ?? string.Empty;
}
