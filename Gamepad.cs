using System;
using UnityEngine.UI;

namespace DevourMorePlayers;

internal sealed class GamepadLink
{
    private readonly Func<Selectable?> _anchor;
    private Selectable? _linked;
    private Navigation? _saved;

    public GamepadLink(Func<Selectable?> anchor) => _anchor = anchor;

    public void Attach(Selectable ours)
    {
        try
        {
            var anchor = _anchor();
            if (anchor == null) return;

            var mine = ours.navigation;
            mine.mode = Navigation.Mode.Explicit;
            mine.selectOnDown = anchor;
            ours.navigation = mine;

            if (_linked != null) return;
            var theirs = anchor.navigation;
            if (theirs.mode != Navigation.Mode.Explicit) return;

            _saved = anchor.navigation;
            _linked = anchor;
            theirs.selectOnUp = ours;
            anchor.navigation = theirs;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"[manette] lien de navigation non pose ({e.GetType().Name}: {e.Message})");
        }
    }

    public void Detach()
    {
        try
        {
            if (_linked != null && _saved != null) _linked.navigation = _saved;
        }
        catch (Exception)
        {
        }

        _linked = null;
        _saved = null;
    }

    public static void Row(params Selectable[] items)
    {
        for (var i = 0; i < items.Length; i++)
        {
            var nav = items[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnLeft = i > 0 ? items[i - 1] : null;
            nav.selectOnRight = i < items.Length - 1 ? items[i + 1] : null;
            items[i].navigation = nav;
        }
    }
}
