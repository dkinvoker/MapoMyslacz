using MapoMyslacz.Core.Model;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MapoMyslacz;

/// <summary>
/// Prezentacja (F5, Shift+F5): samo płótno na pełnym ekranie i licznik kroków. Odsłanianie kafelków i ruch widoku
/// robi płótno (<see cref="Editor.MapCanvas"/>), okno chowa i przywraca resztę interfejsu.
/// </summary>
public sealed partial class MainWindow
{
    private bool _presenting;
    private AppWindowPresenter? _presenterBefore;

    private void StartPresentation(bool fromSelection)
    {
        if (_presenting || _dialogOpen) return;
        CommitAllEdits();
        if (SearchOpen) CloseSearch();
        if (!Map.StartPresentation(fromSelection)) ShowToast("Mapa jest pusta — nie ma czego pokazać.", InfoBarSeverity.Informational);
    }

    /// <summary>Płótno zaczęło, skończyło albo przeszło do innego kroku.</summary>
    private void OnPresentationChanged()
    {
        bool on = Map.Presentation is not null;
        if (on != _presenting)
        {
            _presenting = on;
            ShowPresentationLayout(on);
        }
        if (Map.Presentation is not { Current: { } id } show) return;

        PresentCounter.Text = $"{show.Position + 1} / {show.Steps.Count}";
        PresentHint.Visibility = show.Position == 0 ? Visibility.Visible : Visibility.Collapsed;
        var note = Map.PresentNotes ? _session.Index.Get(id)?.Note : null;
        PresentNote.Text = note ?? "";
        PresentNoteHost.Visibility = string.IsNullOrWhiteSpace(note) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowPresentationLayout(bool on)
    {
        var chrome = on ? Visibility.Collapsed : Visibility.Visible;
        TitleBar.Visibility = ToolBarHost.Visibility = SheetBar.Visibility = StatusBar.Visibility = chrome;
        PropsPanel.Visibility = !on && PanelToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        MapBorder.BorderThickness = new Thickness(0, on ? 0 : 1, 0, 0);
        PresentHost.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        UpdateHost.Visibility = !on && UpdateBar.IsOpen ? Visibility.Visible : Visibility.Collapsed;
        Toast.IsOpen = false;
        if (on)
        {
            _presenterBefore = AppWindow.Presenter;
            AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        else
        {
            // ten sam obiekt okna co przed prezentacją — wraca rozmiar, położenie i maksymalizacja
            if (_presenterBefore is { } before) AppWindow.SetPresenter(before);
            _presenterBefore = null;
        }
        Map.Focus(FocusState.Programmatic);
    }

    private void Present_Click(object sender, RoutedEventArgs e) => StartPresentation(fromSelection: false);
    private void PresentFromHere_Click(object sender, RoutedEventArgs e) => StartPresentation(fromSelection: true);
}
