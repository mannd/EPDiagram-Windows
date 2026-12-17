using EPDiagram.Core.Geometry;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Geometry;

[TestClass]
public sealed class DiagramHorizontalViewportTests
{
    [TestMethod]
    [DataRow(0.2)]
    [DataRow(1.0)]
    [DataRow(3.0)]
    public void LeftmostEcgEdgeMatchesTheFixedGutterAtAnyZoom(double zoom)
    {
        var view = new DiagramHorizontalViewport(zoom, ScrollOffset: 0, GutterWidth: 50);

        Assert.AreEqual(50, view.UnscaledInset * zoom, 1e-10);
        Assert.AreEqual(50, -view.DocumentOffset, 1e-10);
        Assert.AreEqual(0, DiagramHorizontalViewport.ScrollOffsetForDocument(view.DocumentOffset, 50), 1e-10);
    }

    [TestMethod]
    public void MarksAndImageFeaturesUseTheSameOriginAfterPanning()
    {
        var view = new DiagramHorizontalViewport(Zoom: 2, ScrollOffset: 250, GutterWidth: 50);
        const double documentX = 180;
        double imageX = (documentX + view.UnscaledInset) * view.Zoom - view.ScrollOffset;
        double markX = view.ToViewportX(documentX);

        Assert.AreEqual(imageX, markX, 1e-10);
        Assert.AreEqual(250, DiagramHorizontalViewport.ScrollOffsetForDocument(view.DocumentOffset, 50), 1e-10);
    }

    [TestMethod]
    [DataRow(1.41421356, 0.0)]
    [DataRow(3.625, 271.375)]
    [DataRow(6.85, 698.875)]
    public void FractionalZoomAndPanKeepTheSameHorizontalImageAndLadderCoordinate(double zoom, double offset)
    {
        var view = new DiagramHorizontalViewport(zoom, offset, GutterWidth: 51.25);
        const double imagePoint = 123.875;

        // The image transform translates by the fractional inset before native zoom and scrolling.
        double imagePointOnScreen = (imagePoint + view.UnscaledInset) * zoom - offset;
        Assert.AreEqual(imagePointOnScreen, view.ToViewportX(imagePoint), 1e-10);
        Assert.AreEqual(imagePoint, view.ToDocumentX(imagePointOnScreen), 1e-10);
    }

    [TestMethod]
    public void ZoomUsesTheSharedOriginAndFitsFromTheLeft()
    {
        var view = new DiagramHorizontalViewport(Zoom: 2, ScrollOffset: 250, GutterWidth: 50);
        const double center = 400;
        double offset = view.ScrollOffsetForZoom(3, center);
        var zoomed = view with { Zoom = 3, ScrollOffset = offset };

        Assert.AreEqual((center + view.DocumentOffset) / view.Zoom,
            (center + zoomed.DocumentOffset) / zoomed.Zoom, 1e-10);
        Assert.AreEqual(0, DiagramHorizontalViewport.ClampScrollOffset(
            view.ScrollOffsetForZoom(0.5, center), 0.5, 1200, 800, 50), 1e-10);
    }
}
