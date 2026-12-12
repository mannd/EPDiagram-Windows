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
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.System;

namespace EPDiagram;

public sealed partial class MainPage : Page
{
    private const double MinimumPanelHeight = 96;
    private const double KeyboardResizeStep = 16;
    private const double SwiftPdfImageScale = 5;

    private Diagram? diagram;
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

    private async void LoadSample(object sender, RoutedEventArgs e)
    {
        Loaded -= LoadSample;
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Samples", "simple.diagram");
            Diagram sample = DiagramJsonCodec.Read(await File.ReadAllBytesAsync(path));
            if (sample.ImageWrapper.HasImage)
            {
                await ShowImageAsync(sample);
            }

            diagram = sample;
            DrawLadder();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or COMException)
        {
            LoadError.Text = $"Could not open the sample diagram. {error.Message}";
            LoadError.Visibility = Visibility.Visible;
        }
    }

    private async Task ShowImageAsync(Diagram sample)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(sample.ImageWrapper.EncodedBytes.ToArray());
            await writer.StoreAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream);

        double zoom = sample.ImageScale;
        double imagePixelScale = sample.ImageIsUpscaled ? SwiftPdfImageScale : 1;
        EcgImage.Width = bitmap.PixelWidth * zoom / imagePixelScale;
        EcgImage.Height = bitmap.PixelHeight * zoom / imagePixelScale;
        Canvas.SetLeft(EcgImage, ProjectX(sample, 0));
        Canvas.SetTop(EcgImage, -sample.ImageContentOffset.Y);
        DiagramAffineTransform transform = sample.Transform;
        EcgImage.RenderTransform = new MatrixTransform
        {
            Matrix = new Matrix(transform.A, transform.B, transform.C, transform.D,
                transform.Tx * zoom, transform.Ty * zoom)
        };
        EcgImage.Source = bitmap;
    }

    private void EcgViewport_SizeChanged(object sender, SizeChangedEventArgs e) =>
        EcgClip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);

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

        BasicLadderDrawing.Draw(LadderViewport, current.Ladder, x => ProjectX(current, x), ActualTheme);
    }

    private static double ProjectX(Diagram source, double x) => x * source.ImageScale - source.ImageContentOffset.X;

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
