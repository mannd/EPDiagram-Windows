using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using EPDiagram.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage.Pickers;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.System;

namespace EPDiagram;

public sealed partial class MainPage : Page
{
    private const double MinimumPanelHeight = 96;
    private const double KeyboardResizeStep = 16;
    private const double SwiftPdfImageScale = 5;
    private const float ZoomStep = 1.414214f;

    private Diagram? diagram;
    private Microsoft.UI.WindowId windowId;
    private string documentFileName = "simple";
    private readonly BasicLadderDrawing ladderDrawing = new();
    private (float Zoom, double Offset) horizontalViewport = (1, 0);
    private double splitRatio = 0.5;
    private uint? dividerPointerId;
    private double dragStartY;
    private double dragStartHeight;

    public MainPage()
    {
        InitializeComponent();
        Loaded += LoadSample;
        ActualThemeChanged += (_, _) => DrawLadder();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is ulong value)
        {
            windowId = new Microsoft.UI.WindowId { Value = value };
        }
    }

    private async void LoadSample(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadSample;
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Samples", "simple.diagram");
            await LoadDiagramAsync(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or COMException)
        {
            LoadError.Text = $"Could not open the sample diagram. {error.Message}";
            LoadError.Visibility = Visibility.Visible;
        }
        finally
        {
            OpenMenuItem.IsEnabled = true;
        }
    }

    private async Task LoadDiagramAsync(string path)
    {
        Diagram loaded = DiagramJsonCodec.Read(await File.ReadAllBytesAsync(path));
        BitmapImage? bitmap = loaded.ImageWrapper.HasImage ? await DecodeImageAsync(loaded.ImageWrapper) : null;
        diagram = loaded;
        documentFileName = Path.GetFileNameWithoutExtension(path);
        RotationToolbar.Visibility = Visibility.Collapsed;
        RotateMenuItem.IsEnabled = bitmap is not null;
        SaveAsMenuItem.IsEnabled = true;
        LoadError.Visibility = Visibility.Collapsed;
        EcgViewport.LayoutUpdated -= RestoreEcgViewport;
        EcgImage.Source = bitmap;
        double imagePixelScale = loaded.ImageIsUpscaled ? SwiftPdfImageScale : 1;
        EcgImage.Width = (bitmap?.PixelWidth ?? 0) / imagePixelScale;
        EcgImage.Height = (bitmap?.PixelHeight ?? 0) / imagePixelScale;
        EcgContent.Width = EcgImage.Width;
        EcgContent.Height = EcgImage.Height;
        ApplyImageTransform(loaded.Transform);
        DrawLadder();
        if (bitmap is not null)
        {
            EcgViewport.LayoutUpdated += RestoreEcgViewport;
            EcgViewport.InvalidateMeasure();
        }

        UpdateZoomControls();
    }

    private static async Task<BitmapImage> DecodeImageAsync(ImageWrapper image)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(image.EncodedBytes.ToArray());
            await writer.StoreAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    private void ApplyImageTransform(DiagramAffineTransform transform)
    {
        if (EcgImage.Source is null)
        {
            return;
        }

        double halfWidth = EcgImage.Width / 2;
        double halfHeight = EcgImage.Height / 2;
        double radiusX = Math.Abs(transform.A) * halfWidth + Math.Abs(transform.C) * halfHeight;
        double radiusY = Math.Abs(transform.B) * halfWidth + Math.Abs(transform.D) * halfHeight;
        double centerX = halfWidth + transform.Tx;
        double centerY = halfHeight + transform.Ty;
        double left = Math.Max(0, radiusX - centerX);
        double top = Math.Max(0, radiusY - centerY);
        Canvas.SetLeft(EcgImage, left);
        Canvas.SetTop(EcgImage, top);
        // Keep the current scroll offsets valid when a rotation reduces the image bounds.
        EcgContent.Width = Math.Max(EcgContent.Width, left + centerX + radiusX);
        EcgContent.Height = Math.Max(EcgContent.Height, top + centerY + radiusY);
        EcgImage.RenderTransform = new MatrixTransform
        {
            Matrix = new Matrix(transform.A, transform.B, transform.C, transform.D,
                transform.Tx, transform.Ty)
        };
    }

    private void ShowRotation_Click(object sender, RoutedEventArgs e) =>
        RotationToolbar.Visibility = Visibility.Visible;

    private void HideRotation_Click(object sender, RoutedEventArgs e) =>
        RotationToolbar.Visibility = Visibility.Collapsed;

    private void Rotate_Click(object sender, RoutedEventArgs e)
    {
        if (diagram is Diagram current && sender is Button { Tag: string step })
        {
            SetImageTransform(current.Transform.RotatedBy(double.Parse(step, CultureInfo.InvariantCulture)));
        }
    }

    private void ResetRotation_Click(object sender, RoutedEventArgs e) =>
        SetImageTransform(DiagramAffineTransform.Identity);

    private void SetImageTransform(DiagramAffineTransform transform)
    {
        if (diagram is Diagram current && current.ImageWrapper.HasImage)
        {
            current.Transform = transform;
            ApplyImageTransform(transform);
        }
    }

    private async void OpenDiagram_Click(object sender, RoutedEventArgs e)
    {
        OpenMenuItem.IsEnabled = false;
        SaveAsMenuItem.IsEnabled = false;
        try
        {
            var picker = new FileOpenPicker(windowId);
            picker.FileTypeFilter.Add(".diagram");
            if (await picker.PickSingleFileAsync() is { } result)
            {
                await LoadDiagramAsync(result.Path);
            }
        }
        catch (UnsupportedDiagramVersionException error) when (error.FileVersion < Diagram.CurrentFileVersion)
        {
            await ShowFileErrorAsync("Diagram version unsupported",
                $"{error.Message} Open and resave it in the updated Apple version of EP Diagram, then try again.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or COMException)
        {
            await ShowFileErrorAsync("Could not open diagram", error.Message);
        }
        finally
        {
            OpenMenuItem.IsEnabled = true;
            SaveAsMenuItem.IsEnabled = diagram is not null;
        }
    }

    private async void SaveDiagramAs_Click(object sender, RoutedEventArgs e)
    {
        if (diagram is not Diagram current)
        {
            return;
        }

        SaveAsMenuItem.IsEnabled = false;
        OpenMenuItem.IsEnabled = false;
        try
        {
            var picker = new FileSavePicker(windowId) { SuggestedFileName = documentFileName };
            picker.FileTypeChoices.Add("EP Diagram", [".diagram"]);
            if (await picker.PickSaveFileAsync() is { } result)
            {
                if (current.ImageWrapper.HasImage)
                {
                    current.ImageScale = EcgViewport.ZoomFactor;
                    current.ImageContentOffset = new DiagramPoint(EcgViewport.HorizontalOffset, EcgViewport.VerticalOffset);
                    current.Calibration.CurrentZoom = EcgViewport.ZoomFactor;
                }

                await WriteDiagramAsync(result.Path, DiagramJsonCodec.Write(current));
                documentFileName = Path.GetFileNameWithoutExtension(result.Path);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or COMException)
        {
            await ShowFileErrorAsync("Could not save diagram", error.Message);
        }
        finally
        {
            SaveAsMenuItem.IsEnabled = true;
            OpenMenuItem.IsEnabled = true;
        }
    }

    private static async Task WriteDiagramAsync(string path, byte[] bytes)
    {
        string temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllBytesAsync(temporaryPath, bytes);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private async Task ShowFileErrorAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "OK"
        };
        await dialog.ShowAsync();
    }

    private void RestoreEcgViewport(object? sender, object e)
    {
        if (diagram is not Diagram current || EcgViewport.ViewportWidth <= 0
            || EcgViewport.ViewportHeight <= 0 || EcgViewport.ExtentWidth <= 0)
        {
            return;
        }

        EcgViewport.LayoutUpdated -= RestoreEcgViewport;
        float zoom = (float)Math.Clamp(current.ImageScale, EcgViewport.MinZoomFactor, EcgViewport.MaxZoomFactor);
        EcgViewport.ChangeView(Math.Max(0, current.ImageContentOffset.X),
            Math.Max(0, current.ImageContentOffset.Y), zoom, disableAnimation: true);
        UpdateZoomControls();
    }

    private void EcgViewport_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        var next = (Zoom: EcgViewport.ZoomFactor, Offset: EcgViewport.HorizontalOffset);
        if (next != horizontalViewport)
        {
            horizontalViewport = next;
            ladderDrawing.SetHorizontalViewport(next.Zoom, next.Offset);
        }

        UpdateZoomControls();
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ZoomTo(EcgViewport.ZoomFactor * ZoomStep);

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ZoomTo(EcgViewport.ZoomFactor / ZoomStep);

    private void ResetZoom_Click(object sender, RoutedEventArgs e) => ZoomTo(1);

    private void ZoomTo(float requestedZoom)
    {
        float currentZoom = EcgViewport.ZoomFactor;
        float zoom = Math.Clamp(requestedZoom, EcgViewport.MinZoomFactor, EcgViewport.MaxZoomFactor);
        if (EcgImage.Source is null || zoom == currentZoom)
        {
            return;
        }

        // Keep the point under the viewport center stable until an edge is reached.
        double ratio = (double)zoom / currentZoom;
        double centerX = EcgViewport.ViewportWidth / 2;
        double centerY = EcgViewport.ViewportHeight / 2;
        double offsetX = (EcgViewport.HorizontalOffset + centerX) * ratio - centerX;
        double offsetY = (EcgViewport.VerticalOffset + centerY) * ratio - centerY;
        EcgViewport.ChangeView(Math.Max(0, offsetX), Math.Max(0, offsetY), zoom, disableAnimation: true);
    }

    private void UpdateZoomControls()
    {
        float zoom = EcgViewport.ZoomFactor;
        bool hasImage = EcgImage.Source is not null;
        ZoomInButton.IsEnabled = ZoomInMenuItem.IsEnabled = hasImage && zoom < EcgViewport.MaxZoomFactor;
        ZoomOutButton.IsEnabled = ZoomOutMenuItem.IsEnabled = hasImage && zoom > EcgViewport.MinZoomFactor;
        ResetZoomButton.IsEnabled = ResetZoomMenuItem.IsEnabled = hasImage && zoom != 1;
    }

    private void LadderViewport_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        LadderClip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
        DrawLadder();
    }

    private void DrawLadder()
    {
        if (diagram is not Diagram current)
        {
            return;
        }

        ladderDrawing.Draw(LadderViewport, current.Ladder, ActualTheme);
        ladderDrawing.SetHorizontalViewport(horizontalViewport.Zoom, horizontalViewport.Offset);
    }

    private double AvailablePanelHeight => Math.Max(0, DocumentLayout.ActualHeight - PanelDivider.ActualHeight);

    private void DocumentLayout_SizeChanged(object sender, SizeChangedEventArgs e) =>
        SetSplit(AvailablePanelHeight * splitRatio, remember: false);

    private void SetSplit(double requestedTopHeight, bool remember = true)
    {
        double available = AvailablePanelHeight;
        if (available <= 0)
        {
            return;
        }

        double minimum = Math.Min(MinimumPanelHeight, available / 2);
        double fraction = Math.Clamp(requestedTopHeight, minimum, available - minimum) / available;
        ImageRow.Height = new GridLength(fraction, GridUnitType.Star);
        LadderRow.Height = new GridLength(1 - fraction, GridUnitType.Star);
        if (remember)
        {
            splitRatio = fraction;
        }
    }

    private void Divider_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(DocumentLayout);
        if (dividerPointerId.HasValue || !point.Properties.IsLeftButtonPressed
            || !PanelDivider.CapturePointer(e.Pointer))
        {
            return;
        }

        PanelDivider.Focus(FocusState.Pointer);
        dividerPointerId = e.Pointer.PointerId;
        dragStartY = point.Position.Y;
        dragStartHeight = ImageRow.ActualHeight;
        e.Handled = true;
    }

    private void Divider_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (dividerPointerId == e.Pointer.PointerId)
        {
            double y = e.GetCurrentPoint(DocumentLayout).Position.Y;
            SetSplit(dragStartHeight + y - dragStartY);
            e.Handled = true;
        }
    }

    private void Divider_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (dividerPointerId == e.Pointer.PointerId)
        {
            Divider_PointerMoved(sender, e);
            dividerPointerId = null;
            PanelDivider.ReleasePointerCapture(e.Pointer);
        }
    }

    private void Divider_PointerEnded(object sender, PointerRoutedEventArgs e)
    {
        if (dividerPointerId == e.Pointer.PointerId)
        {
            dividerPointerId = null;
        }
    }

    private void Divider_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Up or VirtualKey.Down)
        {
            double delta = e.Key == VirtualKey.Up ? -KeyboardResizeStep : KeyboardResizeStep;
            SetSplit(ImageRow.ActualHeight + delta);
            e.Handled = true;
        }
    }
}
