namespace EPDiagram.Core.Geometry;

/// <summary>Maps native scroll coordinates to the shared ECG and ladder origin.</summary>
public readonly record struct DiagramHorizontalViewport(double Zoom, double ScrollOffset, double GutterWidth)
{
    public double DocumentOffset => ScrollOffset - GutterWidth;

    public double UnscaledInset => GutterWidth / Zoom;

    public double ToViewportX(double documentX) => documentX * Zoom - DocumentOffset;

    public double ToDocumentX(double viewportX) => (viewportX + DocumentOffset) / Zoom;

    public static double ScrollOffsetForDocument(double documentOffset, double gutterWidth) =>
        documentOffset + gutterWidth;

    public double ScrollOffsetForZoom(double zoom, double viewportAnchor)
    {
        double documentX = ToDocumentX(viewportAnchor);
        return ScrollOffsetForDocument(documentX * zoom - viewportAnchor, GutterWidth);
    }

    public static double ClampScrollOffset(
        double offset, double zoom, double contentWidth, double viewportWidth, double gutterWidth) =>
        Math.Clamp(offset, 0, Math.Max(0, contentWidth * zoom + gutterWidth - viewportWidth));
}
