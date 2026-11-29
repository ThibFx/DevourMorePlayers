using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Horror;
using Photon.Bolt;
using UnityEngine;
using UnityEngine.UI;

namespace DevourMorePlayers;

public sealed class RosterUpdater : MonoBehaviour
{
    public RosterUpdater(IntPtr pointer) : base(pointer) { }

    private void Update()
    {
        Roster.Tick();
        InventoryExtras.Tick();
        Spectator.Tick();
        Notice.Tick();
    }
}

internal static class Roster
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private const string KeyVersion = "dmp.v";
    private const string KeyCharacter = "dmp.c";
    private const string KeyReady = "dmp.r";
    private const string KeySpectator = "dmp.s";
    private const string PrefsCharacter = "SurvivalPrefabId";
    private const float Interval = 0.5f;

    private sealed class Member
    {
        public ulong Id;
        public string Name = string.Empty;
        public string Version = string.Empty;
        public string Character = string.Empty;
        public bool Ready;
        public bool Spectator;
        public bool HasSlot;
        public bool IsMe;
    }

    private static readonly List<Member> Members = new();
    private static readonly List<string> Characters = new();
    private static readonly Dictionary<string, string> Published = new();
    private static readonly HashSet<string> Reported = new();

    private static float _next;
    private static ulong _lobby;
    private static ulong _me;
    private static bool _ready;

    public static bool WantsSpectate { get; private set; }
    private static GameObject? _spectateButton;
    private static Text? _spectateLabel;
    private static Action? _onSpectate;
    private static bool _hasSlot = true;
    private static string _status = string.Empty;
    private static float _statusUntil;

    private static Menu? _menu;
    private static SurvivalLobbyController? _controller;

    private static GameObject? _root;
    private static Text? _list;
    private static GameObject? _controls;
    private static Text? _characterLabel;
    private static Text? _readyLabel;
    private static readonly List<Selectable> Buttons = new();
    private static readonly GamepadLink Link = new(() => _menu?.lobbyReady);
    private static Action? _onPrevious, _onNext, _onReady;

    public static void Install(Plugin plugin)
    {
        plugin.TryPatch(typeof(Menu), nameof(Menu.OnLobbyStartButtonClick), Type.EmptyTypes,
            prefix: typeof(Roster).GetMethod(nameof(StartPrefix), Flags));
        plugin.AddComponent<RosterUpdater>();
    }

    public static void Tick()
    {
        if (!Plugin.Settings.ShowRoster.Value || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Interval;

        try
        {
            var lobby = CurrentLobby();
            if (lobby == 0)
            {
                if (_menu == null || _menu.lobbyCanvasGroup == null || _menu.lobbyCanvasGroup.alpha < 0.5f) Leave();
                else Hide();
                return;
            }

            if (lobby != _lobby) Enter(lobby);

            Publish();
            Read();
            Draw();
        }
        catch (Exception e)
        {
            ReportOnce($"erreur:{e.GetType().Name}", $"[joueurs] tableau des joueurs interrompu ({e.GetType().Name}: {e.Message})");
            Hide();
        }
    }

    private static ulong CurrentLobby()
    {
        if (_menu == null) _menu = UnityEngine.Object.FindObjectOfType<Menu>();
        if (_menu == null || !BoltNetwork.IsRunning) return 0;

        var group = _menu.lobbyCanvasGroup;
        if (group == null || group.alpha < 0.5f) return 0;
        if (SubmenuOpen()) return 0;

        if (_controller == null) _controller = UnityEngine.Object.FindObjectOfType<SurvivalLobbyController>();
        if (_controller == null) return 0;

        return _menu.steamLobbyID.m_SteamID;
    }

    private static bool SubmenuOpen()
    {
        var m = _menu!;
        return Visible(m.lobbyOptionsCanvasGroup) || Visible(m.lobbyOutfitCanvasGroup) || Visible(m.lobbyFlashlightCanvasGroup)
               || Visible(m.lobbyPerksSharedControlsCanvasGroup) || Visible(m.lobbyPerksGroup1CanvasGroup) || Visible(m.lobbyPerksGroup2CanvasGroup)
               || Visible(m.lobbyPetsCanvasGroup) || Visible(m.lobbyEmotesCanvasGroup) || Visible(m.lobbyMapsCanvasGroup);
    }

    private static bool Visible(CanvasGroup? group) => group != null && group.alpha > 0.5f && group.gameObject.activeInHierarchy;

    private static void Enter(ulong lobby)
    {
        _lobby = lobby;
        _me = SteamApi.MySteamId();
        _ready = false;
        WantsSpectate = false;
        Published.Clear();
        Characters.Clear();
        LoadCharacters();
        Plugin.Logger.LogInfo($"[joueurs] lobby Steam rejoint, {Characters.Count} personnages disponibles");
    }

    private static void Leave()
    {
        _lobby = 0;
        _controller = null;
        Hide();
    }

    private static void LoadCharacters()
    {
        var prefabs = _controller?.survivalPrefabs;
        var helpers = OptionsHelpers.singleton;
        if (prefabs == null || helpers == null) return;

        for (var i = 0; i < prefabs.Length; i++)
        {
            var entity = prefabs[i]?.GetComponent<BoltEntity>();
            if (entity == null) continue;

            var name = helpers.SurvivalPrefabIdToString(entity.PrefabId);
            if (!string.IsNullOrEmpty(name) && helpers.IsCharacterUnlocked(name) && !Characters.Contains(name)) Characters.Add(name);
        }
    }

    private static void Publish()
    {
        _hasSlot = HasSlot(_me);
        var ready = _hasSlot ? _menu!.IsLobbyReady() : _ready;

        Set(KeyVersion, Plugin.Version);
        Set(KeyCharacter, CurrentCharacter());
        Set(KeyReady, ready ? "1" : "0");
        Set(KeySpectator, WantsSpectate ? "1" : "0");
    }

    private static void Set(string key, string value)
    {
        if (Published.TryGetValue(key, out var old) && old == value) return;
        SteamApi.SetMyData(_lobby, key, value);
        Published[key] = value;
    }

    private static string CurrentCharacter() => PlayerPrefs.GetString(PrefsCharacter, "Molly");

    private static bool HasSlot(ulong steamId)
    {
        var players = _controller?.state?.Players;
        if (players == null) return true;

        var id = steamId.ToString();
        for (var i = 0; i < players.Length; i++)
        {
            if (players[i].PlayerId == id) return true;
        }
        return false;
    }

    private static void Read()
    {
        Members.Clear();
        var count = SteamApi.MemberCount(_lobby);
        for (var i = 0; i < count; i++)
        {
            var id = SteamApi.Member(_lobby, i);
            if (id == 0) continue;

            var name = SteamApi.Name(id);
            Members.Add(new Member
            {
                Id = id,
                Name = string.IsNullOrWhiteSpace(name) ? $"Joueur {i + 1}" : name,
                Version = SteamApi.MemberData(_lobby, id, KeyVersion),
                Character = SteamApi.MemberData(_lobby, id, KeyCharacter),
                Ready = SteamApi.MemberData(_lobby, id, KeyReady) == "1",
                Spectator = SteamApi.MemberData(_lobby, id, KeySpectator) == "1",
                HasSlot = HasSlot(id),
                IsMe = id == _me,
            });
        }
    }

    private static void Draw()
    {
        if (Members.Count <= ModConfig.VanillaMaxPlayers && _hasSlot && !Plugin.Settings.AlwaysShowRoster.Value)
        {
            Hide();
            return;
        }

        if (_root == null) Build();
        if (_root == null || _list == null) return;
        _root.SetActive(true);

        var text = new StringBuilder();
        text.Append($"<b>Joueurs : {Members.Count}</b>\n");
        foreach (var m in Members)
        {
            var name = Escape(m.Name);
            if (m.IsMe) name = $"<b>{name}</b>";

            string state;
            if (string.IsNullOrEmpty(m.Version)) state = "<color=#999999>sans le mod</color>";
            else if (m.Spectator) state = "<color=#8AB4F8>spectateur</color>";
            else if (m.Ready) state = "<color=#7CD67C>prêt</color>";
            else state = "<color=#E0A040>pas prêt</color>";

            var character = string.IsNullOrEmpty(m.Character) ? "?" : Escape(Pretty(m.Character));
            var place = m.HasSlot ? string.Empty : " <color=#999999>(hors scène)</color>";
            var version = !string.IsNullOrEmpty(m.Version) && m.Version != Plugin.Version ? $" <color=#E05050>v{Escape(m.Version)}</color>" : string.Empty;

            text.Append($"{name}{place} · {character} · {state}{version}\n");
        }

        if (_status.Length > 0 && Time.unscaledTime < _statusUntil) text.Append($"\n<color=#E05050>{Escape(_status)}</color>");
        _list.text = text.ToString();

        if (_spectateButton != null) _spectateButton.SetActive(!BoltNetwork.IsServer);
        if (_spectateLabel != null) _spectateLabel.text = WantsSpectate ? "Spectateur : oui" : "Spectateur : non";

        var showControls = !_hasSlot && !WantsSpectate;
        if (_controls != null) _controls.SetActive(showControls);
        if (showControls && Buttons.Count > 0) Link.Attach(Buttons[Buttons.Count - 1]);
        else Link.Detach();
        if (showControls)
        {
            if (_characterLabel != null) _characterLabel.text = Pretty(CurrentCharacter());
            if (_readyLabel != null) _readyLabel.text = _ready ? "Prêt !" : "Je suis prêt";
        }
    }

    private static void Hide()
    {
        Link.Detach();
        if (_root != null) _root.SetActive(false);
    }

    private static string Pretty(string character) =>
        character.StartsWith("Survival", StringComparison.Ordinal) ? character.Substring("Survival".Length) : character;

    private static string Escape(string s) => s.Replace("<", "‹").Replace(">", "›");

    private static void ChangeCharacter(int step)
    {
        try
        {
            if (Characters.Count == 0) LoadCharacters();
            if (Characters.Count == 0) return;

            var index = Characters.IndexOf(CurrentCharacter());
            index = index < 0 ? 0 : (index + step + Characters.Count) % Characters.Count;
            PlayerPrefs.SetString(PrefsCharacter, Characters[index]);
            PlayerPrefs.Save();
            _ready = false;
            _next = 0f;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[joueurs] changement de personnage impossible ({e.GetType().Name}: {e.Message})");
        }
    }

    private static void ToggleSpectate()
    {
        WantsSpectate = !WantsSpectate;
        _next = 0f;
    }

    private static void ToggleReady()
    {
        _ready = !_ready;
        _next = 0f;
    }

    private static bool StartPrefix()
    {
        try
        {
            if (!Plugin.Settings.RequireAllReady.Value || !BoltNetwork.IsServer || _lobby == 0) return true;

            Read();
            var waiting = new List<string>();
            foreach (var m in Members)
            {
                if (!m.HasSlot && !m.Spectator && !string.IsNullOrEmpty(m.Version) && !m.Ready) waiting.Add(m.Name);
            }

            if (waiting.Count == 0) return true;

            _status = "En attente : " + string.Join(", ", waiting);
            _statusUntil = Time.unscaledTime + 6f;
            _next = 0f;
            Plugin.Logger.LogInfo($"[joueurs] lancement retenu, {waiting.Count} joueur(s) pas prets");
            return false;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"[joueurs] verification des joueurs prets impossible ({e.GetType().Name}: {e.Message})");
            return true;
        }
    }

    private static void ReportOnce(string key, string message)
    {
        if (Reported.Add(key)) Plugin.Logger.LogWarning(message);
    }

