using MapoMyslacz.Core.Model;
using Microsoft.Graphics.Canvas;
using Windows.System;
using static MapoMyslacz.Editor.MapScene;

namespace MapoMyslacz.Editor;

/// <summary>
/// Tryb prezentacji: kafelki odsłaniają się po kolei, widok płynnie jedzie za bieżącym, a wcześniejsze są lekko
/// przygaszone. Mapy nie da się wtedy zmienić — klawisze i mysz tylko przechodzą między krokami i ruszają widokiem.
/// </summary>
public sealed partial class MapCanvas
{
    private Presentation? _show;
    private ViewState? _showReturnView;
    private bool _showOverview;

    /// <summary>Trwająca prezentacja (null — zwykła praca z mapą).</summary>
    public Presentation? Presentation => _show;

    /// <summary>Notatka bieżącego kafelka na ekranie (N) — domyślnie ukryta: bywa tylko dla prowadzącego.</summary>
    public bool PresentNotes { get; private set; }

    /// <summary>Prezentacja się zaczęła, skończyła albo zmienił się krok.</summary>
    public event Action? PresentationChanged;

    /// <summary>Zaczyna prezentację arkusza od początku albo od zaznaczonego kafelka. False — mapa jest pusta.</summary>
    public bool StartPresentation(bool fromSelection)
    {
        if (_show is not null) return false;
        CancelInteraction();
        CommitEdit();
        var show = new Presentation(_session.Index, fromSelection ? _session.SingleNode?.Id : null);
        if (show.Current is null) return false;
        ExitFocus();
        StopAnimation();
        _showReturnView = CurrentView;
        _show = show;
        _showOverview = false;
        _spaceDown = false;
        PresentNotes = false;
        SetCursor(null);
        DropSceneCache();
        OnPresentStep();
        return true;
    }

    /// <summary>Koniec prezentacji — widok wraca tam, gdzie był przed nią.</summary>
    public void StopPresentation()
    {
        if (_show is null) return;
        CancelInteraction();
        _show = null;
        if (_showReturnView is { } v) SetView(v);
        _showReturnView = null;
        PresentationChanged?.Invoke();
        UpdateOverlay();
    }

    /// <summary>Klawisz w trakcie prezentacji. False — klawisz nic tu nie znaczy.</summary>
    public bool PresentKey(VirtualKey key)
    {
        if (_show is not { } show) return false;
        switch (key)
        {
            case VirtualKey.Right or VirtualKey.Space or VirtualKey.Enter or VirtualKey.PageDown:
                Step(show.Next());
                return true;
            case VirtualKey.Left or VirtualKey.Back or VirtualKey.PageUp:
                Step(show.Previous());
                return true;
            case VirtualKey.Down:
                Step(show.NextBranch());
                return true;
            case VirtualKey.Up:
                Step(show.PreviousBranch());
                return true;
            case VirtualKey.Home:
                Step(show.First());
                return true;
            case VirtualKey.End:
                Step(show.Last());
                return true;
            case VirtualKey.Number0 or VirtualKey.NumberPad0:
                _showOverview = !_showOverview;
                FramePresentation(animate: true);
                _canvas.Invalidate();
                return true;
            case VirtualKey.N:
                PresentNotes = !PresentNotes;
                PresentationChanged?.Invoke();
                return true;
            case VirtualKey.Escape:
                StopPresentation();
                return true;
            default:
                return false;
        }
    }

    /// <summary>Na pierwszym i ostatnim kroku nie ma dokąd iść — ale z widoku całości i tak wracamy do kafelka.</summary>
    private void Step(bool moved)
    {
        if (moved || _showOverview) OnPresentStep();
    }

    private void OnPresentStep()
    {
        _showOverview = false;
        FramePresentation(animate: true);
        PresentationChanged?.Invoke();
        _canvas.Invalidate();
    }

    /// <summary>Widok na bieżący kafelek razem z rodzicem (skąd się wziął) — albo na wszystko, co już odsłonięte.</summary>
    private void FramePresentation(bool animate)
    {
        if (_show?.Current is not { } id || !_nodes.TryGetValue(id, out var v) || ActualWidth <= 0) return;
        const double margin = 160;
        double Fit(Box b) => Math.Min((ActualWidth - margin) / Math.Max(1, b.Width), (ActualHeight - margin) / Math.Max(1, b.Height));

        Box target;
        double zoom;
        if (_showOverview)
        {
            target = Box.Union(_show.Revealed.Where(_nodes.ContainsKey).Select(r => _nodes[r].Bounds)) ?? v.Bounds;
            zoom = Math.Min(Fit(target), 1.5);
        }
        else
        {
            target = v.Bounds;
            if (_session.Index.Get(id)?.Parent is { } parent && _nodes.TryGetValue(parent, out var pv))
                target = Box.Union([v.Bounds, pv.Bounds]) ?? v.Bounds;
            zoom = Math.Min(Fit(target), 1.5);
            // rodzic tak daleko, że tekst byłby nieczytelny — wtedy sam kafelek
            double readable = Math.Min(18 / v.Style.FontSize, Fit(v.Bounds));
            if (zoom < readable)
            {
                target = v.Bounds;
                zoom = readable;
            }
        }
        zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        if (animate) AnimateTo(target.Center.X, target.Center.Y, zoom, 450);
        else
        {
            StopAnimation();
            SetViewCore(target.Center.X, target.Center.Y, zoom);
        }
    }

    private void DrawPresentation(CanvasDrawingSession ds, Box view, Box visible)
    {
        if (_show is not { Current: { } current } show) return;
        var revealed = show.Revealed.ToHashSet();
        _scene.DrawFrames(ds, visible, _zoom, revealed);
        _scene.Draw(ds, visible, _zoom, revealed);
        if (_showOverview) return;
        ds.FillRectangle(R(view.Inflate(view.Width)), C(_canvasColor.WithAlpha(130)));
        // wyraźne zostają: bieżący kafelek i droga do niego od tematu głównego
        var path = new HashSet<string>();
        for (var n = _session.Index.Get(current); n is not null && path.Add(n.Id); n = _session.Index.ParentOf(n)) { }
        _scene.Draw(ds, visible, _zoom, path);
    }
}
