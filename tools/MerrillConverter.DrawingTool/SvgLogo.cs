using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// The logo drawing read from <c>assets/logo.svg</c>. Supports exactly the SVG
/// elements and attributes that this file uses; anything else is rejected with
/// a message instead of being drawn wrongly:
/// <list type="bullet">
/// <item><c>svg</c> with a square <c>viewBox</c> "0 0 w h",
/// <c>preserveAspectRatio="none"</c>, <c>width</c>, <c>height</c>,
/// <c>version</c> and <c>style="display: block;"</c> (the last four do not
/// affect the drawing);</item>
/// <item><c>metadata</c> (skipped with its content);</item>
/// <item><c>defs</c> holding <c>clipPath</c> elements with an <c>id</c> and
/// one <c>rect</c> (<c>x</c>, <c>y</c>, <c>width</c>, <c>height</c>,
/// <c>rx</c>, <c>ry</c>);</item>
/// <item><c>g</c> with an optional <c>clip-path="url(#id)"</c>;</item>
/// <item><c>path</c> with <c>d</c> (absolute commands M, L, C, Z),
/// <c>fill="rgb(r,g,b)"</c> and an optional <c>transform="translate(x,y)"</c>.
/// The fill rule is the SVG default, nonzero.</item>
/// </list>
/// </summary>
internal sealed partial class SvgLogo
{
    private static readonly XNamespace SvgNamespace = "http://www.w3.org/2000/svg";

    /// <summary>Largest deviation of the flattened curves, in SVG units (0.002 pixels at 512 pixels for a view box of 2048).</summary>
    private const double FlatteningTolerance = 0.01;

    private readonly Rect viewBox;
    private readonly Drawing drawing;

    private SvgLogo(Rect viewBox, Drawing drawing, RoundedRect tile)
    {
        this.viewBox = viewBox;
        this.drawing = drawing;
        Tile = tile;
    }

    /// <summary>The view box edge length in SVG units.</summary>
    public double ViewBoxSize => viewBox.Width;

    /// <summary>The tile: the clip rectangle with rounded corners of the outermost group, in SVG units.</summary>
    public RoundedRect Tile { get; }

    /// <summary>Reads and checks the SVG file.</summary>
    public static SvgLogo Load(string path)
    {
        XDocument document;
        try
        {
            document = XDocument.Load(path);
        }
        catch (Exception ex) when (ex is IOException or System.Xml.XmlException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot read the SVG file '{path}': {ex.Message}");
        }

        XElement root = document.Root!;
        RequireElement(root, "svg");

        Rect? viewBox = null;
        foreach (XAttribute attribute in OwnAttributes(root))
        {
            string value = attribute.Value.Trim();
            switch (attribute.Name.LocalName)
            {
                case "version":
                case "width":
                case "height":
                    // Intrinsic size and version: the output size is given on the command line.
                    break;
                case "style":
                    if (!DisplayBlockStyle().IsMatch(value))
                    {
                        throw Unsupported(root, attribute);
                    }

                    break;
                case "preserveAspectRatio":
                    if (value != "none")
                    {
                        throw Unsupported(root, attribute);
                    }

                    break;
                case "viewBox":
                    double[] numbers = ParseNumberList(value, root, attribute);
                    if (numbers.Length != 4 || numbers[0] != 0 || numbers[1] != 0 || numbers[2] <= 0 || numbers[2] != numbers[3])
                    {
                        throw new ToolException($"Unsupported viewBox \"{value}\": only a square view box \"0 0 w w\" is supported.");
                    }

                    viewBox = new Rect(0, 0, numbers[2], numbers[3]);
                    break;
                default:
                    throw Unsupported(root, attribute);
            }
        }

        if (viewBox is null)
        {
            throw new ToolException("The svg element has no viewBox.");
        }

        Dictionary<string, RoundedRect> clips = ReadDefinitions(root);

        var group = new DrawingGroup();
        RoundedRect? tile = null;
        foreach (XElement child in root.Elements())
        {
            switch (child.Name.LocalName)
            {
                case "metadata" when child.Name.Namespace == SvgNamespace:
                case "defs" when child.Name.Namespace == SvgNamespace:
                    break;
                default:
                    group.Children.Add(ReadDrawingElement(child, clips, null, ref tile));
                    break;
            }
        }

        if (tile is null)
        {
            throw new ToolException("The drawing has no group clipped to a tile with rounded corners.");
        }

        group.Freeze();
        return new SvgLogo(viewBox.Value, group, tile.Value);
    }