private static void Build()
    {
        Buttons.Clear();
        _root = new GameObject("DevourMorePlayers.Roster");
        UnityEngine.Object.DontDestroyOnLoad(_root);
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _root.AddComponent<GraphicRaycaster>();

        var font = _menu?.serverNameText?.font;

        var panel = Child("Panel", _root.transform);
        Place(panel, new Vector2(1f, 0.5f), new Vector2(-290f, 60f), new Vector2(540f, 640f));
        panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);

        var list = Child("List", panel);
        Place(list, new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(500f, 540f));
        _list = Label(list, font, 22, TextAnchor.UpperLeft);
        _list.supportRichText = true;

        var controls = Child("Controls", panel);
        Place(controls, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(500f, 56f));
        _controls = controls.gameObject;

        _onPrevious = () => ChangeCharacter(-1);
        _onNext = () => ChangeCharacter(1);
        _onReady = ToggleReady;
        _onSpectate = ToggleSpectate;

        Button(controls, font, "<", new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(56f, 48f), _onPrevious);
        _characterLabel = Label(Placed(Child("Character", controls), new Vector2(0f, 0.5f), new Vector2(150f, 0f), new Vector2(170f, 48f)), font, 24, TextAnchor.MiddleCenter);
        Button(controls, font, ">", new Vector2(0f, 0.5f), new Vector2(270f, 0f), new Vector2(56f, 48f), _onNext);
        _readyLabel = Button(controls, font, "Je suis prêt", new Vector2(1f, 0.5f), new Vector2(-85f, 0f), new Vector2(170f, 48f), _onReady);
        GamepadLink.Row(Buttons.ToArray());

        _spectateLabel = Button(panel, font, "Spectateur : non", new Vector2(1f, 1f), new Vector2(-110f, -28f), new Vector2(200f, 40f), _onSpectate);
        _spectateButton = _spectateLabel.transform.parent.gameObject;
    }

    private static Text Button(RectTransform parent, Font? font, string caption, Vector2 anchor, Vector2 offset, Vector2 size, Action onClick)
    {
        var rect = Child("Button " + caption, parent);
        Place(rect, anchor, offset, size);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.35f, 0.05f, 0.05f, 0.95f);
        var button = rect.gameObject.AddComponent<Button>();
        Buttons.Add(button);
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        var label = Label(Placed(Child("Label", rect), new Vector2(0.5f, 0.5f), Vector2.zero, size), font, 22, TextAnchor.MiddleCenter);
        label.text = caption;
        return label;
    }

    private static Text Label(RectTransform rect, Font? font, int size, TextAnchor alignment)
    {
        var text = rect.gameObject.AddComponent<Text>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Child(string name, Transform parent)
    {
        var child = new GameObject(name);
        var rect = child.AddComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform Placed(RectTransform rect, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        Place(rect, anchor, offset, size);
        return rect;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
    }
}
