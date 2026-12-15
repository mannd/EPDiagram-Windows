using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace EPDiagram;

public sealed partial class MainWindow : Window
{
    private bool closing;
    internal bool IsClosing => closing;
    internal App OwnerApp { get; }
    internal MainPage DocumentPage { get; }

    internal MainWindow(App app)
    {
        OwnerApp = app;
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");

        RootFrame.Navigate(typeof(MainPage));
        DocumentPage = (MainPage)RootFrame.Content;
        DocumentPage.Attach(this);
        AppWindow.Closing += OnClosing;
    }

    internal void SetDocumentTitle(string name, bool modified)
    {
        Title = AppTitleBar.Title = $"EP Diagram — {name}{(modified ? " *" : "")}";
    }

    internal void ActivateDocument()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        DocumentPage.PrepareForDocumentCommand();
        if (!OwnerApp.IsGlobalFileOperationInProgress && !closing
            && !DocumentPage.IsFileOperationInProgress && !DocumentPage.HasUnsavedChanges)
        {
            return;
        }

        args.Cancel = true;
        await RequestCloseAsync();
    }

    internal async Task RequestCloseAsync()
    {
        DocumentPage.PrepareForDocumentCommand();
        if (OwnerApp.IsGlobalFileOperationInProgress || closing || DocumentPage.IsFileOperationInProgress)
        {
            return;
        }

        closing = true;
        try
        {
            if (await DocumentPage.ConfirmCloseAsync())
            {
                CloseConfirmed();
            }
        }
        finally
        {
            closing = false;
        }
    }

    internal void CloseConfirmed()
    {
        AppWindow.Closing -= OnClosing;
        Close();
    }
}