    /// <summary>
    /// Draws the logo into a square bitmap of the given edge length in
    /// pixels, anti-aliased, with transparency outside the drawing.
    /// Returns 32-bit BGRA pixels with straight (not premultiplied) alpha.
    /// </summary>
    public BitmapSource Render(int size)
    {
        if (size < 1 || size > 4096)
        {
            throw new ToolException($"Size {size} is out of range 1 to 4096.");
        }

        double scale = size / viewBox.Width;
        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(scale, scale));
            context.DrawDrawing(drawing);
            context.Pop();
        }

        var target = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var straight = new FormatConvertedBitmap(target, PixelFormats.Bgra32, null, 0);
        straight.Freeze();
        return straight;
    }

    private static Dictionary<string, RoundedRect> ReadDefinitions(XElement root)
    {
        var clips = new Dictionary<string, RoundedRect>(StringComparer.Ordinal);
        foreach (XElement defs in root.Elements(SvgNamespace + "defs"))
        {
            foreach (XAttribute attribute in OwnAttributes(defs))
            {
                throw Unsupported(defs, attribute);
            }

            foreach (XElement clipPath in defs.Elements())
            {
                RequireElement(clipPath, "clipPath");
                string? id = null;
                foreach (XAttribute attribute in OwnAttributes(clipPath))
                {
                    if (attribute.Name.LocalName != "id")
                    {
                        throw Unsupported(clipPath, attribute);
                    }

                    id = attribute.Value;
                }

                if (string.IsNullOrEmpty(id))
                {
                    throw new ToolException("A clipPath element has no id.");
                }

                XElement[] shapes = clipPath.Elements().ToArray();
                if (shapes.Length != 1)
                {
                    throw new ToolException($"clipPath \"{id}\": only a clip path of exactly one rect is supported.");
                }

                RequireElement(shapes[0], "rect");
                clips[id] = ReadRect(shapes[0]);
            }
        }

        return clips;
    }

    private static RoundedRect ReadRect(XElement rect)
    {
        double x = 0, y = 0, width = 0, height = 0;
        double? rx = null, ry = null;
        foreach (XAttribute attribute in OwnAttributes(rect))
        {
            double value = ParseNumber(attribute.Value, rect, attribute);
            switch (attribute.Name.LocalName)
            {
                case "x": x = value; break;
                case "y": y = value; break;
                case "width": width = value; break;
                case "height": height = value; break;
                case "rx": rx = value; break;
                case "ry": ry = value; break;
                default: throw Unsupported(rect, attribute);
            }
        }

        if (width <= 0 || height <= 0)
        {
            throw new ToolException("A rect needs a positive width and height.");
        }

        // SVG: a missing rx or ry takes the value of the other; both are limited to half the side.
        double radiusX = Math.Min(rx ?? ry ?? 0, width / 2);
        double radiusY = Math.Min(ry ?? rx ?? 0, height / 2);
        if (radiusX < 0 || radiusY < 0)
        {
            throw new ToolException("A rect needs non-negative rx and ry.");
        }

        return new RoundedRect(new Rect(x, y, width, height), radiusX, radiusY);
    }

    /// <summary>
    /// Reads a group or a path. A clip path is applied by intersecting the
    /// geometry of each path with it, not as a clip of the drawing: the edge
    /// of the tile is then anti-aliased like every other edge (the clip of a
    /// WPF drawing is anti-aliased more coarsely).
    /// </summary>
    private static Drawing ReadDrawingElement(XElement element, Dictionary<string, RoundedRect> clips, Geometry? clip, ref RoundedRect? tile)
    {
        if (element.Name.Namespace != SvgNamespace)
        {
            throw new ToolException($"Unsupported element <{element.Name}>.");
        }

        switch (element.Name.LocalName)
        {
            case "g":
                var group = new DrawingGroup();
                foreach (XAttribute attribute in OwnAttributes(element))
                {
                    if (attribute.Name.LocalName != "clip-path")
                    {
                        throw Unsupported(element, attribute);
                    }

                    Match reference = ClipReference().Match(attribute.Value);
                    if (!reference.Success)
                    {
                        throw Unsupported(element, attribute);
                    }

                    if (!clips.TryGetValue(reference.Groups[1].Value, out RoundedRect rect))
                    {
                        throw new ToolException($"clip-path refers to the unknown clip path \"{reference.Groups[1].Value}\".");
                    }

                    Geometry rectGeometry = new RectangleGeometry(rect.Bounds, rect.RadiusX, rect.RadiusY);
                    clip = clip is null ? rectGeometry : Intersect(clip, rectGeometry);
                    tile ??= rect;
                }

                foreach (XElement child in element.Elements())
                {
                    group.Children.Add(ReadDrawingElement(child, clips, clip, ref tile));
                }

                return group;

            case "path":
                return ReadPath(element, clip);

            default:
                throw new ToolException($"Unsupported element <{element.Name.LocalName}>.");
        }
    }

    private static GeometryDrawing ReadPath(XElement path, Geometry? clip)
    {
        string? data = null;
        Brush? fill = null;
        Vector offset = default;
        foreach (XAttribute attribute in OwnAttributes(path))
        {
            switch (attribute.Name.LocalName)
            {
                case "d":
                    data = attribute.Value;
                    break;
                case "fill":
                    Match rgb = RgbColour().Match(attribute.Value);
                    if (!rgb.Success)
                    {
                        throw Unsupported(path, attribute);
                    }

                    fill = new SolidColorBrush(Color.FromRgb(
                        ParseByte(rgb.Groups[1].Value, path, attribute),
                        ParseByte(rgb.Groups[2].Value, path, attribute),
                        ParseByte(rgb.Groups[3].Value, path, attribute)));
                    break;
                case "transform":
                    Match translate = Translate().Match(attribute.Value);
                    if (!translate.Success)
                    {
                        throw Unsupported(path, attribute);
                    }

                    offset = new Vector(
                        ParseNumber(translate.Groups[1].Value, path, attribute),
                        ParseNumber(translate.Groups[2].Value, path, attribute));
                    break;
                default:
                    throw Unsupported(path, attribute);
            }
        }

        if (data is null || fill is null)
        {
            throw new ToolException("A path element needs the attributes d and fill.");
        }

        if (path.HasElements)
        {
            throw new ToolException("A path element with child elements is not supported.");
        }

        Geometry geometry = PathData.Parse(data, offset);
        if (clip is not null)
        {
            geometry = Intersect(geometry, clip);
        }

        // WPF flattens curves while rendering with a tolerance of about a
        // quarter of a device pixel, which shows at the edges of small sizes.
        // The curves are therefore flattened here, finely enough for every size.
        geometry = geometry.GetFlattenedPathGeometry(FlatteningTolerance, ToleranceType.Absolute);
        return new GeometryDrawing(fill, null, geometry);
    }

    /// <summary>Intersection of two geometries.</summary>
    private static Geometry Intersect(Geometry first, Geometry second) =>
        Geometry.Combine(first, second, GeometryCombineMode.Intersect, null, FlatteningTolerance, ToleranceType.Absolute);

    private static IEnumerable<XAttribute> OwnAttributes(XElement element)
    {
        foreach (XAttribute attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
            {
                continue;
            }

            if (attribute.Name.Namespace != XNamespace.None)
            {
                throw Unsupported(element, attribute);
            }

            yield return attribute;
        }
    }

    private static void RequireElement(XElement element, string localName)
    {
        if (element.Name != SvgNamespace + localName)
        {
            throw new ToolException($"Unsupported element <{element.Name.LocalName}> (namespace \"{element.Name.NamespaceName}\"), expected <{localName}>.");
        }
    }

    private static ToolException Unsupported(XElement element, XAttribute attribute) =>
        new($"Unsupported attribute {attribute.Name}=\"{attribute.Value}\" on <{element.Name.LocalName}>.");

    private static double ParseNumber(string text, XElement element, XAttribute attribute)
    {
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
        {
            throw Unsupported(element, attribute);
        }

        return value;
    }

    private static byte ParseByte(string text, XElement element, XAttribute attribute)
    {
        if (!byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out byte value))
        {
            throw Unsupported(element, attribute);
        }

        return value;
    }

    private static double[] ParseNumberList(string text, XElement element, XAttribute attribute) =>
        text.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(part => ParseNumber(part, element, attribute))
            .ToArray();

    [GeneratedRegex(@"^(\s*display\s*:\s*block\s*;?\s*)$")]
    private static partial Regex DisplayBlockStyle();

    [GeneratedRegex(@"^\s*url\(#([^)\s]+)\)\s*$")]
    private static partial Regex ClipReference();

    [GeneratedRegex(@"^\s*rgb\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})\s*\)\s*$")]
    private static partial Regex RgbColour();

    [GeneratedRegex(@"^\s*translate\(\s*([-+0-9.eE]+)\s*[,\s]\s*([-+0-9.eE]+)\s*\)\s*$")]
    private static partial Regex Translate();
}

/// <summary>A rectangle with elliptical corners, in SVG units.</summary>
internal readonly record struct RoundedRect(Rect Bounds, double RadiusX, double RadiusY);
